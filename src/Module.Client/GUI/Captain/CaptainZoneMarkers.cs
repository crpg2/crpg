using Crpg.Module.Modes.Captain.Deployment;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.MissionViews.Singleplayer;

namespace Crpg.Module.GUI.Captain;

/// <summary>Surrounds the zone where the captain can place their formations with banners of their team, like in singleplayer.</summary>
internal class CaptainZoneMarkers : MissionDeploymentBoundaryMarker
{
    private const int DeploymentEndRemoveReason = 103;

    private readonly List<GameEntity> _markers = new();
    private CrpgCaptainDeploymentClient? _deployment;
    private CaptainDeploymentZone? _markedZone;

    public CaptainZoneMarkers()
        : base("swallowtail_banner", 4f)
    {
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _deployment = Mission.GetMissionBehavior<CrpgCaptainDeploymentClient>();
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        CaptainDeploymentZone? zone = _deployment?.Zone;
        if (zone == _markedZone)
        {
            return;
        }

        RemoveMarkers();
        _markedZone = zone;
        if (zone != null)
        {
            AddMarkers(zone, Mission.PlayerTeam.Banner);
        }
    }

    public override void OnRemoveBehavior()
    {
        RemoveMarkers();
        base.OnRemoveBehavior();
    }

    private void AddMarkers(CaptainDeploymentZone zone, Banner banner)
    {
        Vec2[] corners = zone.Corners;
        for (int i = 0; i < corners.Length; i += 1)
        {
            MarkLine(corners[i].ToVec3(), corners[(i + 1) % corners.Length].ToVec3(), _markers, banner);
        }
    }

    private void RemoveMarkers()
    {
        foreach (GameEntity marker in _markers)
        {
            marker.Remove(DeploymentEndRemoveReason);
        }

        _markers.Clear();
    }
}
