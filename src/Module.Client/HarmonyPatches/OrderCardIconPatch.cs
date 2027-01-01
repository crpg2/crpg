using Crpg.Module.GUI.Captain;
using Crpg.Module.Modes.Captain;
using HarmonyLib;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets.Mission.Order;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets.Mission.OrderOfBattle;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// The cards of the order bar only have icons for infantry, archers, cavalry and horse archers, and all the bots of captains are
/// infantry for the game. In captain mode they show the loadout of the soldiers instead: what they fight with next to their
/// number, and the rest in the small icons that the game only uses in singleplayer.
/// </summary>
[HarmonyPatch]
internal static class OrderCardIconPatch
{
    private const string BrushPrefix = "Crpg.Order.Troop.Icon.";

    [HarmonyPostfix]
    [HarmonyPatch(typeof(OrderTroopItemVM), nameof(OrderTroopItemVM.SetFormationClassFromFormation))]
    public static void PostfixSetFormationClassFromFormation(OrderTroopItemVM __instance, Formation formation)
    {
        // Without any soldier left, the card keeps its icons.
        if (Mission.Current?.GetMissionBehavior<CrpgCaptainClient>() == null || CaptainLoadoutIcons.Get(formation) is not { } loadout)
        {
            return;
        }

        foreach (OrderTroopItemFormationClassVM formationClass in __instance.ActiveFormationClasses)
        {
            formationClass.FormationClassValue = (int)loadout.main;
        }

        // Only when they change, because the game calls this all the time.
        if (!__instance.ActiveFilters.Select(f => f.FilterTypeValue).SequenceEqual(loadout.others.Select(i => (int)i)))
        {
            __instance.ActiveFilters.Clear();
            foreach (CaptainLoadoutIcon icon in loadout.others)
            {
                __instance.ActiveFilters.Add(new OrderTroopItemFilterVM((int)icon));
            }
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(OrderFormationClassVisualBrushWidget), "UpdateVisual")]
    public static bool PrefixUpdateVisual(OrderFormationClassVisualBrushWidget __instance) => !TrySetIcon(__instance, __instance.FormationClassValue);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(OrderOfBattleFormationFilterVisualBrushWidget), "SetBaseBrush")]
    public static bool PrefixSetBaseBrush(OrderOfBattleFormationFilterVisualBrushWidget __instance) => !TrySetIcon(__instance, __instance.FormationFilter);

    private static bool TrySetIcon(BrushWidget widget, int value)
    {
        if (!Enum.IsDefined(typeof(CaptainLoadoutIcon), value))
        {
            return false;
        }

        widget.Brush = widget.Context.GetBrush(BrushPrefix + (CaptainLoadoutIcon)value);
        return true;
    }
}
