namespace Crpg.Module.Common.BotShooting;

/// <summary>
/// The native code only lets the AI shoot targets closer than 2 * 5 * 0.37 / (WeaponInaccuracy + AiShooterError), where 5 is
/// ranged_target_radius_multiplier and 0.37 the radius of a human. That's multiplied by 1.5 if the target stands in a group, and
/// by 1.2 if it's mounted. Both properties are also added to the error of each shot.
/// </summary>
internal static class AiShootingDistance
{
    public const float DefaultShooterError = 0.008f;

    private const float DistanceTimesError = 2f * 5f * 0.37f;
    private const float GroupMultiplier = 1.5f;
    private const float MountMultiplier = 1.2f;

    /// <summary>With <see cref="TaleWorlds.MountAndBlade.Agent.AISpecialCombatModeFlags.IgnoreAmmoLimitForRangeCalculation"/>.</summary>
    private const float IgnoredAmmoMultiplier = 1.5f;

    /// <summary>Because targets that are higher than the bot count as farther.</summary>
    private const float SlopeMargin = 1.2f;

    /// <summary>From how far a bot shoots a lone target by default, in meters.</summary>
    public static float GetDefault(float weaponInaccuracy, int missileSpeed)
    {
        return DistanceTimesError / Math.Max(weaponInaccuracy + DefaultShooterError, 1f / missileSpeed);
    }

    /// <summary>AiShooterError for a bot that ignores its ammo to shoot any target closer than a distance.</summary>
    public static float GetErrorToShootFrom(float distance, float weaponInaccuracy)
    {
        return DistanceTimesError * IgnoredAmmoMultiplier / SlopeMargin / distance - weaponInaccuracy;
    }

    /// <summary>AiShooterError for a bot to come closer than a distance, whatever its target is.</summary>
    public static float GetErrorToComeCloser(float distance, float weaponInaccuracy)
    {
        return DistanceTimesError * GroupMultiplier * MountMultiplier / distance - weaponInaccuracy;
    }
}
