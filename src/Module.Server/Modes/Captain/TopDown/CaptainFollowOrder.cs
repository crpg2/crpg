using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.TopDown;

internal static class CaptainFollowOrder
{
    /// <summary>
    /// Makes formations hold their position instead of following a character of their captain that nobody plays. The main captain
    /// takes shelter behind a formation: if it also followed them, both would walk back until the end of the map. Runs on both
    /// sides, because the server doesn't send its own orders to the captain.
    /// </summary>
    public static void Cancel(MissionPeer missionPeer, IEnumerable<Formation> formations, bool isViewOpen)
    {
        foreach (Formation formation in formations)
        {
            MovementOrder order = formation.GetReadonlyMovementOrderReference();
            if (order.OrderEnum == MovementOrder.MovementOrderEnum.Follow
                && order._targetAgent.IsActive() // The game already replaces the orders to follow someone dead.
                && (order._targetAgent.OwningAgentMissionPeer == missionPeer
                    || (isViewOpen && order._targetAgent.MissionPeer == missionPeer)))
            {
                formation.SetMovementOrder(MovementOrder.MovementOrderStop);
            }
        }
    }
}
