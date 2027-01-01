using Crpg.Module.Modes.Captain.Shooting;
using Crpg.Module.Modes.Captain.TopDown;
using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// What is added to the card of a formation: a button to play its subcaptain, and the distance its archers shoot from.
/// </summary>
internal class CaptainCardVm : ViewModel
{
    private readonly Action<Agent> _play;
    private Agent? _agent;
    private bool _isVisible;
    private bool _isPlayed;
    private bool _hasArchers;
    private bool _isShootingDistanceVisible;
    private string _name = string.Empty;

    /// <param name="formationNumber">Position of the card in the order bar, from 1.</param>
    /// <param name="shootingDistances">Meters the captain can choose.</param>
    /// <param name="play">Called with the subcaptain to play.</param>
    /// <param name="setShootingDistance">Called with the number of the formation and the distance.</param>
    public CaptainCardVm(int formationNumber, IEnumerable<int> shootingDistances, Action<Agent> play, Action<int, int> setShootingDistance)
    {
        FormationNumber = formationNumber;
        _play = play;

        int[] distances = shootingDistances.Prepend(SetCaptainShootingDistance.AutomaticDistance).ToArray();
        ShootingDistance = new SelectorVM<SelectorItemVM>(distances.Select(GetDistanceName), 0, null);
        ShootingDistance.SetOnChangeAction(s =>
        {
            // Nothing is selected anymore when the game removes the items, at the end of the mission.
            if (s.SelectedIndex >= 0)
            {
                setShootingDistance(FormationNumber, distances[s.SelectedIndex]);
            }
        });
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

    /// <summary>The choice stays the same when the view is closed and in the next rounds, like on the server.</summary>
    [DataSourceProperty]
    public SelectorVM<SelectorItemVM> ShootingDistance { get; }

    [DataSourceProperty]
    public bool IsShootingDistanceVisible
    {
        get => _isShootingDistanceVisible;
        set => SetField(ref _isShootingDistanceVisible, value, nameof(IsShootingDistanceVisible));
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

    /// <summary>Has to be called when the view opens, because it looks at the weapons of all the soldiers.</summary>
    public void Open(CrpgCaptainTopDownClient topDown)
    {
        _hasArchers = topDown.HasArchers(FormationNumber);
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
        IsShootingDistanceVisible = IsVisible && _hasArchers;
    }

    public void ExecutePlay()
    {
        if (_agent != null)
        {
            _play(_agent);
        }
    }

    private static string GetDistanceName(int distance)
    {
        TextObject name = distance == SetCaptainShootingDistance.AutomaticDistance
            ? new TextObject("{=Bh4yJZKH}Range: auto")
            : new TextObject("{=KvZFYxJn}Range: {DISTANCE} m");
        name.SetTextVariable("DISTANCE", distance);
        return name.ToString();
    }
}
