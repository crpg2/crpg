using Crpg.Module.Helpers;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common.BotShooting;

/// <summary>
/// Prevents bots from shooting at enemies that are farther than their weapon can reach, and makes them shoot from closer once they
/// have used half of their ammo.
/// </summary>
internal class BotShootingServer : MissionNetwork
{
    private const float UpdateInterval = 0.25f;
    private const float StuckCheckInterval = 1f;

    /// <summary>In meters per second. Slower formations have stopped.</summary>
    private const float StoppedSpeed = 0.5f;

    /// <summary>For bots who came closer not to start walking again as soon as their target moves back.</summary>
    private const float ClosingTolerance = 1.1f;

    private readonly CrpgConstants _constants;
    private readonly Dictionary<Formation, float> _maxDistances = new();
    private readonly Dictionary<Formation, float> _previousMaxDistances = new();

    /// <summary>With at least one archer who has an enemy in range.</summary>
    private readonly HashSet<Formation> _formationsInRange = new();
    private readonly Dictionary<BattleSideEnum, List<Vec2>> _positions = new()
    {
        [BattleSideEnum.Defender] = new List<Vec2>(),
        [BattleSideEnum.Attacker] = new List<Vec2>(),
    };

    private float _nextUpdateTime;
    private float _nextStuckCheckTime;

    public BotShootingServer(CrpgConstants constants)
    {
        _constants = constants;
    }

    public override void OnClearScene()
    {
        base.OnClearScene();
        _maxDistances.Clear();
        _previousMaxDistances.Clear();
        _formationsInRange.Clear();
        _nextStuckCheckTime = 0f;
        UpdateSoon();
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (Mission.CurrentTime < _nextUpdateTime)
        {
            return;
        }

        _nextUpdateTime = Mission.CurrentTime + UpdateInterval;
        OnUpdate();
        UpdatePositions();
        _previousMaxDistances.Clear();
        foreach (var formationDistance in _maxDistances)
        {
            _previousMaxDistances.Add(formationDistance.Key, formationDistance.Value);
        }

        _maxDistances.Clear();
        _formationsInRange.Clear();
        foreach (Agent agent in Mission.Agents)
        {
            if (agent.IsHuman && agent.IsActive())
            {
                UpdateArcher(agent);
            }
        }

        bool isCheckingStuck = Mission.CurrentTime >= _nextStuckCheckTime;
        if (isCheckingStuck)
        {
            _nextStuckCheckTime = Mission.CurrentTime + StuckCheckInterval;
        }

        foreach (var formationDistance in _maxDistances)
        {
            Formation formation = formationDistance.Key;
            bool hasDistanceChanged = _previousMaxDistances.TryGetValue(formation, out float previousDistance)
                                      && Math.Abs(formationDistance.Value - previousDistance) > 1f;
            if (hasDistanceChanged || (isCheckingStuck && !_formationsInRange.Contains(formation) && IsStuck(formation)))
            {
                RenewAdvance(formation);
            }
        }
    }

    /// <summary>From how far the archers of a formation can shoot, in meters. Null if there are none.</summary>
    public float? GetMaxDistance(Formation formation)
    {
        return _maxDistances.TryGetValue(formation, out float distance) ? distance : null;
    }

    /// <summary>Called before bots are updated.</summary>
    protected virtual void OnUpdate()
    {
    }

    /// <summary>In meters, from how far a bot has to shoot. Null to let it decide.</summary>
    protected virtual int? GetChosenDistance(Agent agent) => null;

    protected static bool IsCharging(Agent agent)
    {
        return agent.Formation == null
               || agent.Formation.GetReadonlyMovementOrderReference().MovementState == MovementOrder.MovementStateEnum.Charge;
    }

    protected void UpdateSoon() => _nextUpdateTime = 0f;

    /// <summary>Never for throwers: the game makes them advance like infantry, all the way to the enemy.</summary>
    private static bool IsStuck(Formation formation)
    {
        return (formation.QuerySystem.IsRangedFormation || formation.QuerySystem.IsRangedCavalryFormation)
               && formation.CachedCurrentVelocity.LengthSquared < StoppedSpeed * StoppedSpeed;
    }

    /// <summary>
    /// Formations ordered to advance keep the place where they have to stop, unless the new one is close. They would stop too far
    /// to shoot. The game also moves that place back as long as trees or rocks are in the way, sometimes until the formation is
    /// already there. With a new order, it starts again from closer.
    /// </summary>
    private static void RenewAdvance(Formation formation)
    {
        if (formation.GetReadonlyMovementOrderReference().OrderEnum != MovementOrder.MovementOrderEnum.Advance)
        {
            return;
        }

        Formation? target = formation.TargetFormation;
        formation.SetMovementOrder(MovementOrder.MovementOrderStop); // Otherwise the game ignores the order, because it's the same.
        formation.SetMovementOrder(MovementOrder.MovementOrderAdvance);
        formation.SetTargetFormation(target);
    }

    /// <summary>Otherwise bots shoot from closer and closer as they use their arrows.</summary>
    private static void SetIgnoresAmmo(Agent agent, bool ignoresAmmo)
    {
        const Agent.AISpecialCombatModeFlags ignoreAmmoFlag = Agent.AISpecialCombatModeFlags.IgnoreAmmoLimitForRangeCalculation;
        Agent.AISpecialCombatModeFlags flags = agent.GetScriptedCombatFlags();
        agent.SetScriptedCombatFlags(ignoresAmmo ? flags | ignoreAmmoFlag : flags & ~ignoreAmmoFlag);
    }

