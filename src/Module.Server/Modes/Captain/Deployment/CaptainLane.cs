using TaleWorlds.Library;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>
/// Places the formations of a captain who hasn't placed them yet. Each captain of a team gets a strip of the zone, so that
/// their formations don't start inside each other.
/// </summary>
internal static class CaptainLane
{
    private const int DefaultRanksCount = 4;
    private const float FormationsGap = 3f;

    /// <summary>
    /// Shares the width of a zone equally between captains. The positions are the ones of
    /// <see cref="CaptainDeploymentZone.ToLocalPosition"/>.
    /// </summary>
    public static (float left, float width) GetLane(float zoneWidth, int captainIndex, int captainsCount)
    {
        float width = zoneWidth / captainsCount;
        return (captainIndex * width - zoneWidth / 2, width);
    }

    /// <summary>
    /// A few ranks, or more if the lane is too narrow for them. Each soldier takes <paramref name="fileWidth"/> in the width of
    /// the formation and <paramref name="rankDepth"/> in its depth.
    /// </summary>
    public static (float width, float depth) GetFormationSize(int unitsCount, float fileWidth, float rankDepth, float laneWidth)
    {
        int maxFilesCount = MathF.Max((int)((laneWidth - FormationsGap) / fileWidth), 1);
        int filesCount = MathF.Min((unitsCount + DefaultRanksCount - 1) / DefaultRanksCount, maxFilesCount);
        filesCount = MathF.Max(filesCount, 1);
        int ranksCount = (unitsCount + filesCount - 1) / filesCount;
        return (filesCount * fileWidth, ranksCount * rankDepth);
    }

    /// <summary>
    /// Places formations side by side, and behind each other when they don't fit in the lane or are of a different line. The
    /// first lines are in front.
    /// </summary>
    /// <returns>
    /// Middle of the first rank of each formation, in the same order: x from the middle of the lane, y from its front.
    /// </returns>
    public static Vec2[] Place(IReadOnlyList<(int line, float width, float depth)> formations, float laneWidth)
    {
        var positions = new Vec2[formations.Count];
        List<int> row = new();
        float rowWidth = 0f;
        float rowFront = 0f;

        void EndRow()
        {
            float left = -rowWidth / 2;
            foreach (int i in row)
            {
                positions[i] = new Vec2(left + formations[i].width / 2, rowFront);
                left += formations[i].width + FormationsGap;
            }

            rowFront -= row.Max(i => formations[i].depth) + FormationsGap;
            row.Clear();
        }

        foreach (int i in Enumerable.Range(0, formations.Count).OrderBy(i => formations[i].line))
        {
            float width = formations[i].width;
            if (row.Count != 0 && (formations[i].line != formations[row[0]].line || rowWidth + FormationsGap + width > laneWidth))
            {
                EndRow();
            }

            rowWidth = row.Count == 0 ? width : rowWidth + FormationsGap + width;
            row.Add(i);
        }

        if (row.Count != 0)
        {
            EndRow();
        }

        return positions;
    }
}
