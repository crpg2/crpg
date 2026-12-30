using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>
/// Every bot attacks what it wants. The one of the game crashes in multiplayer, because it compares the power of the armies
/// with mission behaviors that only exist in single player.
/// </summary>
internal class CaptainChargeBehavior : BehaviorComponent
{
    public CaptainChargeBehavior(Formation formation)
        : base(formation)
    {
        CurrentOrder = MovementOrder.MovementOrderCharge;
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    public override void TickOccasionally()
    {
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
