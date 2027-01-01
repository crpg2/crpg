using Crpg.Module.Modes.Captain.TopDown;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.GUI.Captain;

internal class CaptainTopDownVm : ViewModel
{
    /// <summary>On each side of the order bar.</summary>
    private const int CardsPerSide = 4;

    private readonly Action<Agent> _play;
    private bool _isActive;
    private bool _isHintVisible;
    private bool _mustChooseCharacter;
    private string _choice = string.Empty;
    private string _choiceWithCaptain = string.Empty;
    private string _choiceWithoutCaptain = string.Empty;
    private string _help = string.Empty;
    private string _hint = string.Empty;

    /// <param name="shootingDistances">Meters that the captain can choose for each formation.</param>
    /// <param name="play">Called with the character to play.</param>
    /// <param name="setShootingDistance">Called with the number of a formation and the distance.</param>
    public CaptainTopDownVm(IReadOnlyList<int> shootingDistances, Action<Agent> play, Action<int, int> setShootingDistance)
    {
        _play = play;
        for (int i = 1; i <= CardsPerSide; i += 1)
        {
            LeftCards.Add(new CaptainCardVm(i, shootingDistances, play, setShootingDistance));
            RightCards.Add(new CaptainCardVm(CardsPerSide + i, shootingDistances, play, setShootingDistance));
        }
    }

    [DataSourceProperty]
    public bool IsActive
    {
        get => _isActive;
        set => SetField(ref _isActive, value, nameof(IsActive));
    }

    /// <summary>Whether the captain is told which key opens the view.</summary>
    [DataSourceProperty]
    public bool IsHintVisible
    {
        get => _isHintVisible;
        set => SetField(ref _isHintVisible, value, nameof(IsHintVisible));
    }

    /// <summary>Whether the captain is told to choose who to play, since their character died.</summary>
    [DataSourceProperty]
    public bool MustChooseCharacter
    {
        get => _mustChooseCharacter;
        set => SetField(ref _mustChooseCharacter, value, nameof(MustChooseCharacter));
    }

    [DataSourceProperty]
    public string Choice
    {
        get => _choice;
        set => SetField(ref _choice, value, nameof(Choice));
    }

    [DataSourceProperty]
    public string Help
    {
        get => _help;
        set => SetField(ref _help, value, nameof(Help));
    }

    [DataSourceProperty]
    public string Hint
    {
        get => _hint;
        set => SetField(ref _hint, value, nameof(Hint));
    }

    [DataSourceProperty]
    public MBBindingList<CaptainCharacterMarkerVm> Markers { get; } = new();

    [DataSourceProperty]
    public MBBindingList<CaptainCardVm> LeftCards { get; } = new();

    [DataSourceProperty]
    public MBBindingList<CaptainCardVm> RightCards { get; } = new();

    public void ShowHint(GameKey viewKey)
    {
        Hint = AddKey(new TextObject("{=ef3Am10F}Press {KEY} to switch to commander view"), viewKey);
        IsHintVisible = true;
    }

    public void Open(CrpgCaptainTopDownClient topDown, GameKey? viewKey)
    {
        foreach (CaptainCardVm card in LeftCards.Concat(RightCards))
        {
            card.Open(topDown);
        }

        _choiceWithCaptain = AddKey(new TextObject("{=0Q5uHePe}You died. Click on a Takeover button, or press {KEY} to play your captain."), viewKey);
        _choiceWithoutCaptain = new TextObject("{=boUClcbc}You died. Click on a Takeover button to play another character.").ToString();
        Help = AddKey(new TextObject("{=kIUOocxx}Click on Takeover to play the subcaptain of a formation. Press {KEY} to go back to your character."), viewKey);
        IsActive = true;
    }

    public void Close()
    {
        IsActive = false;
        Markers.Clear();
    }

    /// <param name="topDown">Characters of the captain.</param>
    /// <param name="playedAgent">The one they play. Null if they have to choose one.</param>
    /// <param name="camera">Camera of the view.</param>
    /// <param name="areCardsOnSides">False with a gamepad, which moves the cards of the order bar.</param>
    public void Update(CrpgCaptainTopDownClient topDown, Agent? playedAgent, Camera camera, bool areCardsOnSides)
    {
        MustChooseCharacter = topDown.MustChooseCharacter;
        Choice = topDown.MainCaptain?.IsActive() == true ? _choiceWithCaptain : _choiceWithoutCaptain;
        List<(int? formationNumber, Agent agent)> characters = topDown.Subcaptains
            .Select(s => ((int?)s.formationNumber, s.agent))
            .ToList();
        if (topDown.MainCaptain != null)
        {
            characters.Add((null, topDown.MainCaptain));
        }

        characters.RemoveAll(c => !c.agent.IsActive());
        UpdateMarkers(characters, playedAgent, camera);
        foreach (CaptainCardVm card in LeftCards.Concat(RightCards))
        {
            card.Update(areCardsOnSides ? characters.FirstOrDefault(c => c.formationNumber == card.FormationNumber).agent : null, playedAgent);
        }
    }

    private static string AddKey(TextObject text, GameKey? key)
    {
        TextObject? keyName = key == null ? null : Game.Current.GameTextManager.GetHotKeyGameTextFromKeyID(key.ToString());
        text.SetTextVariable("KEY", keyName?.ToString() ?? string.Empty);
        return text.ToString();
    }

    private void UpdateMarkers(List<(int? formationNumber, Agent agent)> characters, Agent? playedAgent, Camera camera)
    {
        for (int i = Markers.Count - 1; i >= 0; i -= 1)
        {
            if (characters.All(c => c.agent != Markers[i].Agent))
            {
                Markers.RemoveAt(i);
            }
        }

        foreach (var (formationNumber, agent) in characters)
        {
            CaptainCharacterMarkerVm? marker = Markers.FirstOrDefault(m => m.Agent == agent);
            if (marker == null)
            {
                marker = new CaptainCharacterMarkerVm(agent, formationNumber, _play);
                Markers.Add(marker);
            }

            marker.IsPlayed = agent == playedAgent;
            marker.UpdateScreenPosition(camera);
        }
    }
}
