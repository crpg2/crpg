using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.GUI.Captain;

internal class CaptainFormationMarkersVm : ViewModel
{
    private readonly Dictionary<Formation, CaptainFormationMarkerVm> _markersByFormation = new();

    [DataSourceProperty]
    public MBBindingList<CaptainFormationMarkerVm> Markers { get; } = new();

    /// <summary>Shows the formations of the other captains of the team where they are now.</summary>
    public void Update(Team team, Camera camera)
    {
        foreach (Formation formation in team.FormationsIncludingEmpty)
        {
            Agent? soldier = formation.CountOfUnits == 0 ? null : formation.GetFirstUnit();
            MissionPeer? captain = soldier?.OwningAgentMissionPeer ?? soldier?.MissionPeer;
            if (captain is { IsMine: true })
            {
                captain = null;
            }

            if (_markersByFormation.TryGetValue(formation, out CaptainFormationMarkerVm? marker) && marker.Captain != captain)
            {
                Markers.Remove(marker);
                _markersByFormation.Remove(formation);
                marker = null;
            }

            if (captain == null)
            {
                continue;
            }

            if (marker == null)
            {
                marker = new CaptainFormationMarkerVm(formation, captain);
                _markersByFormation.Add(formation, marker);
                Markers.Add(marker);
            }

            marker.UpdateScreenPosition(camera);
        }
    }

    public void Clear()
    {
        Markers.Clear();
        _markersByFormation.Clear();
    }
}
