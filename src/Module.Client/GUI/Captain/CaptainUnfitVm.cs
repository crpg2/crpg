using Crpg.Module.Modes.Captain;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Crpg.Module.GUI.Captain;

internal class CaptainUnfitVm : ViewModel
{
    private bool _isVisible;
    private string _title = string.Empty;
    private string _help = string.Empty;

    [DataSourceProperty]
    public bool IsVisible
    {
        get => _isVisible;
        set => SetField(ref _isVisible, value, nameof(IsVisible));
    }

    [DataSourceProperty]
    public string Title
    {
        get => _title;
        set => SetField(ref _title, value, nameof(Title));
    }

    [DataSourceProperty]
    public string Help
    {
        get => _help;
        set => SetField(ref _help, value, nameof(Help));
    }

    public void Show(CaptainUnfitFormations formations)
    {
        IsVisible = !formations.IsEmpty;
        if (!IsVisible)
        {
            return;
        }

        List<string> titles = new();
        List<string> helps = new();
        if (formations.Unarmed.Count != 0)
        {
            titles.Add(CreateTitle(
                formations.Unarmed,
                "{=cCByhoY0}You can't join a team: your character has no usable weapon",
                "{=5hW4Xtvu}You can't join a team: {?IS_PLURAL}formations {NUMBERS} have{?}formation {NUMBERS} has{\\?} no usable weapon"));
            helps.Add(new TextObject("{=DYSL4QrW}Equip or repair a melee or throwing weapon, or a ranged one with its ammunition, on c-rpg.eu.").ToString());
        }

        if (formations.Unspent.Count != 0)
        {
            titles.Add(CreateTitle(
                formations.Unspent,
                "{=6cxPh1eQ}You can't join a team: the attribute and skill points of your character are not spent",
                "{=sgVCY81C}You can't join a team: the attribute and skill points of {?IS_PLURAL}formations {NUMBERS}{?}formation {NUMBERS}{\\?} are not spent"));
            helps.Add(new TextObject("{=l9AQriKC}Spend them under Characteristics on c-rpg.eu, then save.").ToString());
        }

        helps.Add(new TextObject("{=Wj3iXDUj}You will then join a team automatically before the next round.").ToString());
        Title = string.Join("\n", titles);
        Help = string.Join(" ", helps);
    }

    /// <param name="formationNumbers">Only 0 if the captain has no formation: their bots copy their character.</param>
    private static string CreateTitle(IReadOnlyList<int> formationNumbers, string characterText, string formationsText)
    {
        TextObject title = new(formationNumbers[0] == 0 ? characterText : formationsText);
        title.SetTextVariable("NUMBERS", string.Join(", ", formationNumbers));
        title.SetTextVariable("IS_PLURAL", formationNumbers.Count > 1 ? 1 : 0);
        return title.ToString();
    }
}
