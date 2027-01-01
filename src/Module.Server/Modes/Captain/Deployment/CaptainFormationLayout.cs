using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>Where a formation stands and how its soldiers are arranged.</summary>
internal class CaptainFormationLayout
{
    /// <summary>Middle of the first rank.</summary>
    public Vec2 Position { get; set; }
    public Vec2 Direction { get; set; }
    public float Width { get; set; }
    public int UnitSpacing { get; set; }
    public ArrangementOrder.ArrangementOrderEnum Arrangement { get; set; }

    public static CaptainFormationLayout Of(Formation formation)
    {
        return new CaptainFormationLayout
        {
            Position = formation.OrderPosition,
            Direction = formation.Direction,
            Width = formation.Width,
            UnitSpacing = formation.UnitSpacing,
            Arrangement = formation.ArrangementOrder.OrderEnum,
        };
    }

    public static WorldPosition CreateWorldPosition(Vec2 position)
    {
        Scene scene = Mission.Current.Scene;
        return new WorldPosition(scene, UIntPtr.Zero, position.ToVec3(scene.GetGroundHeightAtPosition(position.ToVec3(1000f))), false);
    }

    /// <summary>
    /// Orders the formation to be there. The game doesn't send the orders given by the server, so this is called on both sides.
    /// </summary>
    public void ApplyTo(Formation formation)
    {
        WorldPosition position = CreateWorldPosition(Position);
        formation.SetArrangementOrder(new ArrangementOrder(Arrangement));
        formation.SetFormOrder(FormOrder.FormOrderCustom(Width));
        formation.SetMovementOrder(MovementOrder.MovementOrderMove(position));
        formation.SetFacingOrder(FacingOrder.FacingOrderLookAtDirection(Direction));
        formation.SetPositioning(position, Direction, UnitSpacing);
    }

    /// <summary>Moves a formation there without replacing its orders. They only get the new position and the new direction.</summary>
    public void Correct(Formation formation)
    {
        WorldPosition position = CreateWorldPosition(Position);
        if (formation.GetReadonlyMovementOrderReference().OrderType == OrderType.Move)
        {
            formation.SetMovementOrder(MovementOrder.MovementOrderMove(position));
        }

        if (formation.FacingOrder.OrderType == OrderType.LookAtDirection)
        {
            formation.SetFacingOrder(FacingOrder.FacingOrderLookAtDirection(Direction));
        }

        formation.SetPositioning(position, Direction);
    }

    /// <summary>The same layout from the point of view of a zone, to use it in the zone of the other team or on another round.</summary>
    public CaptainFormationLayout ToLocal(CaptainDeploymentZone zone)
    {
        return With(zone.ToLocalPosition(Position), zone.Direction.TransformToLocalUnitF(Direction));
    }

    public CaptainFormationLayout ToMap(CaptainDeploymentZone zone)
    {
        return With(zone.Clamp(zone.ToMapPosition(Position)), zone.Direction.TransformToParentUnitF(Direction));
    }

    private CaptainFormationLayout With(Vec2 position, Vec2 direction)
    {
        return new CaptainFormationLayout
        {
            Position = position,
            Direction = direction,
            Width = Width,
            UnitSpacing = UnitSpacing,
            Arrangement = Arrangement,
        };
    }
}
