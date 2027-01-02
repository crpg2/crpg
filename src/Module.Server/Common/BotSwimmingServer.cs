using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common;

/// <summary>
/// Makes bots swim to where their order sends them. The AI of the game gives swimmers neither their place in the formation nor an
/// enemy, so they would stay where they started to swim. Their order doesn't change, and the game moves them again once they stand.
/// </summary>
internal class BotSwimmingServer : MissionLogic
{
    /// <summary>Each bot is updated once in that many ticks.</summary>
    private const int UpdateTicks = 16;

    /// <summary>The way to a destination that doesn't move is still computed again, in case others pushed the bot.</summary>
    private const float PathInterval = 1f;
    private const float BankInterval = 3f;

    /// <summary>How close bots get to a corner of their way before they turn to the next one.</summary>
    private const float CornerRadius = 1f;

    /// <summary>Less deep, the game makes swimmers stand.</summary>
    private const float StandingDepth = 1.1f;
    private const float MaxBankDistance = 60f;
    private const float BankDistanceStep = 3f;
    private const int BankDirections = 16;

    private readonly Dictionary<Agent, Swimmer> _swimmers = new();
    private readonly NavigationPath _path = new();
    private int _tick;

    public override void OnClearScene()
    {
        base.OnClearScene();
        _swimmers.Clear();
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
        _swimmers.Remove(affectedAgent);
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        _tick = (_tick + 1) % UpdateTicks;
        foreach (Agent agent in Mission.Agents)
        {
            if (agent.Index % UpdateTicks != _tick)
            {
                continue;
            }

            if (agent.IsInWater() && agent.IsHuman && agent.IsActive() && agent.IsAIControlled)
            {
                Swim(agent);
            }
            else if (_swimmers.Remove(agent))
            {
                agent.DisableScriptedMovement();
            }
        }
    }

    private static MovementOrder.MovementStateEnum GetOrderState(Agent agent)
    {
        return agent.Formation?.GetReadonlyMovementOrderReference().MovementState ?? MovementOrder.MovementStateEnum.Charge;
    }

    private static bool IsOnLand(Agent? agent) => agent != null && agent.IsActive() && !agent.IsInWater();

    /// <summary>The closest ground where the bot can stand.</summary>
    private WorldPosition FindBank(Agent agent, Vec2 center)
    {
        WorldPosition bank = agent.GetWorldPosition();
        for (float distance = BankDistanceStep; distance <= MaxBankDistance; distance += BankDistanceStep)
        {
            for (int i = 0; i < BankDirections; i += 1)
            {
                Vec2 destination = center + Vec2.FromRotation(i * 2f * (float)Math.PI / BankDirections) * distance;
                bank.SetVec2(destination);
                if (CanStand(destination) && Mission.IsPositionInsideBoundaries(destination) && bank.GetNavMesh() != UIntPtr.Zero)
                {
                    return bank;
                }
            }
        }

        return WorldPosition.Invalid;
    }

    private bool CanStand(Vec2 position)
    {
        return Mission.Scene.GetGroundHeightAtPosition(position.ToVec3(1000f)) > Mission.Scene.GetWaterLevel() - StandingDepth;
    }

    private void Swim(Agent agent)
    {
        Agent.AIScriptedFrameFlags flags = agent.GetScriptedFlags();
        _swimmers.TryGetValue(agent, out Swimmer? swimmer);

        // Something else already chooses where the bot goes, like MainCaptainAi for captains.
        if (flags.HasAnyFlag(Agent.AIScriptedFrameFlags.GoToPosition)
            && (swimmer == null || flags.HasAnyFlag(Agent.AIScriptedFrameFlags.ConsiderRotation)))
        {
            _swimmers.Remove(agent);
            return;
        }

        if (swimmer == null)
        {
            swimmer = new Swimmer();
            _swimmers.Add(agent, swimmer);
        }

        WorldPosition destination = GetDestination(agent, swimmer);
        if (!destination.IsValid)
        {
            return;
        }

        Vec2 position = agent.Position.AsVec2;
        if (Mission.CurrentTime >= swimmer.NextPathTime
            || destination.AsVec2.Distance(swimmer.Destination) > CornerRadius
            || (swimmer.NextCorner != swimmer.Destination && swimmer.NextCorner.Distance(position) < CornerRadius))
        {
            swimmer.NextPathTime = Mission.CurrentTime + PathInterval;
            swimmer.Destination = destination.AsVec2;
            swimmer.NextCorner = FindNextCorner(agent, destination);
            if (swimmer.NextCorner == swimmer.Destination && CanStand(swimmer.Destination))
            {
                // The game stops bots a bit before their destination, where it can still be too deep to stand.
                swimmer.NextCorner += (swimmer.Destination - position).Normalized() * CornerRadius;
            }
        }

        WorldPosition nextCorner = agent.GetWorldPosition();
        nextCorner.SetVec2(swimmer.NextCorner);
        Agent.AIScriptedFrameFlags speedFlag = swimmer.NextCorner == swimmer.Destination
            ? Agent.AIScriptedFrameFlags.None
            : Agent.AIScriptedFrameFlags.NeverSlowDown;
        agent.SetScriptedPosition(ref nextCorner, addHumanLikeDelay: false, Agent.AIScriptedFrameFlags.NoAttack | speedFlag);
    }

