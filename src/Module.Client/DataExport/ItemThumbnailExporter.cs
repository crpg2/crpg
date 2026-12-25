using Crpg.Module.HarmonyPatches;
using Crpg.Module.Helpers;
using ImageMagick;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Tableaus;
using TaleWorlds.MountAndBlade.View.Tableaus.Thumbnails;
using Path = System.IO.Path;

namespace Crpg.Module.DataExport;

/// <summary>
/// Renders item thumbnails to WebP files. The game keeps every rendered texture in memory, so items are rendered in
/// batches and the textures of a batch are freed once its files are written.
/// </summary>
internal static class ItemThumbnailExporter
{
    private const int BatchSize = 32;
    private const float StallTimeoutSeconds = 120f;
    private const uint WebpWidth = 512;
    private const uint WebpHeight = 240;
    private const uint WebpQuality = 90;

    /// <summary>Index of the scene used by the game for items in <see cref="BannerlordTableauManager.TableauCharacterScenes"/>.</summary>
    private const int ItemSceneIndex = 2;

    /// <summary>Native's scn_item_tableau with white lights and wider cameras.</summary>
    private const string SceneName = "crpg_item_tableau";
#if CRPG_EDITOR
    private const string SceneModuleId = "cRPG Editor";
#else
    private const string SceneModuleId = "cRPG";
#endif

    private static readonly Queue<ItemObject> PendingItems = new();
    private static readonly HashSet<string> RenderingPaths = new();
    private static readonly List<Task> Conversions = new();

    private static TaskCompletionSource<int>? _completion;
    private static Scene? _scene;
    private static Scene? _nativeScene;
    private static string _outputPath = string.Empty;
    private static int _itemsCount;
    private static float _secondsSinceProgress;

    /// <summary>Starts the export. <see cref="Tick"/> has to be called every frame for it to progress.</summary>
    /// <returns>A task that completes with the number of exported thumbnails.</returns>
    public static Task<int> Start(IReadOnlyCollection<ItemObject> items, string outputPath)
    {
        if (_completion is { Task.IsCompleted: false })
        {
            throw new InvalidOperationException("Item thumbnails are already being exported");
        }

        ExportGraphics.Apply();
        _scene ??= LoadScene();
        Directory.CreateDirectory(outputPath);
        foreach (string file in Directory.GetFiles(outputPath))
        {
            File.Delete(file);
        }

        _completion = new TaskCompletionSource<int>();
        _outputPath = outputPath;
        _itemsCount = items.Count;
        _secondsSinceProgress = 0f;
        foreach (var item in items)
        {
            PendingItems.Enqueue(item);
        }

        _nativeScene = BannerlordTableauManager.TableauCharacterScenes[ItemSceneIndex];
        BannerlordTableauManager.TableauCharacterScenes[ItemSceneIndex] = _scene;
        RegisterRenderRequestPatch.IsEnabled = true;
        return _completion.Task;
    }

    public static void Tick(float delta)
    {
        if (_completion == null || _completion.Task.IsCompleted)
        {
            return;
        }

        if (RenderingPaths.Count > 0)
        {
            string[] writtenPaths = RenderingPaths.Where(IsWritten).ToArray();
            foreach (string path in writtenPaths)
            {
                RenderingPaths.Remove(path);
                Conversions.Add(Task.Run(() => ConvertToWebp(path)));
            }

            _secondsSinceProgress = writtenPaths.Length > 0 ? 0f : _secondsSinceProgress + delta;
            if (_secondsSinceProgress > StallTimeoutSeconds)
            {
                string missing = string.Join(", ", RenderingPaths.Select(Path.GetFileNameWithoutExtension));
                Finish(new TimeoutException($"These thumbnails were never rendered: {missing}"));
            }
            else if (RenderingPaths.Count == 0)
            {
                ThumbnailCacheManager.Current.ForceClearAllCache(false);
            }

            return;
        }

        if (PendingItems.Count > 0)
        {
            for (int i = 0; i < BatchSize && PendingItems.Count > 0; i++)
            {
                Render(PendingItems.Dequeue());
            }

            return;
        }

        var conversions = Task.WhenAll(Conversions);
        if (conversions.IsCompleted)
        {
            Finish(conversions.Exception);
        }
    }

    private static Scene LoadScene()
    {
        var scene = Scene.CreateNewScene(enable_decals: false);
        SceneInitializationData initData = new(true) { InitPhysicsWorld = false, DoNotUseLoadingScreen = true };
        scene.Read(SceneName, SceneModuleId, ref initData);
        var creatorView = (ThumbnailCreatorView)ReflectionHelper.GetField(ThumbnailCacheManager.Current, "_thumbnailCreatorView")!;
        creatorView.RegisterScene(scene);
        return scene;
    }

    private static void Render(ItemObject item)
    {
        // Bannerlord generates image thumbnails by loading the 3D texture, spawning a camera and taking a screenshot
        // from it. For each item type, a different camera angle is used. For shields and hand armors, it seems like
        // they are placed on an agent. To do that without spawning an agent, their type is overriden by one that
        // does not need an agent. It was observed that the bow's camera angle and the animal's camera angle were
        // good substitute for respectively shield and hand armor.
        item.Type = item.Type switch
        {
            ItemObject.ItemTypeEnum.Shield => ItemObject.ItemTypeEnum.Bow,
            ItemObject.ItemTypeEnum.HandArmor => ItemObject.ItemTypeEnum.Animal,
            ItemObject.ItemTypeEnum.Musket => ItemObject.ItemTypeEnum.Crossbow,
            ItemObject.ItemTypeEnum.Pistol => ItemObject.ItemTypeEnum.Crossbow,
            _ => item.Type,
        };

        // Banners don't have heirloom levels.
        string baseId = item.StringId.EndsWith("_h0")
            ? item.StringId.Substring(0, item.StringId.Length - "_h0".Length)
            : item.StringId;
        string path = Path.Combine(_outputPath, baseId + ".png");
        RenderingPaths.Add(path);

        // Texture.SaveToFile doesn't accept absolute paths
        ThumbnailCacheManager.Current.CreateTexture(
            new ItemThumbnailCreationData(item, null, texture => texture.SaveToFile(path, true), null));
    }

    private static bool IsWritten(string path)
    {
        try
        {
            using FileStream file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return file.Length > 0;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static void ConvertToWebp(string path)
    {
        using (MagickImage image = new(path))
        {
            // The game saves textures with red and blue swapped when it is not running in editor mode.
#if !CRPG_EDITOR
            image.ColorMatrix(new MagickColorMatrix(3, 0, 0, 1, 0, 1, 0, 1, 0, 0));
#endif
            image.FilterType = FilterType.Lanczos;
            image.Resize(WebpWidth, WebpHeight);
            image.Quality = WebpQuality;
            image.Settings.SetDefine(MagickFormat.WebP, "method", "6");
            image.Write(Path.ChangeExtension(path, ".webp"), MagickFormat.WebP);
        }

        File.Delete(path);
    }

    private static void Finish(Exception? error)
    {
        ExportGraphics.Restore();
        RegisterRenderRequestPatch.IsEnabled = false;
        BannerlordTableauManager.TableauCharacterScenes[ItemSceneIndex] = _nativeScene!;
        PendingItems.Clear();
        RenderingPaths.Clear();
        Conversions.Clear();
        if (error == null)
        {
            _completion!.SetResult(_itemsCount);
        }
        else
        {
            _completion!.SetException(error);
        }
    }
}
