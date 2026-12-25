using TaleWorlds.Engine.Options;
using NativeOptionsType = TaleWorlds.Engine.Options.NativeOptions.NativeOptionsType;

namespace Crpg.Module.DataExport;

/// <summary>
/// Sets the best graphics quality during an export, so the result doesn't depend on the settings of the user. The
/// vignette can only be changed before the game starts, it is disabled in the scene instead.
/// </summary>
internal static class ExportGraphics
{
    private static readonly Dictionary<NativeOptionsType, float> ExportConfig = new()
    {
        [NativeOptionsType.ResolutionScale] = 100,
        [NativeOptionsType.DynamicResolution] = 0,
        [NativeOptionsType.DLSS] = 0,
        [NativeOptionsType.FSR] = 0,
        // SMAA. The temporal ones need several frames but a thumbnail is a single one.
        [NativeOptionsType.Antialiasing] = 2,
        [NativeOptionsType.TextureQuality] = 2,
        [NativeOptionsType.TextureBudget] = 3,
        [NativeOptionsType.TextureFiltering] = 5,
        [NativeOptionsType.ShaderQuality] = 2,
        [NativeOptionsType.ShadowmapResolution] = 3,
        [NativeOptionsType.ShadowmapType] = 2,
        [NativeOptionsType.ShadowmapFiltering] = 1,
        [NativeOptionsType.LightingQuality] = 2,
        [NativeOptionsType.Occlusion] = 1,
        [NativeOptionsType.CharacterDetail] = 4,
        [NativeOptionsType.EnvironmentDetail] = 4,
        [NativeOptionsType.AnimationSamplingQuality] = 1,
        [NativeOptionsType.Bloom] = 0,
        [NativeOptionsType.DepthOfField] = 0,
        [NativeOptionsType.MotionBlur] = 0,
    };

    private static readonly Dictionary<NativeOptionsType, float> UserConfig = new();

    public static void Apply()
    {
        // Setting an option can change others so they all have to be read first.
        foreach (var option in ExportConfig.Keys)
        {
            UserConfig[option] = NativeOptions.GetConfig(option);
        }

        SetConfig(ExportConfig);
    }

    public static void Restore()
    {
        SetConfig(UserConfig);
    }

    private static void SetConfig(Dictionary<NativeOptionsType, float> config)
    {
        var changedOptions = config.Keys.Where(o => NativeOptions.GetConfig(o) != config[o]).ToArray();
        foreach (var option in changedOptions)
        {
            NativeOptions.SetConfig(option, config[option]);
        }

        NativeOptions.Apply(
            texture_budget: IsChanged(NativeOptionsType.TextureBudget, NativeOptionsType.TextureQuality),
            sharpen_amount: 0,
            hdr: IsChanged(NativeOptionsType.Bloom),
            dof_mode: IsChanged(NativeOptionsType.DepthOfField),
            motion_blur: IsChanged(NativeOptionsType.MotionBlur),
            ssr: 0,
            size: IsChanged(NativeOptionsType.ResolutionScale, NativeOptionsType.DynamicResolution),
            texture_filtering: IsChanged(NativeOptionsType.TextureFiltering),
            trail_amount: 0,
            dynamic_resolution_target: 0);

        int IsChanged(params NativeOptionsType[] options) => changedOptions.Intersect(options).Any() ? 1 : 0;
    }
}
