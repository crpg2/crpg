using Crpg.Module.Modes.Captain.Deployment;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Objects;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>
/// The general of a team without captain. Every second, it chooses what each group does from the plan of the round and from
/// what the enemy does. The behaviors then give the orders. What it does was chosen from battles between bots, see
/// <c>CaptainSimulation</c>: bots who stay in formation once the enemy is there lose, and so do groups who arrive one after
/// the other.
/// </summary>
internal class CaptainPlanTactic : TacticComponent
{
    // TODO: placeholder distances and durations, to tune once the plans have been played.
    private const float IgnoredEnemiesShare = 0.05f;
    private const float EngageDistance = 15f;
    private const float DisengageDistance = 30f;
    private const float JoinDistance = 30f;
    private const float AttackDistance = 110f;
    private const float AttackGap = 10f;
    private const float AttackStep = 30f;
    private const float AssaultDistance = 120f;
    private const float MinShootersShare = 0.5f;
    private const float MinChargeSpeed = 1.5f;
    private const float MinChargingEnemiesShare = 0.4f;
    private const float SplitHoldDistance = 70f;
    private const float ShootDistance = 90f;
    private const float MinAmmoShare = 0.2f;
    private const float WaitingDuration = 45f;
    private const float WaitingMaxLosses = 0.12f;
    private const float FormingUpMaxDuration = 15f;
    private const float FormedUpDistance = 12f;

    private readonly CaptainBattlePlan _plan;
    private readonly Dictionary<Formation, Type> _behaviors = new();
    private readonly FlagCapturePoint[] _flags;
    private readonly CrpgCaptainDeployment? _deployment;
    private Formation _main;
    private float _startTime;
    private WorldPosition? _height;
    private bool _hasLookedForHeight;
    private bool _isFormedUp;
    private bool _isUnderCharge;
    private bool _isAssaulting;
    private bool _isEngaged;
    private bool _isDoneWaiting;
    private int _attackedEnd;
    private int _initialCount;
    private int _initialEnemyCount;

    public CaptainPlanTactic(Team team, CaptainBattlePlan plan)
        : base(team)
    {
        _plan = plan;
        _flags = team.Mission.MissionObjects.FindAllWithType<FlagCapturePoint>().ToArray();
        _deployment = team.Mission.GetMissionBehavior<CrpgCaptainDeployment>();
        _main = team.GetFormation(CaptainTroopRole.Main);
        _main.AI.IsMainFormation = true;
        _startTime = team.Mission.CurrentTime;

        SetAttackedEnd(MBRandom.RandomInt(2) == 0 ? 1 : -1);
    }

    public static IEnumerable<Formation> GetEnemyFormations(Team team)
    {
        return team.Mission.Teams
            .Where(t => t.IsEnemyOf(team))
            .SelectMany(t => t.FormationsIncludingEmpty)
            .Where(f => f.CountOfUnits > 0);
    }

    /// <summary>
    /// Distance between the formation and the closest enemies. A few of them are ignored, so that a lone rider can't make the
    /// whole army charge.
    /// </summary>
    public static float GetDistanceToEnemy(Formation formation)
    {
        List<Vec2> positions = new();
        formation.ApplyActionOnEachUnit(a => positions.Add(a.Position.AsVec2));
        List<float> distances = new();
        foreach (Vec2 enemyPosition in GetEnemyPositions(formation.Team))
        {
            float distanceSquared = float.MaxValue;
            foreach (Vec2 position in positions)
            {
                distanceSquared = Math.Min(distanceSquared, position.DistanceSquared(enemyPosition));
            }

            distances.Add(distanceSquared);
        }

        if (distances.Count == 0)
        {
            return float.MaxValue;
        }

        distances.Sort();
        return MathF.Sqrt(distances[(int)(distances.Count * IgnoredEnemiesShare)]);
    }

