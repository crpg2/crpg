using Crpg.Module.Modes.Captain;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// The order bar has a slot for each of the first 8 formations of the team, whoever leads them. In captain mode it only
/// shows the formation of the player, in the first slot, so that it's the same for the captain of any formation.
/// </summary>
[HarmonyPatch]
public static class OrderBarPatch
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(MissionOrderTroopControllerVM), "RefreshTroopItemBindings")]
    public static void PostfixRefreshTroopItemBindings(MissionOrderTroopControllerVM __instance, OrderTroopItemVM ____emptyTroopItemVM)
    {
        if (Mission.Current?.GetMissionBehavior<CrpgCaptainClient>() == null)
        {
            return;
        }

        Formation? formation = GameNetwork.MyPeer?.GetComponent<MissionPeer>()?.ControlledFormation;
        __instance.TroopItem0 = __instance.TroopList.FirstOrDefault(t => t.Formation == formation) ?? ____emptyTroopItemVM;
        __instance.TroopItem1 = ____emptyTroopItemVM;
        __instance.TroopItem2 = ____emptyTroopItemVM;
        __instance.TroopItem3 = ____emptyTroopItemVM;
        __instance.TroopItem4 = ____emptyTroopItemVM;
        __instance.TroopItem5 = ____emptyTroopItemVM;
        __instance.TroopItem6 = ____emptyTroopItemVM;
        __instance.TroopItem7 = ____emptyTroopItemVM;
    }
}
