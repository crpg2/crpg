using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>Finds where formations can go: inside the boundaries of the map, because agents die outside, and out of deep water.</summary>
internal static class CaptainGround
{
    /// <summary>Room for the men around the middle of the formation.</summary>
    private const float Margin = 15f;
    private const float MaxHeightDistance = 60f;
    private const float MinHeight = 2.5f;
    private const int Directions = 12;

    /// <summary>Deeper, men can't fight normally: missiles disappear under water.</summary>
    private const float MaxWaterDepth = 0.7f;

    private static readonly Vec2[] MarginOffsets = { new(0f, 0f), new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f) };

    /// <param name="destination">Where to go.</param>
    /// <param name="near">Any valid position of the map, to start from.</param>
    /// <param name="position">The destination on the ground.</param>
    /// <param name="margin">Room needed around the destination. By default, enough for a formation.</param>
    public static bool TryGetPosition(Vec2 destination, WorldPosition near, out WorldPosition position, float margin = Margin)
    {
        position = near;
        position.SetVec2(destination);
        return MarginOffsets.All(o => IsSafe(destination + o * margin)) && position.GetNavMesh() != UIntPtr.Zero;
    }

    /// <summary>The highest ground around the formation that it can reach before the enemy. Null if the ground is flat.</summary>
    public static WorldPosition? FindHeight(Formation formation, Vec2 enemyPosition)
    {
        WorldPosition start = formation.CachedMedianPosition;
        float highest = start.GetGroundVec3().z + MinHeight;
        WorldPosition? height = null;
        for (float distance = 15f; distance <= MaxHeightDistance; distance += 15f)
        {
            for (int i = 0; i < Directions; i += 1)
            {
                Vec2 destination = formation.CachedAveragePosition + Vec2.FromRotation(i * 2f * (float)Math.PI / Directions) * distance;
                if (destination.Distance(enemyPosition) < distance * 1.5f
                    || !TryGetPosition(destination, start, out WorldPosition position)
                    || position.GetGroundVec3().z <= highest)
                {
                    continue;
                }

                highest = position.GetGroundVec3().z;
                height = position;
            }
        }

        return height;
    }

    private static bool IsSafe(Vec2 position)
    {
        Scene scene = Mission.Current.Scene;
        return Mission.Current.IsPositionInsideBoundaries(position)
               && scene.GetGroundHeightAtPosition(position.ToVec3(1000f)) > scene.GetWaterLevel() - MaxWaterDepth;
    }
}
