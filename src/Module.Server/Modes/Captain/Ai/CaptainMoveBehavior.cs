using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>Runs to a place in line, ready to fight.</summary>
internal class CaptainMoveBehavior : BehaviorComponent
{
    public CaptainMoveBehavior(Formation formation)
        : base(formation)
    {
        CurrentOrder = MovementOrder.MovementOrderStop;
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    public WorldPosition Destination { get; set; } = WorldPosition.Invalid;

    public override void TickOccasionally()
    {
        CurrentOrder = Destination.IsValid ? MovementOrder.MovementOrderMove(Destination) : MovementOrder.MovementOrderStop;
        Formation.SetMovementOrder(CurrentOrder);
        Formation.SetFacingOrder(CurrentFacingOrder);
    }

    protected override void OnBehaviorActivatedAux()
    {
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        TickOccasionally();
    }

    protected override float GetAiWeight() => 1f;
}
