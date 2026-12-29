using Crpg.Application.Characters.Models;
using Crpg.Application.Common;
using Crpg.Application.Common.Results;
using Crpg.Common.Helpers;
using Crpg.Domain.Entities.Characters;

namespace Crpg.Application.Characters;

/// <summary>Rules to spend the points of a character, or of anything built like one.</summary>
internal static class CharacteristicPointsSpender
{
    /// <summary>
    /// Raises <paramref name="stats"/> to <paramref name="newStats"/> and removes the points it costs. If an error is
    /// returned, <paramref name="stats"/> may have been partially modified and must not be saved.
    /// </summary>
    public static Error? Spend(CharacterCharacteristics stats, CharacterCharacteristicsViewModel newStats, Constants constants)
    {
        try
        {
            return SpendPoints(stats, newStats, constants);
        }
        catch (CharacteristicDecreasedException)
        {
            return CommonErrors.CharacteristicDecreased();
        }
    }

    private static Error? SpendPoints(CharacterCharacteristics stats, CharacterCharacteristicsViewModel newStats, Constants constants)
    {
        long attributesDelta = CheckedDelta(stats.Attributes.Strength, newStats.Attributes.Strength)
                              + CheckedDelta(stats.Attributes.Agility, newStats.Attributes.Agility);
        if (attributesDelta > stats.Attributes.Points)
        {
            return CommonErrors.NotEnoughAttributePoints(attributesDelta, stats.Attributes.Points);
        }

        stats.WeaponProficiencies.Points += WeaponProficienciesPointsForAgility(newStats.Attributes.Agility, constants)
                                            - WeaponProficienciesPointsForAgility(stats.Attributes.Agility, constants);

        long skillsDelta = CheckedDelta(stats.Skills.IronFlesh, newStats.Skills.IronFlesh)
                          + CheckedDelta(stats.Skills.PowerStrike, newStats.Skills.PowerStrike)
                          + CheckedDelta(stats.Skills.PowerDraw, newStats.Skills.PowerDraw)
                          + CheckedDelta(stats.Skills.PowerThrow, newStats.Skills.PowerThrow)
                          + CheckedDelta(stats.Skills.Athletics, newStats.Skills.Athletics)
                          + CheckedDelta(stats.Skills.Riding, newStats.Skills.Riding)
                          + CheckedDelta(stats.Skills.WeaponMaster, newStats.Skills.WeaponMaster)
                          + CheckedDelta(stats.Skills.MountedArchery, newStats.Skills.MountedArchery)
                          + CheckedDelta(stats.Skills.Shield, newStats.Skills.Shield);
        if (skillsDelta > stats.Skills.Points)
        {
            return CommonErrors.NotEnoughSkillPoints(skillsDelta, stats.Skills.Points);
        }

        stats.WeaponProficiencies.Points += WeaponProficienciesPointsForWeaponMaster(newStats.Skills.WeaponMaster, constants)
                                            - WeaponProficienciesPointsForWeaponMaster(stats.Skills.WeaponMaster, constants);

        int WeaponProficiencyCost(int wpf) =>
            (int)MathHelper.ApplyPolynomialFunction(wpf, constants.WeaponProficiencyCostCoefs);

        long weaponProficienciesDelta =
            CheckedDelta(stats.WeaponProficiencies.OneHanded, newStats.WeaponProficiencies.OneHanded, WeaponProficiencyCost)
            + CheckedDelta(stats.WeaponProficiencies.TwoHanded, newStats.WeaponProficiencies.TwoHanded, WeaponProficiencyCost)
            + CheckedDelta(stats.WeaponProficiencies.Polearm, newStats.WeaponProficiencies.Polearm, WeaponProficiencyCost)
            + CheckedDelta(stats.WeaponProficiencies.Bow, newStats.WeaponProficiencies.Bow, WeaponProficiencyCost)
            + CheckedDelta(stats.WeaponProficiencies.Throwing, newStats.WeaponProficiencies.Throwing, WeaponProficiencyCost)
            + CheckedDelta(stats.WeaponProficiencies.Crossbow, newStats.WeaponProficiencies.Crossbow, WeaponProficiencyCost);
        if (weaponProficienciesDelta > stats.WeaponProficiencies.Points)
        {
            return CommonErrors.NotEnoughWeaponProficiencyPoints(weaponProficienciesDelta, stats.WeaponProficiencies.Points);
        }

        if (!CheckSkillsRequirement(newStats))
        {
            return CommonErrors.SkillRequirementNotMet();
        }

        stats.Attributes.Points -= (int)attributesDelta;
        stats.Attributes.Agility = newStats.Attributes.Agility;
        stats.Attributes.Strength = newStats.Attributes.Strength;

        stats.Skills.Points -= (int)skillsDelta;
        stats.Skills.IronFlesh = newStats.Skills.IronFlesh;
        stats.Skills.PowerStrike = newStats.Skills.PowerStrike;
        stats.Skills.PowerDraw = newStats.Skills.PowerDraw;
        stats.Skills.PowerThrow = newStats.Skills.PowerThrow;
        stats.Skills.Athletics = newStats.Skills.Athletics;
        stats.Skills.Riding = newStats.Skills.Riding;
        stats.Skills.WeaponMaster = newStats.Skills.WeaponMaster;
        stats.Skills.MountedArchery = newStats.Skills.MountedArchery;
        stats.Skills.Shield = newStats.Skills.Shield;

        stats.WeaponProficiencies.Points -= (int)weaponProficienciesDelta;
        stats.WeaponProficiencies.OneHanded = newStats.WeaponProficiencies.OneHanded;
        stats.WeaponProficiencies.TwoHanded = newStats.WeaponProficiencies.TwoHanded;
        stats.WeaponProficiencies.Polearm = newStats.WeaponProficiencies.Polearm;
        stats.WeaponProficiencies.Bow = newStats.WeaponProficiencies.Bow;
        stats.WeaponProficiencies.Throwing = newStats.WeaponProficiencies.Throwing;
        stats.WeaponProficiencies.Crossbow = newStats.WeaponProficiencies.Crossbow;

        return null;
    }

