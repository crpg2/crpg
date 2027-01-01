using Crpg.Module.Modes.Captain.Deployment;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// A formation in column starts with a place for each soldier, then the game makes them follow each other instead. That has to
/// wait until the round starts, because soldiers without a place can't be teleported to it.
/// </summary>
[HarmonyPatch(typeof(Formation), nameof(Formation.TickForColumnArrangementInitialPositioning))]
internal static class CaptainDeploymentColumnPatch
{
    [HarmonyPrefix]
    public static bool Prefix()
    {
        return Mission.Current?.GetMissionBehavior<CrpgCaptainDeployment>() is not { IsActive: true };
    }
}