    /// <summary>The target isn't always the closest enemy, for example when a bot goes for the viscount.</summary>
    private static bool IsTargetInRange(Agent agent, float distance)
    {
        Agent? target = agent.GetTargetAgent();
        return target == null || agent.Position.AsVec2.DistanceSquared(target.Position.AsVec2) <= distance * distance;
    }

    /// <summary>The methods of the game don't find any ammo when a bot holds its javelins like a spear.</summary>
    private static float GetAmmoShare(Agent agent, WeaponComponentData weapon)
    {
        int ammo = 0;
        int maxAmmo = 0;
        for (EquipmentIndex i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i += 1)
        {
            MissionWeapon item = agent.Equipment[i];
            if (!item.IsEmpty && item.HasAnyUsageWithWeaponClass(weapon.AmmoClass))
            {
                ammo += item.Amount;
                maxAmmo += item.ModifiedMaxAmount;
            }
        }

        return maxAmmo == 0 ? 1f : (float)ammo / maxAmmo;
    }

    private static float GetDefaultDistance(Agent agent, EquipmentIndex slot, WeaponComponentData weapon)
    {
        AgentStatCalculateModel model = MissionGameModels.Current.AgentStatCalculateModel;
        float inaccuracy = slot == agent.GetPrimaryWieldedItemIndex()
            ? agent.GetAgentDrivenPropertyValue(DrivenProperty.WeaponInaccuracy)
            : model.GetWeaponInaccuracy(agent, weapon, model.GetEffectiveSkillForWeapon(agent, weapon));
        return AiShootingDistance.GetDefault(inaccuracy, weapon.MissileSpeed);
    }

    private void UpdatePositions()
    {
        foreach (List<Vec2> positions in _positions.Values)
        {
            positions.Clear();
        }

        foreach (Agent agent in Mission.Agents)
        {
            if (agent.IsHuman && agent.IsActive() && agent.Team != null && _positions.TryGetValue(agent.Team.Side, out List<Vec2>? positions))
            {
                positions.Add(agent.Position.AsVec2);
            }
        }
    }

    private void UpdateArcher(Agent agent)
    {
        BotArcherComponent? archer = agent.GetComponent<BotArcherComponent>();
        if (!agent.IsAIControlled || agent.GetRangedWeapon() is not var (slot, weapon))
        {
            if (archer != null)
            {
                agent.RemoveComponent(archer);
                SetIgnoresAmmo(agent, false);
                agent.UpdateAgentProperties();
            }

            return;
        }

        float reach = MissileReach.Get(weapon);
        float? shootingDistance = GetChosenDistance(agent) is { } chosenDistance ? Math.Min(chosenDistance, reach) : null;
        bool isSavingAmmo = shootingDistance == null && IsSavingAmmo(agent, weapon);
        float maxDistance = isSavingAmmo
            ? Math.Min(GetDefaultDistance(agent, slot, weapon), reach) * _constants.BotLowAmmoDistanceMultiplier
            : shootingDistance ?? reach;
        if (agent.Formation != null && (GetMaxDistance(agent.Formation) ?? 0f) < maxDistance)
        {
            _maxDistances[agent.Formation] = maxDistance;
        }

        bool isAlreadyClose = isSavingAmmo && archer is { IsEnemyInRange: true };
        bool isEnemyInRange = IsTargetInRange(agent, reach)
                              && IsAnyEnemyInRange(agent, isAlreadyClose ? maxDistance * ClosingTolerance : maxDistance);
        if (isEnemyInRange && agent.Formation != null)
        {
            _formationsInRange.Add(agent.Formation);
        }

        float? closingDistance = isSavingAmmo && !isEnemyInRange && IsCharging(agent) ? maxDistance : null;
        if (archer == null)
        {
            archer = new BotArcherComponent(agent);
            agent.AddComponent(archer);
        }

        if (archer.ShootingDistance == shootingDistance
            && archer.ClosingDistance == closingDistance
            && archer.IsEnemyInRange == isEnemyInRange)
        {
            return;
        }

        if (archer.ShootingDistance.HasValue != shootingDistance.HasValue)
        {
            SetIgnoresAmmo(agent, shootingDistance.HasValue);
        }

        archer.ShootingDistance = shootingDistance;
        archer.ClosingDistance = closingDistance;
        archer.IsEnemyInRange = isEnemyInRange;
        agent.UpdateAgentProperties();
    }

    /// <summary>
    /// The formations of the AI that hold their position don't, because nobody would bring them closer: they would wait there
    /// with the rest of their ammo.
    /// </summary>
    private bool IsSavingAmmo(Agent agent, WeaponComponentData weapon)
    {
        return GetAmmoShare(agent, weapon) <= _constants.BotLowAmmoShare
               && (IsCharging(agent) || !agent.Formation.IsAIControlled);
    }

    private bool IsAnyEnemyInRange(Agent agent, float distance)
    {
        if (agent.Team == null || !_positions.TryGetValue(agent.Team.Side.GetOppositeSide(), out List<Vec2>? enemyPositions))
        {
            return false;
        }

        Vec2 position = agent.Position.AsVec2;
        foreach (Vec2 enemyPosition in enemyPositions)
        {
            if (position.DistanceSquared(enemyPosition) <= distance * distance)
            {
                return true;
            }
        }

        return false;
    }
}
