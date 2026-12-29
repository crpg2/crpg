using Crpg.Domain.Entities.Items;

namespace Crpg.Application.Items;

internal static class ItemSlotRules
{
    private static readonly ItemSlot[] WeaponSlots =
    {
        ItemSlot.Weapon0,
        ItemSlot.Weapon1,
        ItemSlot.Weapon2,
        ItemSlot.Weapon3,
    };

    private static readonly Dictionary<ItemType, ItemSlot[]> ItemSlotsByType = new()
    {
        [ItemType.HeadArmor] = new[] { ItemSlot.Head },
        [ItemType.ShoulderArmor] = new[] { ItemSlot.Shoulder },
        [ItemType.BodyArmor] = new[] { ItemSlot.Body },
        [ItemType.HandArmor] = new[] { ItemSlot.Hand },
        [ItemType.LegArmor] = new[] { ItemSlot.Leg },
        [ItemType.MountHarness] = new[] { ItemSlot.MountHarness },
        [ItemType.Mount] = new[] { ItemSlot.Mount },
        [ItemType.Shield] = WeaponSlots,
        [ItemType.Bow] = WeaponSlots,
        [ItemType.Crossbow] = WeaponSlots,
        [ItemType.OneHandedWeapon] = WeaponSlots,
        [ItemType.TwoHandedWeapon] = WeaponSlots,
        [ItemType.Polearm] = WeaponSlots,
        [ItemType.Thrown] = WeaponSlots,
        [ItemType.Arrows] = WeaponSlots,
        [ItemType.Bolts] = WeaponSlots,
        [ItemType.Pistol] = WeaponSlots,
        [ItemType.Musket] = WeaponSlots,
        [ItemType.Bullets] = WeaponSlots,
        [ItemType.Banner] = new[] { ItemSlot.WeaponExtra },
    };

    public static bool CanBePutInSlot(Item item, ItemSlot slot)
    {
        return (item.Flags & (ItemFlags.DropOnAnyAction | ItemFlags.DropOnWeaponChange)) != 0
            ? slot == ItemSlot.WeaponExtra
            : ItemSlotsByType[item.Type].Contains(slot);
    }
}
