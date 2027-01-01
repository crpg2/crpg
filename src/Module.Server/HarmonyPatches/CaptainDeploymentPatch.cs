using Crpg.Module.Modes.Captain.Deployment;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// While captains place their formations, orders to go out of the zone of their team lead to its edge. On the client too, so
/// that captains see where their soldiers will really be.
/// </summary>
[HarmonyPatch(typeof(OrderController))]
internal static class CaptainDeploymentPatch
{
    [HarmonyPrefix]
    [HarmonyPatch(nameof(OrderController.SetOrderWithTwoPositions))]
    public static void PrefixSetOrderWithTwoPositions(OrderController __instance, ref WorldPosition position1, ref WorldPosition position2)
    {
        Clamp(__instance, ref position1);
        Clamp(__instance, ref position2);
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(OrderController.SetOrderWithPosition))]
    public static void PrefixSetOrderWithPosition(OrderController __instance, OrderType orderType, ref WorldPosition orderPosition)
    {
        // The position of the other orders is only a direction or a width.
        if (orderType == OrderType.Move)
        {
            Clamp(__instance, ref orderPosition);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(
        nameof(OrderController.SimulateNewOrderWithPositionAndDirection),
        new[] { typeof(WorldPosition), typeof(WorldPosition), typeof(List<WorldPosition>), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    public static void PrefixSimulateNewOrderWithPositionAndDirection(OrderController __instance, ref WorldPosition formationLineBegin, ref WorldPosition formationLineEnd)
    {
        Clamp(__instance, ref formationLineBegin);
        Clamp(__instance, ref formationLineEnd);
    }

    private static void Clamp(OrderController orderController, ref WorldPosition position)
    {
        CrpgCaptainDeployment? deployment = Mission.Current?.GetMissionBehavior<CrpgCaptainDeployment>();
        if (deployment != null)
        {
            position = deployment.Clamp(position, orderController.Team);
        }
    }
}
