using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>Stays next to another formation, on its own side. The one of the game can go outside the map.</summary>
internal class CaptainEscortBehavior : BehaviorComponent
{
    private const float Gap = 10f;

    public CaptainEscortBehavior(Formation formation)
        : base(formation)
    {
        CurrentOrder = MovementOrder.MovementOrderStop;
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    public Formation? Neighbor { get; set; }

    public bool IsInPosition(float maxDistance)
    {
        return CurrentOrder.OrderEnum != MovementOrder.MovementOrderEnum.Move
               || CurrentOrder.GetPosition(Formation).Distance(Formation.CachedAveragePosition) < maxDistance;
    }

    public override void TickOccasionally()
    {
        CalculateCurrentOrder();
        Formation.SetMovementOrder(CurrentOrder);
        Formation.SetFacingOrder(CurrentFacingOrder);
    }

    protected override void OnBehaviorActivatedAux()
    {
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        Formation.SetFormOrder(Formation.QuerySystem.IsRangedFormation ? FormOrder.FormOrderWide : FormOrder.FormOrderDeep);
        TickOccasionally();
    }

    protected override float GetAiWeight() => 1f;

    protected override void CalculateCurrentOrder()
    {
        if (Neighbor == null || Neighbor.CountOfUnits == 0)
        {
            return;
        }

        Vec2 side = Formation.AI.Side == FormationAI.BehaviorSide.Right ? Neighbor.Direction.RightVec() : Neighbor.Direction.LeftVec();
        Vec2 destination = Neighbor.CachedAveragePosition + side * ((Neighbor.Width + Formation.Width) / 2f + Gap);
        if (CaptainGround.TryGetPosition(destination, Neighbor.CachedMedianPosition, out WorldPosition position))
        {
            CurrentOrder = MovementOrder.MovementOrderMove(position);
        }
    }
}
