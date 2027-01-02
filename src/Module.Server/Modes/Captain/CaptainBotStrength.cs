using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Api.Models.Items;
using Crpg.Module.Common;
using Crpg.Module.Common.Models;
using TaleWorlds.Core;

namespace Crpg.Module.Modes.Captain;

/// <summary>The kinds of troops whose strength was measured. Each one has its numbers in <c>constants.json</c>.</summary>
internal enum CaptainFightingStyle
{
    OneHanded,
    Shield,
    TwoHanded,
    Polearm,
    Spear,
    SpearShield,
    Pike,
    Bow,
    Crossbow,
    Throwing,
}

/// <summary>
/// How strong a bot is, from its armor and from the strongest kind of troop it can be with the weapons it carries and is
/// trained with. The numbers come from thousands of battles between teams of bots. Skills are not part of it, apart from
/// telling which weapons count. Horses don't count either: riders can always fight on foot, so they would otherwise bring
/// more infantry than a captain without a horse. A bad build isn't compensated with more bots either: read "Strength of captain
/// bots" in tools/captain/README.md before changing the formula or its numbers.
/// </summary>
internal class CaptainBotStrength
{
    /// <summary>Written in the logs. Change it with the formula or its numbers, so that rounds can be told apart.</summary>
    public const string Version = "strongest-trained-style-armor-tier-6";

    private const float MaxTier = 10f;
    private const int MinSwingDamage = 20;
    private readonly CrpgConstants _constants;

    public CaptainBotStrength(CrpgConstants constants)
    {
        _constants = constants;
    }

    /// <summary>Whether a bot has something else than its fists to fight with. A ranged weapon only counts with its ammo.</summary>
    public static bool HasUsableWeapon(Equipment equipment)
    {
        ItemObject[] items = GetCarriedItems(equipment);
        return items.Any(i => IsUsableWeapon(i, items));
    }

    public CaptainTroopType GetTroopType(CrpgCharacterCharacteristics characteristics, IList<CrpgEquippedItem> equippedItems)
    {
        Equipment equipment = CrpgCharacterBuilder.CreateCharacterEquipment(equippedItems);
        if (equipment[EquipmentIndex.Horse].Item != null)
        {
            return CaptainTroopType.Cavalry;
        }

        return GetWeapons(equipment, characteristics).style switch
        {
            CaptainFightingStyle.OneHanded => CaptainTroopType.Footman,
            CaptainFightingStyle.Shield => CaptainTroopType.Shieldman,
            CaptainFightingStyle.TwoHanded => CaptainTroopType.TwoHander,
            CaptainFightingStyle.Polearm => CaptainTroopType.Halberdier,
            CaptainFightingStyle.Spear or CaptainFightingStyle.SpearShield => CaptainTroopType.Spearman,
            CaptainFightingStyle.Pike => CaptainTroopType.Pikeman,
            CaptainFightingStyle.Bow => CaptainTroopType.Archer,
            CaptainFightingStyle.Throwing => CaptainTroopType.Skirmisher,

            // Guns count as crossbows.
            _ => GetCarriedItems(equipment).Any(i => i.ItemType == ItemObject.ItemTypeEnum.Crossbow)
                ? CaptainTroopType.Crossbowman
                : CaptainTroopType.Gunner,
        };
    }

    public double Compute(CrpgCharacterCharacteristics characteristics, IList<CrpgEquippedItem> equippedItems)
    {
        return Compute(CrpgCharacterBuilder.CreateCharacterEquipment(equippedItems), characteristics);
    }

    /// <param name="equipment">Equipment of the bot.</param>
    /// <param name="characteristics">Tells which weapons the bot is trained with. Without it, it's trained with all of them.</param>
    public double Compute(Equipment equipment, CrpgCharacterCharacteristics? characteristics = null)
    {
        var (style, weaponTier, backupTier) = GetWeapons(equipment, characteristics);
        int armor = 0;
        for (EquipmentIndex i = EquipmentIndex.ArmorItemBeginSlot; i < EquipmentIndex.ArmorItemEndSlot; i += 1)
        {
            ArmorComponent? component = equipment[i].Item?.ArmorComponent;
            armor += component == null ? 0 : component.HeadArmor + component.BodyArmor + component.ArmArmor + component.LegArmor;
        }

        return Compute(style, armor, weaponTier, backupTier);
    }

