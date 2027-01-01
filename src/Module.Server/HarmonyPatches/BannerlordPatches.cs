using System.Reflection;
using HarmonyLib;

namespace Crpg.Module.HarmonyPatches;

internal static class BannerlordPatches
{
    public static void Apply()
    {
        Harmony harmony = new(typeof(BannerlordPatches).FullName);
        if (Harmony.HasAnyPatches(harmony.Id))
        {
            return; // Harmony would run each patch twice, and they would lose the state they share.
        }

        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }
}
