using Crpg.Module.Common.BotShooting;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.HarmonyPatches;

/// <summary>Makes the archers ordered to advance stop where they can shoot, see <see cref="BotShootingServer"/>.</summary>
[HarmonyPatch(typeof(FormationQuerySystem), nameof(FormationQuerySystem.MaximumMissileRange), MethodType.Getter)]
internal static class BotAdvanceDistancePatch
{
    /// <summary>A bit closer, for the ranks at the back to be in range too.</summary>
    private const float DistanceMultiplier = 0.9f;

    [HarmonyPostfix]
    public static void Postfix(FormationQuerySystem __instance, ref float __result)
    {
        float? distance = Mission.Current?.GetMissionBehavior<BotShootingServer>()?.GetMaxDistance(__instance.Formation);
        if (distance != null)
        {
            __result = Math.Min(__result, distance.Value * DistanceMultiplier);
        }
    }
}