    public double Compute(CaptainFightingStyle style, int armor, float weaponTier, float backupTier)
    {
        float[] coefs = _constants.CaptainBotStrengthByFightingStyle[style.ToString()];
        return Math.Exp(coefs[0]
            + GetTierBonus(weaponTier, coefs[1], coefs[2])
            + GetTierBonus(backupTier, coefs[3], coefs[4])
            + _constants.CaptainBotStrengthPerArmor * armor);
    }

    /// <summary>
    /// The strongest kind of troop a bot can be. Each weapon it's trained with is tried as the main one, with and without
    /// its shield, so that no weapon can hide a better one. The other weapons only count as a backup: an archer isn't a
    /// swordsman for carrying a good sword.
    /// </summary>
    public (CaptainFightingStyle style, float weaponTier, float backupTier) GetWeapons(Equipment equipment, CrpgCharacterCharacteristics? characteristics)
    {
        ItemObject[] items = GetCarriedItems(equipment);
        ItemObject[] weapons = items.Where(i => IsUsableWeapon(i, items)).ToArray();
        if (weapons.Length == 0)
        {
            return (CaptainFightingStyle.OneHanded, 0f, 0f);
        }

        ItemObject[] mainWeapons = characteristics == null ? weapons : weapons.Where(w => IsTrainedWith(w, characteristics)).ToArray();
        if (mainWeapons.Length == 0)
        {
            // The bot has to be rated on something.
            mainWeapons = weapons;
        }

        bool hasShield = items.Any(i => i.ItemType == ItemObject.ItemTypeEnum.Shield);
        return mainWeapons
            .SelectMany(main => GetStyles(main, hasShield).Select(style => (
                style,
                weaponTier: main.Tierf,
                backupTier: weapons.Where(w => w.ItemType != main.ItemType).Select(w => w.Tierf).DefaultIfEmpty(0f).Max())))
            .OrderByDescending(w => Compute(w.style, 0, w.weaponTier, w.backupTier))
            .First();
    }

    /// <summary>Goes in straight lines from 0 at tier 0 to its value at the middle tier, then to its value at the maximum tier.</summary>
    private static float GetTierBonus(float tier, float bonusAtMiddleTier, float bonusAtMaxTier)
    {
        float position = Math.Min(Math.Max(tier, 0f), MaxTier) / (MaxTier / 2);
        return position < 1f
            ? bonusAtMiddleTier * position
            : bonusAtMiddleTier + (bonusAtMaxTier - bonusAtMiddleTier) * (position - 1f);
    }

    private static ItemObject[] GetCarriedItems(Equipment equipment)
    {
        return Enumerable.Range((int)EquipmentIndex.WeaponItemBeginSlot, EquipmentIndex.NumAllWeaponSlots - EquipmentIndex.WeaponItemBeginSlot)
            .Select(i => equipment[(EquipmentIndex)i].Item)
            .OfType<ItemObject>()
            .ToArray();
    }

    private static bool IsUsableWeapon(ItemObject item, ItemObject[] items)
    {
        return item.ItemType switch
        {
            ItemObject.ItemTypeEnum.OneHandedWeapon or ItemObject.ItemTypeEnum.TwoHandedWeapon or ItemObject.ItemTypeEnum.Polearm or ItemObject.ItemTypeEnum.Thrown => true,
            ItemObject.ItemTypeEnum.Bow => items.Any(i => i.ItemType == ItemObject.ItemTypeEnum.Arrows),
            ItemObject.ItemTypeEnum.Crossbow => items.Any(i => i.ItemType == ItemObject.ItemTypeEnum.Bolts),
            ItemObject.ItemTypeEnum.Musket or ItemObject.ItemTypeEnum.Pistol => items.Any(i => i.ItemType == ItemObject.ItemTypeEnum.Bullets),
            _ => false,
        };
    }

