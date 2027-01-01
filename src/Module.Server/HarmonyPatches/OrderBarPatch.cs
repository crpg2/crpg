using Crpg.Module.Modes.Captain;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// The order bar and its keys work with the first 8 formations of the team, whoever leads them. In captain mode they work
/// with the formations of the player instead, in the slots they chose on the website.
/// </summary>
[HarmonyPatch(typeof(MissionOrderTroopControllerVM))]
public static class OrderBarPatch
{
    private const int NoFormationIndex = -1;

    [HarmonyPostfix]
    [HarmonyPatch("RefreshTroopItemBindings")]
    public static void PostfixRefreshTroopItemBindings(MissionOrderTroopControllerVM __instance, OrderTroopItemVM ____emptyTroopItemVM)
    {
        CrpgCaptainClient? captainClient = Mission.Current?.GetMissionBehavior<CrpgCaptainClient>();
        if (captainClient == null)
        {
            return;
        }

        OrderTroopItemVM GetTroopItem(int formationNumber)
        {
            return captainClient.FormationIndexesByNumber.TryGetValue(formationNumber, out int formationIndex)
                ? __instance.TroopList.FirstOrDefault(t => t.Formation.Index == formationIndex) ?? ____emptyTroopItemVM
                : ____emptyTroopItemVM;
        }

        __instance.TroopItem0 = GetTroopItem(1);
        __instance.TroopItem1 = GetTroopItem(2);
        __instance.TroopItem2 = GetTroopItem(3);
        __instance.TroopItem3 = GetTroopItem(4);
        __instance.TroopItem4 = GetTroopItem(5);
        __instance.TroopItem5 = GetTroopItem(6);
        __instance.TroopItem6 = GetTroopItem(7);
        __instance.TroopItem7 = GetTroopItem(8);
    }

    /// <param name="formationTroopIndex">Slot of the order bar, from 0. All formations are selected if it isn't one.</param>
    [HarmonyPrefix]
    [HarmonyPatch(nameof(MissionOrderTroopControllerVM.OnSelectFormationWithIndex))]
    public static void PrefixOnSelectFormationWithIndex(ref int formationTroopIndex)
    {
        CrpgCaptainClient? captainClient = Mission.Current?.GetMissionBehavior<CrpgCaptainClient>();
        if (captainClient != null)
        {
            formationTroopIndex = captainClient.FormationIndexesByNumber.TryGetValue(formationTroopIndex + 1, out int formationIndex)
                ? formationIndex
                : NoFormationIndex;
        }
    }
}
