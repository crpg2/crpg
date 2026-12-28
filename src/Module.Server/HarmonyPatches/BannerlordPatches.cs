using System.Reflection;
using HarmonyLib;

namespace Crpg.Module.HarmonyPatches;

internal static class BannerlordPatches
{
    public static void Apply()
    {
        Harmony harmony = new(typeof(BannerlordPatches).FullName);
        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }
}
