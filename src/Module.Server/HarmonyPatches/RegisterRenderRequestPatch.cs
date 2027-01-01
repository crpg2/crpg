using HarmonyLib;
using TaleWorlds.Engine;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// Overrides the thumbnail render resolution for item exports. It is four times the size of the exported images, which
/// are scaled down for sharper details.
/// </summary>
#if CRPG_CLIENT
[HarmonyPatch(typeof(ThumbnailCreatorView), "RegisterRenderRequest")]
#endif
public class RegisterRenderRequestPatch
{
    public static bool IsEnabled { get; set; }

    public static void Prefix(ref ThumbnailRenderRequest request)
    {
        if (!IsEnabled)
        {
            return;
        }

        // Only override resolution for requests that specify a size
        // (CreateWithTexture requests leave Width/Height at 0).
        if (request.Width > 0)
        {
            request.Width = 2048;
            request.Height = 960;
        }
    }
}
