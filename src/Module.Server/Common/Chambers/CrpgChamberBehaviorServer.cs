using Crpg.Module.Common.ChatCommands;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.Common.Chambers;

/// <summary>
/// Decides the chambers instead of the engine, whose window depends on an animation and is not compensated for the ping.
/// The chambers of the engine are turned off in <c>native_parameters.xml</c>. See <c>doc/chambers.md</c>.
/// </summary>
internal class CrpgChamberBehaviorServer : MissionBehavior
{
    /// <summary>An attack held for longer is not an attempt to chamber (ms).</summary>
    private const float MaxAttemptLead = 1000f;

    private static readonly Color ColorChambered = new(0f, 1f, 0f);
    private static readonly Color ColorMissed = new(1f, 0.65f, 0f);

    private static readonly OnAgentHitBlockedDelegate OnAgentHitBlocked =
        AccessTools.MethodDelegate<OnAgentHitBlockedDelegate>(AccessTools.Method(typeof(Mission), "OnAgentHitBlocked"));

    private static readonly AccessTools.StructFieldRef<AttackCollisionData, int> CollisionResultRef =
        AccessTools.StructFieldRefAccess<AttackCollisionData, int>("_collisionResult");

    private readonly Dictionary<Agent, MeleeAttack> _attacks = new();
    private readonly ChamberLog _log = new();

    private delegate float OnAgentHitBlockedDelegate(
        Mission mission,
        Agent affectedAgent,
        Agent affectorAgent,
        ref AttackCollisionData collisionData,
        Vec3 blowDirection,
        Vec3 swingDirection,
        bool isMissile);

    public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

    public override void OnPreMissionTick(float dt)
    {
        // The engine calls this before it moves the mission time forward, so this is still the time of the tick that set
        // the current actions.
        float time = Mission.CurrentTime;
        if (ChamberConstants.Enabled.Value != 0f)
        {
            foreach (Agent agent in Mission.Agents)
            {
                if (agent.IsHuman)
                {
                    UpdateAttack(agent, time);
                }
            }
        }

        _log.OnTick(time);
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        _attacks.Remove(affectedAgent);
    }

    public override void OnRemoveBehavior()
    {
        _log.Flush();
        base.OnRemoveBehavior();
    }

    /// <summary>Cancels a melee hit if the defender chambered it.</summary>
    /// <returns>True if the hit was chambered.</returns>
    public bool TryChamber(
        ref AttackCollisionData collisionData,
        Agent attacker,
        Agent defender,
        Vec3 blowDirection,
        Vec3 swingDirection)
    {
        if (ChamberConstants.Enabled.Value == 0f
            || collisionData.CollisionResult != CombatCollisionResult.StrikeAgent
            || collisionData.IsAlternativeAttack
            || collisionData.IsMissile
            || !attacker.IsHuman
            || !defender.IsHuman
            || !attacker.IsActive()
            || !defender.IsActive()
            || !attacker.IsEnemyOf(defender)
            || attacker.IsDoingPassiveAttack)
        {
            return false;
        }

        ChamberAttempt? attempt = CreateAttempt(in collisionData, attacker, defender);
        if (attempt == null)
        {
            return false;
        }

        Report(attempt);
        if (attempt.Result != ChamberResult.Chambered)
        {
            return false;
        }

        collisionData.InflictedDamage = 0;
        collisionData.SelfInflictedDamage = 0;
        collisionData.AbsorbedByArmor = 0;
        collisionData.BaseMagnitude = 0f;
        collisionData.AttackerStunPeriod = ComputeAttackerStun((StrikeType)collisionData.StrikeType);

        PlayClash(in collisionData, attacker, defender);
        AddCombatLog(attacker, defender);

        AttackCollisionData chamberData = collisionData;
        CollisionResultRef(ref chamberData) = (int)CombatCollisionResult.ChamberBlocked;
        foreach (MissionBehavior behavior in Mission.MissionBehaviors)
        {
            behavior.OnMeleeHit(attacker, defender, isCanceled: true, chamberData);
        }

        OnAgentHitBlocked(Mission, defender, attacker, ref chamberData, blowDirection, swingDirection, isMissile: false);
        return true;
    }

