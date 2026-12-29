using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection.FlagMarker.Targets;

namespace Crpg.Module.GUI.Captain;

/// <summary>Name of a captain above one of their formations.</summary>
internal class CaptainFormationMarkerVm : MissionMarkerTargetVM
{
    private readonly Formation _formation;

    public CaptainFormationMarkerVm(Formation formation, MissionPeer captain)
        : base(MissionMarkerType.Peer)
    {
        _formation = formation;
        Captain = captain;
        Name = captain.DisplayedName;
        IsEnabled = true;
        RefreshColor(0, 0);
    }

    public MissionPeer Captain { get; }

    public override Vec3 WorldPosition => _formation
        .GetAveragePositionOfUnits(excludeDetachedUnits: false, excludePlayer: false)
        .ToVec3(_formation.GetFirstUnit().Position.z);

    protected override float HeightOffset => 3f;
}
