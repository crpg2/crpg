using TaleWorlds.Core;

namespace Crpg.Module.Common.BotShooting;

/// <summary>
/// How far weapons can shoot on flat ground. The game has a method for that, but it's empty. The limit of the AI ignores the air
/// friction, so it would throw javelins at targets they can't reach.
/// </summary>
internal static class MissileReach
{
    private const float TimeStep = 0.02f; // The one of the game.
    private const float Gravity = 9.806f;

    /// <summary>In degrees. The air friction makes the best angle lower than 45.</summary>
    private const int MinAngle = 30;
    private const int MaxAngle = 45;

    private static readonly Dictionary<(int speed, float airFriction), float> ReachByMissile = new();

    /// <summary>In meters.</summary>
    public static float Get(WeaponComponentData weapon)
    {
        (int speed, float airFriction) missile = (weapon.MissileSpeed, ItemObject.GetAirFrictionConstant(weapon.WeaponClass, weapon.WeaponFlags));
        if (!ReachByMissile.TryGetValue(missile, out float reach))
        {
            reach = Enumerable.Range(MinAngle, MaxAngle - MinAngle + 1).Max(a => Simulate(missile.speed, missile.airFriction, a));
            ReachByMissile.Add(missile, reach);
        }

        return reach;
    }

    private static float Simulate(float speed, float airFriction, float angle)
    {
        double radians = angle * Math.PI / 180;
        float x = 0f;
        float y = 0f;
        float speedX = speed * (float)Math.Cos(radians);
        float speedY = speed * (float)Math.Sin(radians);
        while (y >= 0f)
        {
            x += speedX * TimeStep;
            y += speedY * TimeStep;
            speedY -= Gravity * TimeStep;
            float drag = 1f - airFriction * TimeStep * (float)Math.Sqrt(speedX * speedX + speedY * speedY);
            speedX *= drag;
            speedY *= drag;
        }

        return x;
    }
}
