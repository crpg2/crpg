using System.Globalization;
using System.Windows;

namespace LauncherV3;

/// <summary>
/// Interaction logic for App.xaml.
/// </summary>
public partial class App : Application
{
    private const string DataFolderArgument = "--data-folder";

    public static string? DataFolder { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => a.StartsWith(DataFolderArgument, StringComparison.Ordinal)))
        {
            DataFolder = e.Args is [DataFolderArgument, { Length: > 0 } folder]
                ? folder
                : throw new ArgumentException($"Expected {DataFolderArgument} <folder>");
        }

        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        base.OnStartup(e);
    }
}