    private static IEnumerable<CaptainFightingStyle> GetStyles(ItemObject weapon, bool hasShield)
    {
        CaptainFightingStyle style = GetStyle(weapon, false);
        yield return style;
        if (hasShield && GetStyle(weapon, true) != style)
        {
            yield return GetStyle(weapon, true);
        }
    }

    private static CaptainFightingStyle GetStyle(ItemObject weapon, bool hasShield)
    {
        return weapon.ItemType switch
        {
            ItemObject.ItemTypeEnum.OneHandedWeapon => hasShield ? CaptainFightingStyle.Shield : CaptainFightingStyle.OneHanded,
            ItemObject.ItemTypeEnum.TwoHandedWeapon => CaptainFightingStyle.TwoHanded,
            ItemObject.ItemTypeEnum.Polearm when weapon.Weapons.Any(w => w.ItemUsage == "polearm_pike") => CaptainFightingStyle.Pike,
            ItemObject.ItemTypeEnum.Polearm when hasShield && weapon.PrimaryWeapon.WeaponClass == WeaponClass.OneHandedPolearm => CaptainFightingStyle.SpearShield,
            ItemObject.ItemTypeEnum.Polearm => (int)(weapon.PrimaryWeapon.SwingDamageFactor * CrpgStrikeMagnitudeModel.BladeDamageFactorToDamageRatio) > MinSwingDamage ? CaptainFightingStyle.Polearm : CaptainFightingStyle.Spear,
            ItemObject.ItemTypeEnum.Bow => CaptainFightingStyle.Bow,
            ItemObject.ItemTypeEnum.Thrown => CaptainFightingStyle.Throwing,
            _ => CaptainFightingStyle.Crossbow,
        };
    }

    private static float Lerp(float from, float to, float amount)
    {
        return from + (to - from) * Math.Min(Math.Max(amount, 0f), 1f);
    }

    /// <summary>
    /// A bot gets less out of a weapon without proficiency or without the skill that adds to its damage. Both were measured
    /// with melee weapons and multiply each other. A crossbow or a gun has no such skill.
    /// </summary>
    private bool IsTrainedWith(ItemObject weapon, CrpgCharacterCharacteristics characteristics)
    {
        CrpgCharacterWeaponProficiencies proficiencies = characteristics.WeaponProficiencies;
        (int proficiency, int? damageSkill) = weapon.ItemType switch
        {
            ItemObject.ItemTypeEnum.OneHandedWeapon => (proficiencies.OneHanded, characteristics.Skills.PowerStrike),
            ItemObject.ItemTypeEnum.TwoHandedWeapon => (proficiencies.TwoHanded, characteristics.Skills.PowerStrike),
            ItemObject.ItemTypeEnum.Polearm => (proficiencies.Polearm, characteristics.Skills.PowerStrike),
            ItemObject.ItemTypeEnum.Bow => (proficiencies.Bow, characteristics.Skills.PowerDraw),
            ItemObject.ItemTypeEnum.Thrown => (proficiencies.Throwing, characteristics.Skills.PowerThrow),
            _ => (proficiencies.Crossbow, (int?)null),
        };
        float skillWorth = damageSkill == null
            ? 1f
            : Lerp(_constants.CaptainWeaponWorthWithoutDamageSkill, 1f, (float)damageSkill.Value / _constants.CaptainWeaponFullDamageSkill);
        float proficiencyWorth = Lerp(_constants.CaptainWeaponWorthWithoutProficiency, 1f, (float)proficiency / _constants.CaptainWeaponFullProficiency);
        return skillWorth * proficiencyWorth >= _constants.CaptainMainWeaponMinWorth;
    }
}
