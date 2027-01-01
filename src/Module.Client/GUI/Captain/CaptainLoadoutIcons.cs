using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Common;
using Crpg.Module.Modes.Captain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.GUI.Captain;

/// <summary>What the soldiers of a formation carry: a big icon for what they fight with, and small ones for the rest.</summary>
internal static class CaptainLoadoutIcons
{
    private static readonly EquipmentIndex[] WeaponSlots =
    {
        EquipmentIndex.Weapon0, EquipmentIndex.Weapon1, EquipmentIndex.Weapon2, EquipmentIndex.Weapon3, EquipmentIndex.ExtraWeaponSlot,
    };

    /// <summary>
    /// The most common loadout of the formation, since soldiers can be moved from one to another. Null if there are only players
    /// or soldiers without weapons in it.
    /// </summary>
    public static (CaptainLoadoutIcon main, CaptainLoadoutIcon[] others)? Get(Formation formation)
    {
        Dictionary<string, (CaptainLoadoutIcon main, CaptainLoadoutIcon[] others, int count)> loadouts = new();
        formation.ApplyActionOnEachUnit(agent =>
        {
            if (agent.IsPlayerControlled || Get(agent) is not { } loadout)
            {
                return;
            }

            string key = $"{loadout.main} {string.Join(" ", loadout.others)}";
            int count = loadouts.TryGetValue(key, out var sameLoadout) ? sameLoadout.count : 0;
            loadouts[key] = (loadout.main, loadout.others, count + 1);
        });

        if (loadouts.Count == 0)
        {
            return null;
        }

        var (main, others, _) = loadouts.Values.OrderByDescending(l => l.count).First();
        return (main, others);
    }

    private static (CaptainLoadoutIcon main, CaptainLoadoutIcon[] others)? Get(Agent agent)
    {
        // Not the spawn equipment: clients only know the armor and the horse in it.
        ItemObject[] items = WeaponSlots.Select(s => agent.Equipment[s].Item).Where(i => i != null).ToArray();
        HashSet<CaptainLoadoutIcon> icons = new(items.Select(i => GetIcon(i.ItemType)).OfType<CaptainLoadoutIcon>());
        CrpgCharacterWeaponProficiencies? proficiencies = GetCharacteristics(agent)?.WeaponProficiencies;
        ItemObject? mainWeapon = items
            .Where(i => HasAmmo(i, items) && GetIcon(i.ItemType) is not (null or CaptainLoadoutIcon.Shield))
            .OrderByDescending(i => proficiencies == null ? 0 : GetProficiency(proficiencies, i.ItemType))
            .ThenBy(i => GetIcon(i.ItemType))
            .FirstOrDefault();
        if (mainWeapon == null)
        {
            return null;
        }

        // Soldiers who fight behind a shield are known for it.
        bool isMainWeaponUsedWithShield = mainWeapon.PrimaryWeapon.WeaponClass is WeaponClass.OneHandedSword or WeaponClass.OneHandedAxe
            or WeaponClass.Mace or WeaponClass.Dagger or WeaponClass.OneHandedPolearm;
        CaptainLoadoutIcon main = isMainWeaponUsedWithShield && icons.Contains(CaptainLoadoutIcon.Shield)
            ? CaptainLoadoutIcon.Shield
            : GetIcon(mainWeapon.ItemType)!.Value;
        if (agent.HasMount)
        {
            icons.Add(CaptainLoadoutIcon.Mount);
        }

        icons.Remove(main);
        return (main, icons.OrderBy(i => i).ToArray());
    }

    private static CaptainLoadoutIcon? GetIcon(ItemObject.ItemTypeEnum itemType)
    {
        return itemType switch
        {
            ItemObject.ItemTypeEnum.Bow => CaptainLoadoutIcon.Bow,
            ItemObject.ItemTypeEnum.Crossbow or ItemObject.ItemTypeEnum.Musket or ItemObject.ItemTypeEnum.Pistol => CaptainLoadoutIcon.Crossbow,
            ItemObject.ItemTypeEnum.Shield => CaptainLoadoutIcon.Shield,
            ItemObject.ItemTypeEnum.Thrown => CaptainLoadoutIcon.Throwing,
            ItemObject.ItemTypeEnum.TwoHandedWeapon => CaptainLoadoutIcon.TwoHanded,
            ItemObject.ItemTypeEnum.Polearm => CaptainLoadoutIcon.Polearm,
            ItemObject.ItemTypeEnum.OneHandedWeapon => CaptainLoadoutIcon.OneHanded,
            _ => null,
        };
    }

    private static bool HasAmmo(ItemObject weapon, ItemObject[] items)
    {
        ItemObject.ItemTypeEnum? ammoType = weapon.ItemType switch
        {
            ItemObject.ItemTypeEnum.Bow => ItemObject.ItemTypeEnum.Arrows,
            ItemObject.ItemTypeEnum.Crossbow => ItemObject.ItemTypeEnum.Bolts,
            ItemObject.ItemTypeEnum.Musket or ItemObject.ItemTypeEnum.Pistol => ItemObject.ItemTypeEnum.Bullets,
            _ => null,
        };
        return ammoType == null || items.Any(i => i.ItemType == ammoType);
    }

    private static int GetProficiency(CrpgCharacterWeaponProficiencies proficiencies, ItemObject.ItemTypeEnum itemType)
    {
        return itemType switch
        {
            ItemObject.ItemTypeEnum.OneHandedWeapon => proficiencies.OneHanded,
            ItemObject.ItemTypeEnum.TwoHandedWeapon => proficiencies.TwoHanded,
            ItemObject.ItemTypeEnum.Polearm => proficiencies.Polearm,
            ItemObject.ItemTypeEnum.Bow => proficiencies.Bow,
            ItemObject.ItemTypeEnum.Thrown => proficiencies.Throwing,
            _ => proficiencies.Crossbow,
        };
    }

    /// <summary>Null for the bots without captain.</summary>
    private static CrpgCharacterCharacteristics? GetCharacteristics(Agent agent)
    {
        var user = agent.OwningAgentMissionPeer?.GetComponent<CrpgPeer>()?.User;
        return user == null ? null : CaptainBots.GetFormation(user, agent.Character)?.Characteristics ?? user.Character.Characteristics;
    }
}
