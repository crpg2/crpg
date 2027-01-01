using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.GUI.Captain;

/// <summary>Button on the card of a formation, to play its subcaptain.</summary>
internal class CaptainTakeoverVm : ViewModel
{
    private readonly Action<Agent> _play;
    private Agent? _agent;
    private bool _isVisible;
    private bool _isPlayed;
    private string _name = string.Empty;

    public CaptainTakeoverVm(int formationNumber, Action<Agent> play)
    {
        FormationNumber = formationNumber;
        _play = play;
    }

    /// <summary>Position of the card in the order bar, from 1.</summary>
    public int FormationNumber { get; }

    [DataSourceProperty]
    public bool IsVisible
    {
        get => _isVisible;
        set => SetField(ref _isVisible, value, nameof(IsVisible));
    }

    /// <summary>Whether the captain comes back to this character when they close the view.</summary>
    [DataSourceProperty]
    public bool IsPlayed
    {
        get => _isPlayed;
        set => SetField(ref _isPlayed, value, nameof(IsPlayed));
    }

    [DataSourceProperty]
    public string Name
    {
        get => _name;
        set => SetField(ref _name, value, nameof(Name));
    }

    /// <summary>What the buttons to play a character say.</summary>
    /// <param name="formationNumber">Null for the main captain.</param>
    /// <param name="isPlayed">Whether it's already the character of the captain.</param>
    public static string GetName(int? formationNumber, bool isPlayed)
    {
        if (isPlayed)
        {
            return new TextObject("{=GhUjifda}You").ToString();
        }

        if (formationNumber == null)
        {
            return new TextObject("{=MK4sr8Ax}Captain").ToString();
        }

        TextObject name = new("{=SIGzfSX5}Takeover {NUMBER}");
        name.SetTextVariable("NUMBER", formationNumber.Value);
        return name.ToString();
    }

    /// <param name="agent">Null if the formation doesn't have a subcaptain.</param>
    /// <param name="playedAgent">Current character of the captain.</param>
    public void Update(Agent? agent, Agent? playedAgent)
    {
        bool isPlayed = agent != null && agent == playedAgent;
        if (Name.Length == 0 || IsPlayed != isPlayed)
        {
            Name = GetName(FormationNumber, isPlayed);
        }

        _agent = agent;
        IsPlayed = isPlayed;
        IsVisible = agent != null;
    }

    public void ExecutePlay()
    {
        if (_agent != null)
        {
            _play(_agent);
        }
    }
}
