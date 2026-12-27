namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Decides how many bots each captain controls. A bot copies its captain's equipment, so its
/// strength depends on that equipment. Bots are shared so that both teams get the same total strength, and so do all captains
/// of a team.
/// </summary>
internal static class CaptainBotAllocator
{
    /// <summary>
    /// Shares bots between teams in proportion to the strength of the opposing team's average bot. Both teams need at least
    /// one strength.
    /// </summary>
    public static (int attackers, int defenders) SplitBetweenTeams(
        int totalBots,
        IReadOnlyCollection<double> attackerStrengths,
        IReadOnlyCollection<double> defenderStrengths)
    {
        double attackerBotStrength = ComputeAverageBotStrength(attackerStrengths);
        double defenderBotStrength = ComputeAverageBotStrength(defenderStrengths);
        int attackers = (int)Math.Round(totalBots * defenderBotStrength / (attackerBotStrength + defenderBotStrength));
        return (attackers, totalBots - attackers);
    }

    /// <summary>Shares the bots of a team in inverse proportion to the strength of the bots of its captains.</summary>
    /// <returns>The number of bots of each captain, in the order of <paramref name="strengths"/>.</returns>
    public static int[] SplitWithinTeam(int teamBots, IReadOnlyCollection<double> strengths)
    {
        double[] weights = strengths.Select(ComputeWeight).ToArray();
        double weightsSum = weights.Sum();
        double[] exactCounts = weights.Select(w => teamBots * w / weightsSum).ToArray();
        int[] counts = exactCounts.Select(c => (int)c).ToArray();

        // Give the bots lost by rounding down to the captains who lost the biggest fraction.
        int remainingBots = teamBots - counts.Sum();
        int[] captainsByLoss = Enumerable.Range(0, counts.Length)
            .OrderByDescending(i => exactCounts[i] - counts[i])
            .Take(remainingBots)
            .ToArray();
        foreach (int i in captainsByLoss)
        {
            counts[i] += 1;
        }

        return counts;
    }

    /// <summary>Average strength of a bot when the team's bots are shared with <see cref="SplitWithinTeam"/>.</summary>
    private static double ComputeAverageBotStrength(IReadOnlyCollection<double> strengths)
    {
        return strengths.Count / strengths.Sum(ComputeWeight);
    }

    private static double ComputeWeight(double strength) => 1.0 / strength;
}
