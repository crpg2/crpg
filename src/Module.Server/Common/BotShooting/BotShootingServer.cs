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

    /// <summary>In seconds, without a shot from a formation that has stopped.</summary>
    private const float StuckDuration = 5f;

    /// <summary>For bots who came closer not to start walking again as soon as their target moves back.</summary>
    private const float ClosingTolerance = 1.1f;

    /// <summary>For bots not to keep changing their target, and stop drawing their bow, when it walks along the limit.</summary>
    private const float TargetTolerance = 1.1f;

    private static readonly List<(Agent agent, Vec2 position)> NoSoldiers = new();

    private readonly CrpgConstants _constants;
    private readonly Dictionary<Formation, float> _maxDistances = new();
    private readonly Dictionary<Formation, float> _previousMaxDistances = new();

    /// <summary>Those ordered to advance, with at least one archer close enough to an enemy to shoot.</summary>
    private readonly HashSet<Formation> _advancingFormationsInRange = new();
    private readonly Dictionary<Formation, float> _lastShotTimes = new();
    private readonly Dictionary<BattleSideEnum, List<(Agent agent, Vec2 position)>> _soldiers = new()
    {
        [BattleSideEnum.Defender] = new List<(Agent agent, Vec2 position)>(),
        [BattleSideEnum.Attacker] = new List<(Agent agent, Vec2 position)>(),
    };

    private float _nextUpdateTime;
    private float _nextStuckCheckTime;

    public BotShootingServer(CrpgConstants constants)
    {
        _constants = constants;
    }

    /// <summary>
    /// Whether bots aim at another enemy when theirs is too far. Not in the modes that choose the target of their bots, like the
    /// viscount in DTV.
    /// </summary>
    protected virtual bool CanChangeTargets => false;

    public override void OnClearScene()
    {
        base.OnClearScene();
        _maxDistances.Clear();
        _previousMaxDistances.Clear();
        _advancingFormationsInRange.Clear();
        _lastShotTimes.Clear();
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
        UpdateSoldiers();
        _previousMaxDistances.Clear();
        foreach (var formationDistance in _maxDistances)
        {
            _previousMaxDistances.Add(formationDistance.Key, formationDistance.Value);
        }

        _maxDistances.Clear();
        _advancingFormationsInRange.Clear();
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
            if (hasDistanceChanged || (isCheckingStuck && IsStuck(formation)))
            {
                RenewAdvance(formation);
            }
        }
    }

    public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
    {
        base.OnAgentShootMissile(shooterAgent, weaponIndex, position, velocity, orientation, hasRigidBody, forcedMissileIndex);
        if (shooterAgent.IsAIControlled && shooterAgent.Formation != null)
        {
            _lastShotTimes[shooterAgent.Formation] = Mission.CurrentTime;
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

    private static bool IsAdvancing(Formation formation)
    {
        return formation.GetReadonlyMovementOrderReference().OrderEnum == MovementOrder.MovementOrderEnum.Advance;
    }

    /// <summary>
    /// Formations ordered to advance keep the place where they have to stop, unless the new one is close. They would stop too far
    /// to shoot. The game also moves that place back as long as trees or rocks are in the way, sometimes until the formation is
    /// already there. With a new order, it starts again from closer.
    /// </summary>
    private static void RenewAdvance(Formation formation)
    {
        if (!IsAdvancing(formation))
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

    /// <summary>
    /// Whether a formation ordered to advance has stopped too far from the enemy. Never for throwers: the game makes them advance
    /// like infantry, all the way to the enemy.
    /// </summary>
    private bool IsStuck(Formation formation)
    {
        return IsAdvancing(formation)
               && !_advancingFormationsInRange.Contains(formation)
               && (formation.QuerySystem.IsRangedFormation || formation.QuerySystem.IsRangedCavalryFormation)
               && formation.CachedCurrentVelocity.LengthSquared < StoppedSpeed * StoppedSpeed
               && (!_lastShotTimes.TryGetValue(formation, out float lastShotTime) || Mission.CurrentTime - lastShotTime > StuckDuration);
    }

    private void UpdateSoldiers()
    {
        foreach (List<(Agent agent, Vec2 position)> soldiers in _soldiers.Values)
        {
            soldiers.Clear();
        }

        foreach (Agent agent in Mission.Agents)
        {
            if (agent.IsHuman && agent.IsActive() && agent.Team != null && _soldiers.TryGetValue(agent.Team.Side, out List<(Agent agent, Vec2 position)>? soldiers))
            {
                soldiers.Add((agent, agent.Position.AsVec2));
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
        float range = Math.Min(isAlreadyClose ? maxDistance * ClosingTolerance : maxDistance, reach);
        bool isEnemyInRange = IsAnyEnemyInRange(agent, range) && HasTargetInRange(agent, range, reach);
        if (agent.Formation != null && IsAdvancing(agent.Formation) && !_advancingFormationsInRange.Contains(agent.Formation))
        {
            // On auto, the AI shoots from closer than what the weapon can reach.
            float shotDistance = shootingDistance == null ? Math.Min(GetDefaultDistance(agent, slot, weapon), maxDistance) : maxDistance;
            if (IsAnyEnemyInRange(agent, shotDistance))
            {
                _advancingFormationsInRange.Add(agent.Formation);
            }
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

    /// <summary>
    /// The AI doesn't know from how far it has to shoot, so it often aims at an enemy who is farther while others are in range. Then
    /// it gets one of them as a target, which it can still change.
    /// </summary>
    private bool HasTargetInRange(Agent agent, float range, float reach)
    {
        Agent? target = agent.GetTargetAgent();
        if (target == null)
        {
            return true;
        }

        float maxTargetDistance = CanChangeTargets ? Math.Min(range * TargetTolerance, reach) : reach;
        if (agent.Position.AsVec2.DistanceSquared(target.Position.AsVec2) <= maxTargetDistance * maxTargetDistance)
        {
            return true;
        }

        Agent? closerTarget = CanChangeTargets ? FindEnemyInRange(agent, range, target.Formation) : null;
        if (closerTarget == null)
        {
            return false;
        }

        agent.SetTargetAgent(closerTarget);
        return true;
    }

    /// <summary>A random one, for bots not to all shoot the same, from a formation if possible.</summary>
    private Agent? FindEnemyInRange(Agent agent, float range, Formation? preferredFormation)
    {
        Agent? enemy = null;
        bool isPreferred = false;
        int count = 0;
        Vec2 position = agent.Position.AsVec2;
        foreach (var (candidate, candidatePosition) in GetEnemies(agent))
        {
            bool isCandidatePreferred = preferredFormation != null && candidate.Formation == preferredFormation;
            if ((isPreferred && !isCandidatePreferred) || position.DistanceSquared(candidatePosition) > range * range)
            {
                continue;
            }

            if (isCandidatePreferred && !isPreferred)
            {
                isPreferred = true;
                count = 0;
            }

            count += 1;
            if (MBRandom.RandomInt(count) == 0)
            {
                enemy = candidate;
            }
        }

        return enemy;
    }

    private bool IsAnyEnemyInRange(Agent agent, float distance)
    {
        Vec2 position = agent.Position.AsVec2;
        foreach (var (_, enemyPosition) in GetEnemies(agent))
        {
            if (position.DistanceSquared(enemyPosition) <= distance * distance)
            {
                return true;
            }
        }

        return false;
    }

    private List<(Agent agent, Vec2 position)> GetEnemies(Agent agent)
    {
        return agent.Team != null && _soldiers.TryGetValue(agent.Team.Side.GetOppositeSide(), out List<(Agent agent, Vec2 position)>? enemies)
            ? enemies
            : NoSoldiers;
    }
}
