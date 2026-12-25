using Crpg.Module.HarmonyPatches;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Tableaus;
using TaleWorlds.MountAndBlade.View.Tableaus.Thumbnails;
using Path = System.IO.Path;

namespace Crpg.Module.DataExport;

/// <summary>
/// Renders item thumbnails to PNG files. The game keeps every rendered texture in memory, so items are rendered in
/// batches and the textures of a batch are freed once its files are written.
/// </summary>
internal static class ItemThumbnailExporter
{
    private const int BatchSize = 32;
    private const float StallTimeoutSeconds = 120f;

    private static readonly Queue<ItemObject> PendingItems = new();
    private static readonly HashSet<string> RenderingPaths = new();

    private static TaskCompletionSource<int>? _completion;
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

        Directory.CreateDirectory(outputPath);
        foreach (string file in Directory.GetFiles(outputPath, "*.png"))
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

        // Same sun as scn_item_tableau but white, its default color tints the thumbnails.
        Vec3 sunColor = new(1f, 1f, 1f);
        BannerlordTableauManager.TableauCharacterScenes[2].SetSun(ref sunColor, altitude: 70f, angle: 0f, intensity: 5f);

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
            _secondsSinceProgress = RenderingPaths.RemoveWhere(IsWritten) > 0 ? 0f : _secondsSinceProgress + delta;
            if (_secondsSinceProgress > StallTimeoutSeconds)
            {
                string missing = string.Join(", ", RenderingPaths.Select(Path.GetFileNameWithoutExtension));
                Finish(new TimeoutException($"These thumbnails were never rendered: {missing}"));
                return;
            }

            if (RenderingPaths.Count > 0)
            {
                return;
            }

            ThumbnailCacheManager.Current.ForceClearAllCache(false);
        }

        if (PendingItems.Count == 0)
        {
            Finish(null);
            return;
        }

        for (int i = 0; i < BatchSize && PendingItems.Count > 0; i++)
        {
            Render(PendingItems.Dequeue());
        }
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

        string baseId = item.StringId.Substring(0, item.StringId.Length - "_h0".Length);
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

    private static void Finish(Exception? error)
    {
        RegisterRenderRequestPatch.IsEnabled = false;
        PendingItems.Clear();
        RenderingPaths.Clear();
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