    public override void TickOccasionally()
    {
        base.TickOccasionally();
        if (_deployment is { IsActive: true })
        {
            // Bots can't move until the round starts.
            _startTime = Mission.Current.CurrentTime;
            return;
        }

        Formation[] formations = FormationsIncludingEmpty.Where(f => f.CountOfUnits > 0).ToArray();
        if (formations.Length == 0)
        {
            return;
        }

        UpdateMain(formations);
        float distance = GetDistanceToEnemy(_main);
        UpdateSituation(formations, distance);
        if (_isEngaged || _isAssaulting)
        {
            Charge(formations);
            return;
        }

        Vec3? flagPosition = GetFlagPosition();
        if (_initialEnemyCount == 0 || !IsFormedUp(formations))
        {
            Order<BehaviorDefend>(_main);
        }
        else if (IsHolding())
        {
            // Stays where it is, or on the height it was sent to.
            Order<BehaviorDefend>(_main);
        }
        else if (_isUnderCharge)
        {
            // Everyone goes to the same end of the enemy line, whose other end is then still on its way when the fight starts.
            if (distance < AttackDistance && TryGetEndOfEnemyLine(0f, out WorldPosition endOfLine))
            {
                Move(formations, endOfLine);
                return;
            }

            Order<BehaviorDefend>(_main);
        }
        else if (flagPosition != null)
        {
            Order<BehaviorDefend>(_main).DefensePosition = new WorldPosition(Mission.Current.Scene, flagPosition.Value);
        }
        else
        {
            OrderAttack(distance);
        }

        OrderArchers(distance);
        OrderWing(distance);
    }

    protected override float GetTacticWeight() => 1f;

    private static List<Vec2> GetEnemyPositions(Team team)
    {
        return team.Mission.Teams
            .Where(t => t.IsEnemyOf(team))
            .SelectMany(t => t.ActiveAgents)
            .Select(a => a.Position.AsVec2)
            .ToList();
    }

    /// <summary>A group has no behavior until it gets its first order.</summary>
    private static bool IsInPosition(Formation formation)
    {
        BehaviorComponent? behavior = formation.AI.ActiveBehavior;
        return behavior != null && (behavior is not CaptainEscortBehavior escort || escort.IsInPosition(FormedUpDistance));
    }

    /// <summary>When the main group is dead, the biggest one takes over.</summary>
    private void UpdateMain(Formation[] formations)
    {
        if (_main.CountOfUnits > 0)
        {
            return;
        }

        _main.AI.IsMainFormation = false;
        _main = formations.OrderByDescending(f => f.CountOfUnits).First();
        _main.AI.IsMainFormation = true;
        _isDoneWaiting = true;
    }

    private void UpdateSituation(Formation[] formations, float distance)
    {
        float time = Mission.Current.CurrentTime;
        float contactDistance = _isEngaged ? DisengageDistance : EngageDistance;
        _isEngaged = formations.Any(f => (f == _main ? distance : GetDistanceToEnemy(f)) < contactDistance);

        // Shooters win any exchange that lasts: the army runs to them.
        _isAssaulting = distance < AssaultDistance && AreEnemiesShooters();
        _isUnderCharge = IsEnemyCharging();

        // Captains spawn after the bots.
        int count = formations.Sum(f => f.CountOfUnits);
        int enemyCount = GetEnemyFormations(Team).Sum(f => f.CountOfUnits);
        _initialCount = Math.Max(_initialCount, count);
        _initialEnemyCount = Math.Max(_initialEnemyCount, enemyCount);
        if (_initialEnemyCount == 0)
        {
            _startTime = time;
            return;
        }

        float losses = 1f - (float)count / _initialCount;
        float enemyLosses = 1f - (float)enemyCount / _initialEnemyCount;
        _isDoneWaiting |= _isEngaged
                          || GetFlagPosition() != null
                          || (losses > WaitingMaxLosses && losses > enemyLosses)
                          || (time - _startTime > WaitingDuration && enemyLosses <= losses);
    }

