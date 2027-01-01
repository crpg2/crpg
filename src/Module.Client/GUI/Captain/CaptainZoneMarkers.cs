using Crpg.Module.Modes.Captain.Deployment;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.MissionViews.Singleplayer;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// Surrounds the zone where the captain can place their formations with banners of their team, like in singleplayer, and with a line
/// on the ground, because banners are hard to see from above.
/// </summary>
internal class CaptainZoneMarkers : MissionDeploymentBoundaryMarker
{
    private const int DeploymentEndRemoveReason = 103;
    private const float LineWidth = 0.6f;
    private const float LineElevation = 0.15f;
    private const uint LineColor = 0xE0FFD24A;

    /// <summary>Distance between two points of the line, which follows the ground.</summary>
    private const float LineStep = 2f;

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

        GameEntity line = GameEntity.CreateEmpty(Mission.Scene);
        line.EntityFlags |= EntityFlags.DoNotRenderToEnvmap;
        line.AddMesh(CreateLineMesh(zone));
        _markers.Add(line);
    }

    /// <summary>Made like the border of the map in <c>BoundaryWallView</c>.</summary>
    private Mesh CreateLineMesh(CaptainDeploymentZone zone)
    {
        Vec2[] outerCorners = zone.Corners;
        Vec2[] innerCorners = new CaptainDeploymentZone(zone.Center, zone.Direction, zone.Width - 2 * LineWidth, zone.Depth - 2 * LineWidth).Corners;
        Mesh mesh = Mesh.CreateMesh();
        UIntPtr lockHandle = mesh.LockEditDataWrite();
        for (int i = 0; i < outerCorners.Length; i += 1)
        {
            int next = (i + 1) % outerCorners.Length;
            int segmentsCount = MathF.Ceiling(outerCorners[i].Distance(outerCorners[next]) / LineStep);
            Vec3 outer = GetLinePosition(outerCorners[i]);
            Vec3 inner = GetLinePosition(innerCorners[i]);
            for (int j = 1; j <= segmentsCount; j += 1)
            {
                float progress = (float)j / segmentsCount;
                Vec3 nextOuter = GetLinePosition(Vec2.Lerp(outerCorners[i], outerCorners[next], progress));
                Vec3 nextInner = GetLinePosition(Vec2.Lerp(innerCorners[i], innerCorners[next], progress));
                mesh.AddTriangle(outer, nextOuter, inner, Vec2.Zero, Vec2.Side, Vec2.Forward, LineColor, lockHandle);
                mesh.AddTriangle(inner, nextOuter, nextInner, Vec2.Forward, Vec2.Side, Vec2.One, LineColor, lockHandle);
                outer = nextOuter;
                inner = nextInner;
            }
        }

        mesh.SetMaterial("vertex_color_blend_mat");
        mesh.ComputeNormals();
        mesh.ComputeTangents();
        mesh.RecomputeBoundingBox();
        mesh.UnlockEditDataWrite(lockHandle);
        return mesh;
    }

    private Vec3 GetLinePosition(Vec2 position)
    {
        float groundHeight = Mission.Scene.GetGroundHeightAtPosition(position.ToVec3(1000f));
        return position.ToVec3(MathF.Max(groundHeight, Mission.Scene.GetWaterLevel()) + LineElevation);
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
