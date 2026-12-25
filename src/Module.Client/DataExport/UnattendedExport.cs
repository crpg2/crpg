using Crpg.Module.Helpers;
using TaleWorlds.Engine;
using Debug = TaleWorlds.Library.Debug;
using Path = System.IO.Path;

namespace Crpg.Module.DataExport;

/// <summary>
/// Runs the exports listed in the launch argument <c>/crpg_export items,thumbnails</c> without any user input, then
/// quits the game. The file <c>ModuleData/export-succeeded</c> is created if they all succeeded.
/// </summary>
internal static class UnattendedExport
{
    private const string LaunchArgument = "/crpg_export";

    private static readonly string[] Exports = ParseLaunchArgument();

    private static bool _mainMenuOpened;
    private static Task? _exportTask;
    private static bool _quitting;

    public static void SkipIntroVideo()
    {
        if (Exports.Length > 0)
        {
            ReflectionHelper.SetField(TaleWorlds.MountAndBlade.Module.CurrentModule, "_splashScreenPlayed", true);
        }
    }

    public static void OnMainMenuOpened()
    {
        _mainMenuOpened = true;
    }

    public static void Tick()
    {
        if (Exports.Length == 0 || !_mainMenuOpened || _quitting || LoadingWindow.IsLoadingWindowActive)
        {
            return;
        }

        _exportTask ??= RunExports();
        if (!_exportTask.IsCompleted)
        {
            return;
        }

        if (_exportTask.IsFaulted)
        {
            Debug.Print($"cRPG export failed: {_exportTask.Exception}", color: Debug.DebugColor.Red);
        }
        else
        {
            // The exit code can't be used because the game doesn't return 0 when it quits normally.
            File.WriteAllText(Path.Combine(ItemExporter.ModuleDataPath, "export-succeeded"), string.Empty);
        }

        _quitting = true;
        Utilities.QuitGame();
    }

    private static async Task RunExports()
    {
        foreach (string export in Exports)
        {
            switch (export)
            {
                case "items":
                    ItemExporter.ExportItems();
                    break;
                case "thumbnails":
                    await ItemExporter.ExportItemThumbnails();
                    break;
                default:
                    throw new ArgumentException($"Unknown export '{export}'");
            }
        }
    }

    private static string[] ParseLaunchArgument()
    {
        string[] args = Utilities.GetFullCommandLineString().Split(' ');
        int index = Array.IndexOf(args, LaunchArgument);
        return index == -1 || index == args.Length - 1
            ? Array.Empty<string>()
            : args[index + 1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
    }
}