    private WorldPosition GetDestination(Agent agent, Swimmer swimmer)
    {
        MovementOrder.MovementStateEnum orderState = GetOrderState(agent);
        if (orderState == MovementOrder.MovementStateEnum.Retreat || agent.IsRetreating())
        {
            return agent.GetRetreatPos();
        }

        // Detached soldiers have a place too, for example next to a siege engine.
        if (agent.Formation != null && (orderState == MovementOrder.MovementStateEnum.Hold || agent.IsDetachedFromFormation))
        {
            WorldPosition place = agent.Formation.GetOrderPositionOfUnit(agent);
            if (place.IsValid)
            {
                return place;
            }
        }

        if (orderState == MovementOrder.MovementStateEnum.Charge)
        {
            // Some bots have a target that they don't choose, like the viscount in DTV.
            Agent? target = agent.GetTargetAgent();
            if (IsOnLand(target) && target!.IsEnemyOf(agent))
            {
                swimmer.Enemy = target;
            }
            else if (!IsOnLand(swimmer.Enemy))
            {
                swimmer.Enemy = FindEnemy(agent, isInWater: false);
            }

            if (swimmer.Enemy != null)
            {
                return swimmer.Enemy.GetWorldPosition();
            }
        }

        // Swimmers can't fight, so those who were ordered to stop get out of the water. When all the enemies swim as well, both sides
        // look for a bank from the same point, or they would keep missing each other.
        if (Mission.CurrentTime >= swimmer.NextBankTime)
        {
            swimmer.NextBankTime = Mission.CurrentTime + BankInterval;
            Agent? enemy = orderState == MovementOrder.MovementStateEnum.Charge ? FindEnemy(agent, isInWater: true) : null;
            Vec2 position = agent.Position.AsVec2;
            swimmer.Bank = FindBank(agent, enemy == null ? position : (position + enemy.Position.AsVec2) * 0.5f);
        }

        return swimmer.Bank;
    }

    private Agent? FindEnemy(Agent agent, bool isInWater)
    {
        Agent? closestEnemy = null;
        float closestDistance = float.MaxValue;
        Formation? targetFormation = agent.Formation?.TargetFormation;
        foreach (Agent enemy in Mission.Agents)
        {
            if (!enemy.IsHuman || !enemy.IsActive() || !enemy.IsEnemyOf(agent)
                || (targetFormation != null && enemy.Formation != targetFormation))
            {
                continue;
            }

            float distance = enemy.Position.AsVec2.DistanceSquared(agent.Position.AsVec2);
            if (distance < closestDistance && enemy.IsInWater() == isInWater)
            {
                closestEnemy = enemy;
                closestDistance = distance;
            }
        }

        return closestEnemy;
    }

    /// <summary>
    /// In the water, the game goes straight to its destination, even through obstacles. This is as far as the bot can go in a straight
    /// line on its way: the first corner of a path can be behind it, so it would never get anywhere.
    /// </summary>
    private Vec2 FindNextCorner(Agent agent, WorldPosition destination)
    {
        Scene scene = Mission.Scene;
        Vec2 position = agent.Position.AsVec2;
        float radius = agent.Monster.BodyCapsuleRadius;

        // Swimmers are far above the navigation mesh.
        WorldPosition ground = new(scene, UIntPtr.Zero, position.ToVec3(scene.GetGroundHeightAtPosition(agent.Position)), false);
        UIntPtr startFace = ground.GetNearestNavMesh();
        UIntPtr destinationFace = destination.GetNearestNavMesh();
        if (startFace == UIntPtr.Zero
            || destinationFace == UIntPtr.Zero
            || scene.IsLineToPointClear(startFace, position, destination.AsVec2, radius)
            || !scene.GetPathBetweenAIFaces(startFace, destinationFace, position, destination.AsVec2, radius, _path, null))
        {
            return destination.AsVec2;
        }

        for (int i = _path.Size - 1; i >= 0; i -= 1)
        {
            if (_path[i].Distance(position) > CornerRadius && scene.IsLineToPointClear(startFace, position, _path[i], radius))
            {
                return _path[i];
            }
        }

        return destination.AsVec2;
    }

    private class Swimmer
    {
        /// <summary>Who they charge, on land.</summary>
        public Agent? Enemy { get; set; }
        public WorldPosition Bank { get; set; } = WorldPosition.Invalid;
        public float NextBankTime { get; set; }
        public Vec2 Destination { get; set; } = Vec2.Invalid;
        public Vec2 NextCorner { get; set; } = Vec2.Invalid;
        public float NextPathTime { get; set; }
    }
}
