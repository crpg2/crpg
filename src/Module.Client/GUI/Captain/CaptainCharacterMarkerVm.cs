using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection.FlagMarker.Targets;

namespace Crpg.Module.GUI.Captain;

/// <summary>Button above a character that the captain can play.</summary>
internal class CaptainCharacterMarkerVm : MissionMarkerTargetVM
{
    private readonly int? _formationNumber;
    private readonly Action<Agent> _play;
    private bool _isPlayed;

    /// <param name="agent">The character.</param>
    /// <param name="formationNumber">Formation of the subcaptain in the order bar, or null for the main captain.</param>
    /// <param name="play">What the button does.</param>
    public CaptainCharacterMarkerVm(Agent agent, int? formationNumber, Action<Agent> play)
        : base(MissionMarkerType.Peer)
    {
        _formationNumber = formationNumber;
        _play = play;
        Agent = agent;
        Name = CaptainTakeoverVm.GetName(formationNumber, isPlayed: false);
        IsEnabled = true;
    }

    public Agent Agent { get; }

    public override Vec3 WorldPosition => Agent.Position;

    /// <summary>Whether the captain comes back to this character when they close the view.</summary>
    [DataSourceProperty]
    public bool IsPlayed
    {
        get => _isPlayed;
        set
        {
            if (SetField(ref _isPlayed, value, nameof(IsPlayed)))
            {
                Name = CaptainTakeoverVm.GetName(_formationNumber, value);
            }
        }
    }

    protected override float HeightOffset => 4f;

    public void ExecutePlay() => _play(Agent);
}