    private static ChamberResult Decide(ChamberAttempt attempt, bool attackerIsArmed, bool defenderIsArmed)
    {
        if (!IsChamberDirection(attempt.AttackerDirection, attempt.DefenderDirection))
        {
            return ChamberResult.WrongDirection;
        }

        // Same rule as for blocks: fists only stop fists.
        if (attackerIsArmed && !defenderIsArmed)
        {
            return ChamberResult.Unarmed;
        }

        if (attempt.Released && ChamberConstants.AllowReleased.Value == 0f)
        {
            return ChamberResult.AlreadyReleased;
        }

        if (attempt.FacingAngle > ChamberConstants.FacingAngle.Value)
        {
            return ChamberResult.NotFacing;
        }

        if (attempt.Lead > ChamberConstants.WindowEnd.Value)
        {
            return ChamberResult.TooEarly;
        }

        if (attempt.Lead < ChamberConstants.WindowStart.Value)
        {
            return ChamberResult.TooLate;
        }

        return attempt.ReactionTime < 0f && ChamberConstants.RequireReaction.Value != 0f
            ? ChamberResult.NotAReaction
            : ChamberResult.Chambered;
    }

    /// <remarks>An overhead chambers a stab, but a stab doesn't chamber an overhead.</remarks>
    private static bool IsChamberDirection(Agent.UsageDirection attackerDirection, Agent.UsageDirection defenderDirection)
    {
        return attackerDirection switch
        {
            Agent.UsageDirection.AttackLeft => defenderDirection == Agent.UsageDirection.AttackRight,
            Agent.UsageDirection.AttackRight => defenderDirection == Agent.UsageDirection.AttackLeft,
            Agent.UsageDirection.AttackDown => defenderDirection is Agent.UsageDirection.AttackDown or Agent.UsageDirection.AttackUp,
            _ => defenderDirection == attackerDirection,
        };
    }

    private static float ComputeFacingAngle(Agent agent, Agent target)
    {
        Vec2 targetDirection = (target.Position - agent.Position).AsVec2;
        return MathF.Abs(agent.LookDirection.AsVec2.AngleBetween(targetDirection)) * MathF.RadToDeg;
    }

    /// <remarks>
    /// The engine raises it to <c>stun_period_bounce</c> of <c>native_parameters.xml</c> if it is lower.
    /// </remarks>
    private static float ComputeAttackerStun(StrikeType strikeType)
    {
        float baseStun = ManagedParameters.Instance.GetManagedParameter(strikeType == StrikeType.Thrust
            ? ManagedParametersEnum.StunPeriodAttackerThrust
            : ManagedParametersEnum.StunPeriodAttackerSwing);
        float maxStun = ManagedParameters.Instance.GetManagedParameter(ManagedParametersEnum.StunPeriodMax);
        return MathF.Min(baseStun + ChamberConstants.AttackerStun.Value, maxStun);
    }

    private static bool IsWoodWeapon(MissionWeapon weapon)
    {
        return weapon.CurrentUsageItem?.PhysicsMaterial == "wood_weapon";
    }

    private static void TellPlayer(Agent agent, Color color, string message)
    {
        NetworkCommunicator? networkPeer = agent.MissionPeer?.GetNetworkPeer();
        if (networkPeer != null)
        {
            Game.Current.GetGameHandler<ChatCommandsComponent>()?.ServerSendMessageToPlayer(networkPeer, color, message);
        }
    }

    private MeleeAttack UpdateAttack(Agent agent, float time)
    {
        if (!_attacks.TryGetValue(agent, out MeleeAttack? attack))
        {
            attack = new MeleeAttack();
            _attacks[agent] = attack;
        }

        attack.Update(agent, time);
        return attack;
    }

    private ChamberAttempt? CreateAttempt(in AttackCollisionData collisionData, Agent attacker, Agent defender)
    {
        // Updated again because an attack can start in the same tick as the hit.
        float time = Mission.CurrentTime;
        MeleeAttack attackerAttack = UpdateAttack(attacker, time);
        MeleeAttack defenderAttack = UpdateAttack(defender, time);
        if (!defenderAttack.IsReadied && !defenderAttack.IsReleased)
        {
            return null;
        }

        float ping = (float)(defender.MissionPeer?.GetNetworkPeer()?.AveragePingInMilliseconds ?? 0.0);
        float pingCredit = MathF.Min(ping, ChamberConstants.MaxPingCredit.Value);
        float serverLead = (time - defenderAttack.ReadyTime) * 1000f;
        float lead = serverLead + pingCredit;
        if (lead > MathF.Max(MaxAttemptLead, ChamberConstants.WindowEnd.Value))
        {
            return null;
        }

        ChamberAttempt attempt = new(attacker, defender)
        {
            AttackerDirection = collisionData.AttackDirection,
            DefenderDirection = defenderAttack.Direction,
            Released = defenderAttack.IsReleased,
            Ping = ping,
            ServerLead = serverLead,
            Lead = lead,
            ReactionTime = (defenderAttack.ReadyTime - attackerAttack.ReleaseTime) * 1000f - pingCredit,
            FacingAngle = ComputeFacingAngle(defender, attacker),
        };
        attempt.Result = Decide(attempt, !attacker.WieldedWeapon.IsEmpty, !defender.WieldedWeapon.IsEmpty);
        return attempt;
    }

