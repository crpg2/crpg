using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>
/// Goes to the side of the enemy, waits there for the main group, then charges. The one of the game refuses to start while
/// the enemy looks at the formation.
/// </summary>
internal class CaptainFlankBehavior : BehaviorComponent
{
    private const float Radius = 35f;
    private const float RadiusStep = 10f;
    private const float ArrivalDistance = 15f;
    private const float MaxDuration = 45f;

    private Formation? _target;
    private Vec2 _axis;
    private float _startTime;
    private bool _isCharging;

    public CaptainFlankBehavior(Formation formation)
        : base(formation)
    {
        CurrentOrder = MovementOrder.MovementOrderStop;
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    /// <summary>Waits on the side of the enemy as long as this is false.</summary>
    public bool CanCharge { get; set; }

    /// <summary>True once the formation is on the side of the enemy, or if it can't go there.</summary>
    public bool IsInPosition { get; private set; }

    public override void ResetBehavior()
    {
        base.ResetBehavior();
        CanCharge = false;
        IsInPosition = false;
    }

    public override void TickOccasionally()
    {
        CalculateCurrentOrder();
        Formation.SetMovementOrder(CurrentOrder);
        Formation.SetFacingOrder(CurrentFacingOrder);
    }

    protected override void OnBehaviorActivatedAux()
    {
        _isCharging = false;

        // The game asks for the order before it activates the behavior, with the start time of the last activation.
        IsInPosition = false;
        _startTime = Mission.Current.CurrentTime;
        _target = FindTarget();
        _axis = _target == null ? Formation.Direction : (_target.CachedAveragePosition - Formation.CachedAveragePosition).Normalized();
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        Formation.SetFormOrder(FormOrder.FormOrderDeep);
        TickOccasionally();
    }

    protected override float GetAiWeight() => 1f;

    protected override void CalculateCurrentOrder()
    {
        if (_target == null || _target.CountOfUnits == 0)
        {
            _target = FindTarget();
            if (_target == null)
            {
                CurrentOrder = MovementOrder.MovementOrderStop;
                return;
            }
        }

        if (!_isCharging)
        {
            IsInPosition |= TryMoveToSide() || Mission.Current.CurrentTime - _startTime > MaxDuration;
            _isCharging = IsInPosition && CanCharge;
        }

        if (_isCharging)
        {
            CurrentOrder = MovementOrder.MovementOrderChargeToTarget(_target);
        }
    }

    /// <summary>Orders to go to the side of the target.</summary>
    /// <returns>True if the formation is there, or can't go there.</returns>
    private bool TryMoveToSide()
    {
        Vec2 side = Formation.AI.Side == FormationAI.BehaviorSide.Right ? _axis.RightVec() : _axis.LeftVec();
        for (float radius = Radius + _target!.Width / 2f; radius > ArrivalDistance; radius -= RadiusStep)
        {
            Vec2 destination = _target.CachedAveragePosition + side * radius;
            if (CaptainGround.TryGetPosition(destination, _target.CachedMedianPosition, out WorldPosition position))
            {
                CurrentOrder = MovementOrder.MovementOrderMove(position);
                return Formation.CachedAveragePosition.Distance(destination) < ArrivalDistance;
            }
        }

        return true;
    }

    private Formation? FindTarget()
    {
        return CaptainPlanTactic.GetEnemyFormations(Formation.Team)
            .OrderBy(f => f.CachedAveragePosition.DistanceSquared(Formation.CachedAveragePosition))
            .FirstOrDefault();
    }
}