    // A long, because the sum of what a crafted request asks for can overflow an int and look like it costs nothing.
    private static long CheckedDelta(int oldStat, int newStat, Func<int, int>? cost = null)
    {
        long delta = cost == null
            ? (long)newStat - oldStat
            : (long)cost(newStat) - cost(oldStat);
        if (delta >= 0)
        {
            return delta;
        }

        throw new CharacteristicDecreasedException();
    }

    private static bool CheckSkillsRequirement(CharacterCharacteristicsViewModel stats)
    {
        return stats.Skills.IronFlesh <= stats.Attributes.Strength / 3
               && stats.Skills.PowerStrike <= stats.Attributes.Strength / 3
               && stats.Skills.PowerDraw <= stats.Attributes.Strength / 3
               && stats.Skills.PowerThrow <= stats.Attributes.Strength / 6
               && stats.Skills.Athletics <= stats.Attributes.Agility / 3
               && stats.Skills.Riding <= stats.Attributes.Agility / 3
               && stats.Skills.WeaponMaster <= stats.Attributes.Agility / 3
               && stats.Skills.MountedArchery <= stats.Attributes.Agility / 6
               && stats.Skills.Shield <= stats.Attributes.Agility / 6;
    }

    private static int WeaponProficienciesPointsForAgility(int agility, Constants constants) => agility * constants.WeaponProficiencyPointsForAgility;

    private static int WeaponProficienciesPointsForWeaponMaster(int weaponMaster, Constants constants) =>
        (int)MathHelper.ApplyPolynomialFunction(weaponMaster, constants.WeaponProficiencyPointsForWeaponMasterCoefs);

    private class CharacteristicDecreasedException : Exception
    {
    }
}