    /// <summary>Null as long as no flag can be captured.</summary>
    private Vec3? GetFlagPosition()
    {
        return _flags.FirstOrDefault(f => !f.IsDeactivated)?.Position;
    }

    /// <summary>True if most enemies have a bow, a crossbow or a gun, with ammo.</summary>
    private bool AreEnemiesShooters()
    {
        int enemyCount = 0;
        int shooterCount = 0;
        foreach (Formation enemy in GetEnemyFormations(Team))
        {
            enemyCount += enemy.CountOfUnits;
            shooterCount += enemy.GetCountOfUnitsWithCondition(a => a.IsRangedCached);
        }

        return shooterCount > enemyCount * MinShootersShare;
    }

    /// <summary>True if a good part of the enemies run towards the main group.</summary>
    private bool IsEnemyCharging()
    {
        int enemyCount = 0;
        int chargingCount = 0;
        foreach (Formation enemy in GetEnemyFormations(Team))
        {
            Vec2 direction = (_main.CachedAveragePosition - enemy.CachedAveragePosition).Normalized();
            enemyCount += enemy.CountOfUnits;
            chargingCount += enemy.CachedCurrentVelocity.DotProduct(direction) > MinChargeSpeed ? enemy.CountOfUnits : 0;
        }

        return chargingCount > enemyCount * MinChargingEnemiesShare;
    }

    /// <summary>The spawns mix the groups: they have to find their place next to the main one, which waits for them.</summary>
    private bool IsFormedUp(Formation[] formations)
    {
        _isFormedUp |= Mission.Current.CurrentTime - _startTime > FormingUpMaxDuration
                       || formations.Where(f => f != _main).All(IsInPosition);
        return _isFormedUp;
    }

    /// <summary>True as long as archers do the work and the army has to stay with them.</summary>
    private bool IsHolding()
    {
        Formation? archers = GetArchers();
        if (archers == null || _isDoneWaiting)
        {
            return false;
        }

        if (_plan.Type == CaptainBattlePlanType.HighGround && FindHeight() != null)
        {
            Order<BehaviorDefend>(_main).DefensePosition = _height!.Value;
            return true;
        }

        return _plan.Type == CaptainBattlePlanType.ShootingLine && GetDistanceToEnemy(archers) < ShootDistance;
    }

    /// <summary>Looks for it once, when the enemy is there. The one of the game can be outside the map.</summary>
    private WorldPosition? FindHeight()
    {
        if (!_hasLookedForHeight)
        {
            _hasLookedForHeight = true;
            _height = CaptainGround.FindHeight(_main, Team.QuerySystem.AverageEnemyPosition);
        }

        return _height;
    }

    /// <summary>Goes to an enemy who doesn't come.</summary>
    private void OrderAttack(float distance)
    {
        if (_plan.Type == CaptainBattlePlanType.SplitAttack && distance < SplitHoldDistance && !IsWingInPosition())
        {
            Order<BehaviorDefend>(_main);
        }
        else if (distance < AttackDistance && TryGetEndOfEnemyLine(AttackStep, out WorldPosition endOfLine))
        {
            Order<CaptainMoveBehavior>(_main).Destination = endOfLine;
        }
        else
        {
            Order<BehaviorAdvance>(_main);
        }
    }

    private void OrderArchers(float distance)
    {
        Formation archers = Team.GetFormation(CaptainTroopRole.Archers);
        if (archers == _main || archers.CountOfUnits == 0)
        {
            return;
        }

        bool hasAmmo = GetArchers() != null;
        if (distance < JoinDistance)
        {
            Order<CaptainChargeBehavior>(archers);
        }
        else if (hasAmmo && GetFlagPosition() == null && GetDistanceToEnemy(archers) < ShootDistance)
        {
            Order<CaptainShootBehavior>(archers);
        }
        else if (hasAmmo && _isFormedUp)
        {
            Order<BehaviorSkirmishLine>(archers);
        }
        else
        {
            Order<CaptainEscortBehavior>(archers).Neighbor = _main;
        }
    }

