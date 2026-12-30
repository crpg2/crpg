using Crpg.Module.Modes.Captain.Deployment;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// While captains place their formations, the ones ordered to face the enemy look straight ahead at its camp. The game makes
/// them look at the enemy soldiers, which would show where they are although captains don't see them.
/// </summary>
[HarmonyPatch(typeof(FacingOrder), "GetDirectionAux")]
internal static class CaptainDeploymentFacingPatch
{
    [HarmonyPostfix]
    public static void Postfix(FacingOrder __instance, Formation f, ref Vec2 __result)
    {
        if (__instance.OrderEnum != FacingOrder.FacingOrderEnum.LookAtEnemy)
        {
            return;
        }

        CrpgCaptainDeployment? deployment = Mission.Current?.GetMissionBehavior<CrpgCaptainDeployment>();
        CaptainDeploymentZone? zone = deployment is { IsActive: true } ? deployment.GetZone(f.Team) : null;
        if (zone != null)
        {
            __result = zone.Direction;
        }
    }
}
