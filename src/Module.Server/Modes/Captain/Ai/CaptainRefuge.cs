using TaleWorlds.Library;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>Finds the places where a captain who avoids fights is the safest.</summary>
internal static class CaptainRefuge
{
    private const int Directions = 16;
    private const float MinSlope = 0.001f;

    /// <summary>How much safer another place has to be to change of destination, or captains would hesitate instead of running.</summary>
    private const float ChangeThreshold = 1.5f;

    /// <summary>Places all around a rectangle, starting behind it.</summary>
    /// <param name="center">Center of the rectangle.</param>
    /// <param name="direction">Where its front is.</param>
    /// <param name="width">Size of its front.</param>
    /// <param name="depth">Size of its sides.</param>
    /// <param name="distance">Distance between the rectangle and the places.</param>
    public static IEnumerable<Vec2> GetPlacesAround(Vec2 center, Vec2 direction, float width, float depth, float distance)
    {
        float rear = direction.RotationInRadians + (float)Math.PI;
        for (int i = 0; i < Directions; i += 1)
        {
            Vec2 side = Vec2.FromRotation(rear + i * 2f * (float)Math.PI / Directions);
            float edge = Math.Min(
                depth / 2f / Math.Max(Math.Abs(side.DotProduct(direction)), MinSlope),
                width / 2f / Math.Max(Math.Abs(side.DotProduct(direction.RightVec())), MinSlope));
            yield return center + side * (edge + distance);
        }
    }

    /// <summary>The safest places first. The first of the given ones wins ties.</summary>
    /// <param name="position">Where the captain is: enemies on the way to a place count as much as the ones around it.</param>
    /// <param name="places">Places to compare.</param>
    /// <param name="enemies">Positions of the enemies.</param>
    /// <param name="destination">The place where the captain already goes, if it's one of them.</param>
    public static IEnumerable<Vec2> OrderBySafety(Vec2 position, IEnumerable<Vec2> places, IReadOnlyCollection<Vec2> enemies, Vec2? destination = null)
    {
        return places.OrderBy(p => (p == destination ? 1f : ChangeThreshold) * enemies.Sum(e =>
            GetDanger(p.DistanceSquared(e)) + GetDanger(e.DistanceSquaredToLineSegment(position, p, out _))));
    }

    /// <summary>Mostly comes from the closest enemies, but all of them count, to stay away from the biggest group.</summary>
    private static float GetDanger(float squaredDistance) => 1f / (1f + squaredDistance);
}