    private void OrderWing(float distance)
    {
        Formation wing = Team.GetFormation(CaptainTroopRole.Wing);
        if (wing == _main || wing.CountOfUnits == 0)
        {
            return;
        }

        if (distance < JoinDistance)
        {
            Order<CaptainChargeBehavior>(wing);
        }
        else if (_isFormedUp && !_isUnderCharge && GetFlagPosition() == null)
        {
            Order<CaptainFlankBehavior>(wing).CanCharge = distance < SplitHoldDistance;
        }
        else
        {
            Order<CaptainEscortBehavior>(wing).Neighbor = _main;
        }
    }

    private void Charge(Formation[] formations)
    {
        foreach (Formation formation in formations)
        {
            Order<CaptainChargeBehavior>(formation);
        }
    }

    private void Move(Formation[] formations, WorldPosition destination)
    {
        foreach (Formation formation in formations)
        {
            Order<CaptainMoveBehavior>(formation).Destination = destination;
        }
    }

    /// <summary>A place next to one end of the enemy line, as seen from the main group.</summary>
    /// <param name="step">How much closer to the enemy than now.</param>
    /// <param name="position">That place.</param>
    private bool TryGetEndOfEnemyLine(float step, out WorldPosition position)
    {
        List<Vec2> enemies = GetEnemyPositions(Team);
        Vec2 center = enemies.Aggregate(Vec2.Zero, (sum, p) => sum + p) * (1f / enemies.Count);
        Vec2 toMain = _main.CachedAveragePosition - center;
        Vec2 direction = toMain.Normalized();
        Vec2 lateral = direction.LeftVec();
        float[] offsets = enemies.Select(p => (p - center).DotProduct(lateral)).OrderBy(o => o).ToArray();
        foreach (int end in new[] { _attackedEnd, -_attackedEnd })
        {
            float offset = offsets[(int)(offsets.Length * (end > 0 ? 0.9f : 0.1f))] + end * AttackGap;
            Vec2 destination = center + direction * Math.Max(toMain.Length - step, 0f) + lateral * offset;
            if (CaptainGround.TryGetPosition(destination, _main.CachedMedianPosition, out position))
            {
                SetAttackedEnd(end);
                return true;
            }
        }

        position = WorldPosition.Invalid;
        return false;
    }

    /// <summary>The wing goes to the other end.</summary>
    /// <param name="end">1 for the right end of the enemy line as seen from the main group, -1 for the left one.</param>
    private void SetAttackedEnd(int end)
    {
        _attackedEnd = end;
        Team.GetFormation(CaptainTroopRole.Wing).AI.Side = end > 0 ? FormationAI.BehaviorSide.Left : FormationAI.BehaviorSide.Right;
    }

    private bool IsWingInPosition()
    {
        Formation wing = Team.GetFormation(CaptainTroopRole.Wing);
        return wing == _main || wing.CountOfUnits == 0 || wing.AI.GetBehavior<CaptainFlankBehavior>().IsInPosition;
    }

    /// <summary>Null if they are dead or have no arrows left.</summary>
    private Formation? GetArchers()
    {
        Formation archers = Team.GetFormation(CaptainTroopRole.Archers);
        return archers != _main && archers.GetCountOfUnitsWithCondition(a => a.IsRangedCached) > archers.CountOfUnits * MinAmmoShare
            ? archers
            : null;
    }

    /// <summary>Makes it the only behavior the formation can choose. Behaviors lose their settings when they are reset.</summary>
    private T Order<T>(Formation formation)
        where T : BehaviorComponent
    {
        if (!_behaviors.TryGetValue(formation, out Type? behavior) || behavior != typeof(T))
        {
            _behaviors[formation] = typeof(T);
            formation.AI.ResetBehaviorWeights();
            formation.AI.SetBehaviorWeight<T>(1f);
        }

        return formation.AI.GetBehavior<T>();
    }
}
