using Crpg.Domain.Entities.Items;

namespace Crpg.Domain.Entities.Captains;

/// <summary>
/// Item carried by the bots of a <see cref="CaptainPreset"/>. The same <see cref="Items.UserItem"/> can be in any number of
/// presets, and equipped by characters at the same time.
/// </summary>
public class CaptainPresetItem
{
    public int CaptainPresetId { get; set; }
    public ItemSlot Slot { get; set; }
    public int UserItemId { get; set; }

    public CaptainPreset? CaptainPreset { get; set; }
    public UserItem? UserItem { get; set; }
}
