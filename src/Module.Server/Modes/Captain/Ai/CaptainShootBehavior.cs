using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>
/// Stands still and shoots. The skirmish behaviors of the game keep moving the formation to follow the main one, and bots
/// barely shoot while their place moves.
/// </summary>
internal class CaptainShootBehavior : BehaviorComponent
{
    public CaptainShootBehavior(Formation formation)
        : base(formation)
    {
        CurrentOrder = MovementOrder.MovementOrderStop;
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    public override void TickOccasionally()
    {
    }

    protected override void OnBehaviorActivatedAux()
    {
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        Formation.SetFormOrder(FormOrder.FormOrderWide);
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        Formation.SetMovementOrder(CurrentOrder);
        Formation.SetFacingOrder(CurrentFacingOrder);
    }

    protected override float GetAiWeight() => 1f;
}
