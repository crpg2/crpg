using Crpg.Application.Characters.Models;
using Crpg.Application.Items.Models;

namespace Crpg.Application.Captains.Models;

public record GameCaptainFormationViewModel
{
    /// <summary>Position of the formation in the order bar, from 1.</summary>
    public int Number { get; init; }

    /// <summary>Percentage of the captain's bots that are in this formation.</summary>
    public int Share { get; init; }
    public string PresetName { get; init; } = string.Empty;
    public CharacterCharacteristicsViewModel Characteristics { get; init; } = new();
    public IList<GameEquippedItemViewModel> EquippedItems { get; init; } = Array.Empty<GameEquippedItemViewModel>();
}
