using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Crpg.Module.GUI.Captain;

internal class CaptainUnarmedVm : ViewModel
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

    /// <param name="formationNumbers">Only 0 if the captain has no formation: their bots copy their character.</param>
    public void Show(IList<int> formationNumbers)
    {
        IsVisible = formationNumbers.Count != 0;
        if (!IsVisible)
        {
            return;
        }

        TextObject title = formationNumbers[0] == 0
            ? new TextObject("{=cCByhoY0}You can't join a team: your character has no usable weapon")
            : new TextObject("{=5hW4Xtvu}You can't join a team: {?IS_PLURAL}formations {NUMBERS} have{?}formation {NUMBERS} has{\\?} no usable weapon");
        title.SetTextVariable("NUMBERS", string.Join(", ", formationNumbers));
        title.SetTextVariable("IS_PLURAL", formationNumbers.Count > 1 ? 1 : 0);
        Title = title.ToString();
        Help = new TextObject("{=rXu47LcJ}Equip or repair a melee or throwing weapon, or a ranged one with its ammunition, on c-rpg.eu. You will then join a team automatically before the next round.").ToString();
    }
}
