using Crpg.Module.Modes.Captain;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.Objects;

namespace Crpg.Module.GUI.Captain;

internal class CaptainFlagMarkersVm : ViewModel
{
    private readonly CrpgCaptainClient _captainClient;

    public CaptainFlagMarkersVm(CrpgCaptainClient captainClient)
    {
        _captainClient = captainClient;
        foreach (FlagCapturePoint flag in captainClient.AllCapturePoints)
        {
            Markers.Add(new CaptainFlagMarkerVm(flag));
        }
    }

    [DataSourceProperty]
    public MBBindingList<CaptainFlagMarkerVm> Markers { get; } = new();

    /// <summary>Shows the flag of the round.</summary>
    /// <param name="camera">Camera of the screen.</param>
    /// <param name="showPossibleFlags">Before the flag comes up, whether to show all the places where it can.</param>
    public void Update(Camera camera, bool showPossibleFlags)
    {
        bool isFlagUp = Markers.Any(m => !m.TargetFlag.IsDeactivated);
        foreach (CaptainFlagMarkerVm marker in Markers)
        {
            if (!marker.TargetFlag.IsDeactivated)
            {
                marker.ShowFlag(camera, _captainClient.GetFlagOwner(marker.TargetFlag));
            }
            else if (showPossibleFlags && !isFlagUp)
            {
                marker.ShowPossibleFlag(camera);
            }
            else
            {
                marker.Hide();
            }
        }
    }

    public void Hide()
    {
        foreach (CaptainFlagMarkerVm marker in Markers)
        {
            marker.Hide();
        }
    }
}
