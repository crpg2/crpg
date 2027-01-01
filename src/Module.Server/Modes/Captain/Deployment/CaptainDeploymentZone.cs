using TaleWorlds.Library;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>Rectangle where a team can place its formations before the round, with a side facing the enemy.</summary>
internal class CaptainDeploymentZone
{
    /// <summary>For maps where the players of a team spawn close together, so that all their formations fit.</summary>
    private const float MinWidth = 100f;

    /// <summary>Room behind the spawn points for the last ranks.</summary>
    private const float RearMargin = 15f;

    /// <summary>Soldiers on the edge are inside.</summary>
    private const float Tolerance = 0.5f;

    public CaptainDeploymentZone(Vec2 center, Vec2 direction, float width, float depth)
    {
        Center = center;
        Direction = direction;
        Width = width;
        Depth = depth;
    }

    public Vec2 Center { get; }

    /// <summary>Towards the enemy.</summary>
    public Vec2 Direction { get; }
    public float Width { get; }
    public float Depth { get; }

    /// <summary>In order around the zone.</summary>
    public Vec2[] Corners => new[]
    {
        ToMapPosition(new Vec2(-Width / 2, -Depth / 2)),
        ToMapPosition(new Vec2(-Width / 2, Depth / 2)),
        ToMapPosition(new Vec2(Width / 2, Depth / 2)),
        ToMapPosition(new Vec2(Width / 2, -Depth / 2)),
    };

    /// <summary>
    /// Creates a zone around the spawn points of each team. Both extend towards the enemy as much as they can while leaving
    /// <paramref name="minTeamsDistance"/> between them, or <paramref name="minTeamsDistanceRatio"/> of the distance between the
    /// spawn points if that's more. When the spawn points are closer than that, they don't extend at all.
    /// </summary>
    /// <returns>The zones, and how far they extend in front of the spawn points.</returns>
    public static (CaptainDeploymentZone attackers, CaptainDeploymentZone defenders, float extension) CreateZones(
        IReadOnlyCollection<Vec2> attackerSpawnPoints,
        IReadOnlyCollection<Vec2> defenderSpawnPoints,
        float minTeamsDistance,
        float minTeamsDistanceRatio)
    {
        // Both zones are aligned on the same direction, so the distance between them is the same everywhere.
        Vec2 direction = (GetAverage(defenderSpawnPoints) - GetAverage(attackerSpawnPoints)).Normalized();
        float distance = defenderSpawnPoints.Min(p => p.DotProduct(direction)) - attackerSpawnPoints.Max(p => p.DotProduct(direction));
        float extension = MathF.Max((distance - MathF.Max(minTeamsDistance, distance * minTeamsDistanceRatio)) / 2, 0f);
        return (Create(attackerSpawnPoints, direction, extension), Create(defenderSpawnPoints, -direction, extension), extension);
    }

    public bool Contains(Vec2 position)
    {
        Vec2 local = ToLocalPosition(position);
        return MathF.Abs(local.x) <= Width / 2 + Tolerance && MathF.Abs(local.y) <= Depth / 2 + Tolerance;
    }

    /// <summary>The closest position inside the zone.</summary>
    public Vec2 Clamp(Vec2 position)
    {
        Vec2 local = ToLocalPosition(position);
        return ToMapPosition(new Vec2(
            MBMath.ClampFloat(local.x, -Width / 2, Width / 2),
            MBMath.ClampFloat(local.y, -Depth / 2, Depth / 2)));
    }

    /// <summary>
    /// How to move a group of positions, without changing their arrangement, so that they are all inside the zone. If they don't
    /// fit, they are never outside on the side of the enemy.
    /// </summary>
    public Vec2 GetMoveInside(IReadOnlyCollection<Vec2> positions)
    {
        if (positions.Count == 0)
        {
            return Vec2.Zero;
        }

        Vec2[] locals = positions.Select(ToLocalPosition).ToArray();
        float left = locals.Min(p => p.x) + Width / 2;
        float right = Width / 2 - locals.Max(p => p.x);
        float rear = locals.Min(p => p.y) + Depth / 2;
        float front = Depth / 2 - locals.Max(p => p.y);

        // These are the distances to the edges, negative outside.
        float x = left + right < 0f ? (right - left) / 2 : MathF.Min(right, 0f) - MathF.Min(left, 0f);
        float y = front < 0f ? front : MathF.Min(MathF.Max(-rear, 0f), front);
        return Direction.TransformToParentUnitF(new Vec2(x, y));
    }

    /// <summary>Position from the center of the zone: x to the right when facing the enemy, y towards the enemy.</summary>
    public Vec2 ToLocalPosition(Vec2 position) => Direction.TransformToLocalUnitF(position - Center);

    public Vec2 ToMapPosition(Vec2 localPosition) => Center + Direction.TransformToParentUnitF(localPosition);

    private static CaptainDeploymentZone Create(IReadOnlyCollection<Vec2> spawnPoints, Vec2 direction, float extension)
    {
        Vec2[] points = spawnPoints.Select(direction.TransformToLocalUnitF).ToArray();
        float rear = points.Min(p => p.y) - RearMargin;
        float front = points.Max(p => p.y) + extension;
        float left = points.Min(p => p.x);
        float right = points.Max(p => p.x);
        return new CaptainDeploymentZone(
            direction.TransformToParentUnitF(new Vec2((left + right) / 2, (rear + front) / 2)),
            direction,
            MathF.Max(right - left, MinWidth),
            front - rear);
    }

    private static Vec2 GetAverage(IReadOnlyCollection<Vec2> points) => new(points.Average(p => p.x), points.Average(p => p.y));
}