    private void Report(ChamberAttempt attempt)
    {
        if (ChamberConstants.LogToFile.Value != 0f)
        {
            _log.Add(attempt);
        }

        if (ChamberConstants.LogToChat.Value != 0f)
        {
            string message = FormattableString.Invariant(
                $"Chamber: {attempt.Result}, attack started {attempt.Lead:0} ms before the hit (window {ChamberConstants.WindowStart.Value:0}-{ChamberConstants.WindowEnd.Value:0}), ping {attempt.Ping:0}, {attempt.FacingAngle:0} degrees");
            Color color = attempt.Result == ChamberResult.Chambered ? ColorChambered : ColorMissed;
            TellPlayer(attempt.Defender, color, message);
            TellPlayer(attempt.Attacker, color, message);
        }
    }

    /// <summary>Plays the sparks and the clang of two weapons, between the two agents.</summary>
    private void PlayClash(in AttackCollisionData collisionData, Agent attacker, Agent defender)
    {
        if (attacker.WieldedWeapon.IsEmpty || defender.WieldedWeapon.IsEmpty)
        {
            return;
        }

        Vec3 attackerDirection = attacker.Position - defender.Position;
        attackerDirection.z = 0f;
        attackerDirection.Normalize();
        MatrixFrame frame = MatrixFrame.Identity;
        frame.origin = collisionData.CollisionGlobalPosition + attackerDirection * ChamberConstants.ClashDistance.Value;

        bool attackerHasWood = IsWoodWeapon(attacker.WieldedWeapon);
        bool defenderHasWood = IsWoodWeapon(defender.WieldedWeapon);
        if (!attackerHasWood || !defenderHasWood)
        {
            string particle = attackerHasWood || defenderHasWood ? "psys_game_metal_wood_coll" : "psys_game_metal_metal_coll";
            Mission.AddParticleSystemBurstByName(particle, frame, synchThroughNetwork: true);
        }

        string attackerMaterial = attackerHasWood ? "wood_weapon" : "metal_weapon";
        string defenderMaterial = defenderHasWood ? "wood_weapon" : "metal_weapon";
        int sound = SoundEvent.GetEventIdFromString($"event:/mission/combat/impact/{attackerMaterial}/{defenderMaterial}");
        SoundEventParameter parameter = new(MissionWeapon.ImpactSoundModifier.ModifierName, MissionWeapon.ImpactSoundModifier.ChamberBlocked);
        Mission.MakeSound(sound, frame.origin, soundCanBePredicted: false, isReliable: true, attacker.Index, defender.Index, ref parameter);
    }

    /// <summary>Shows the "chamber blocked" message to both players.</summary>
    private void AddCombatLog(Agent attacker, Agent defender)
    {
        if (!attacker.CanLogCombatFor && !defender.CanLogCombatFor)
        {
            return;
        }

        CombatLogData combatLog = new(
            isVictimAgentSameAsAttackerAgent: false,
            isAttackerAgentHuman: true,
            isAttackerAgentMine: attacker.IsMine,
            doesAttackerAgentHaveRiderAgent: false,
            isAttackerAgentRiderAgentMine: false,
            isAttackerAgentMount: false,
            isVictimAgentHuman: true,
            isVictimAgentMine: defender.IsMine,
            isVictimAgentDead: false,
            doesVictimAgentHaveRiderAgent: defender.HasMount,
            isVictimAgentRiderAgentIsMine: false,
            isVictimAgentMount: false,
            missionObjectHit: null,
            isVictimRiderAgentSameAsAttackerAgent: false,
            crushedThrough: false,
            chamber: true,
            distance: 0f);
        Mission.AddCombatLogSafe(attacker, defender, combatLog);
    }
}
