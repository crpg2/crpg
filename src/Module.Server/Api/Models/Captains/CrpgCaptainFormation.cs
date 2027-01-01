using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Api.Models.Items;

namespace Crpg.Module.Api.Models.Captains;

// Copy of Crpg.Application.Captains.Models.GameCaptainFormationViewModel
internal class CrpgCaptainFormation
{
    /// <summary>Position of the formation in the order bar, from 1.</summary>
    public int Number { get; set; }

    /// <summary>Proportion of the captain's bots in this formation, relative to their other formations.</summary>
    public int Share { get; set; }
    public string PresetName { get; set; } = string.Empty;
    public CrpgCharacterCharacteristics Characteristics { get; set; } = new();
    public IList<CrpgEquippedItem> EquippedItems { get; set; } = Array.Empty<CrpgEquippedItem>();
}
