namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Decides how many bots each captain controls. Both teams get the same budget, and so do all captains of a team. A bot costs
/// its strength, so the weaker the bots, the more of them.
/// </summary>
internal static class CaptainBotAllocator
{
    /// <summary>Costs are sums of rounded numbers.</summary>
    private const double Tolerance = 1e-6;

    /// <summary>
    /// Budget of each team, so that both of them have about <paramref name="totalBots"/> bots in total. The parameters are the
    /// average cost of the bots of each captain, see <see cref="ComputeAverageCost"/>. Both teams need at least one.
    /// </summary>
    public static double ComputeTeamBudget(int totalBots, IReadOnlyCollection<double> attackerCosts, IReadOnlyCollection<double> defenderCosts)
    {
        // Captains have the same budget, so the more expensive their bots, the less they weigh in the average.
        double attackerBotsPerCost = attackerCosts.Average(c => 1.0 / c);
        double defenderBotsPerCost = defenderCosts.Average(c => 1.0 / c);
        return totalBots / (attackerBotsPerCost + defenderBotsPerCost);
    }

    /// <summary>Average cost of the bots of a captain. The shares are the proportions of their bots in each formation.</summary>
    public static double ComputeAverageCost(IReadOnlyCollection<(double cost, double share)> formations)
    {
        return formations.Sum(f => f.share * f.cost) / formations.Sum(f => f.share);
    }

    /// <summary>
    /// Shares the budget of a team between its captains, then between their formations. What captains can't spend because
    /// none of their bots is cheap enough buys more bots to the captains of the team who have the most left.
    /// </summary>
    /// <returns>The number of bots of each formation of each captain.</returns>
    public static int[][] SpendTeamBudget(double teamBudget, IReadOnlyList<(double cost, double share)[]> captains)
    {
        double captainBudget = teamBudget / captains.Count;
        int[][] counts = captains.Select(formations => SpendCaptainBudget(captainBudget, formations)).ToArray();
        double[] remainingByCaptain = captains.Select((formations, c) => captainBudget - ComputeCost(formations, counts[c])).ToArray();
        double teamRemaining = remainingByCaptain.Sum();
        while (true)
        {
            int captain = Enumerable.Range(0, captains.Count)
                .Where(c => captains[c].Any(f => CanAfford(f, teamRemaining)))
                .OrderByDescending(c => remainingByCaptain[c])
                .FirstOrDefault(-1);
            if (captain == -1)
            {
                return counts;
            }

            int formation = FindFormationToReinforce(captainBudget, captains[captain], counts[captain], teamRemaining);
            double cost = captains[captain][formation].cost;
            counts[captain][formation] += 1;
            remainingByCaptain[captain] -= cost;
            teamRemaining -= cost;
        }
    }

    /// <summary>
    /// The shares are proportions of the bots, not of the budget: with equal shares, formations have as many bots whatever
    /// they cost. What rounding leaves then buys the bots that still fit, starting with the formation that misses the most: an
    /// archer if there isn't enough for one more two-handed swordsman.
    /// </summary>
    /// <returns>The number of bots of each formation.</returns>
    public static int[] SpendCaptainBudget(double budget, (double cost, double share)[] formations)
    {
        if (formations.Sum(f => f.share) == 0)
        {
            return new int[formations.Length];
        }

        int[] counts = ComputeExactCounts(budget, formations).Select(c => (int)(c + Tolerance)).ToArray();
        double remaining = budget - ComputeCost(formations, counts);
        while (true)
        {
            int formation = FindFormationToReinforce(budget, formations, counts, remaining);
            if (formation == -1)
            {
                return counts;
            }

            counts[formation] += 1;
            remaining -= formations[formation].cost;
        }
    }

    private static double[] ComputeExactCounts(double budget, (double cost, double share)[] formations)
    {
        double botsCount = budget / ComputeAverageCost(formations);
        double totalShare = formations.Sum(f => f.share);
        return formations.Select(f => botsCount * f.share / totalShare).ToArray();
    }

    /// <returns>The index of the formation that misses the most bots among those that can have one more, or -1.</returns>
    private static int FindFormationToReinforce(double budget, (double cost, double share)[] formations, int[] counts, double remaining)
    {
        double[] exactCounts = ComputeExactCounts(budget, formations);
        return Enumerable.Range(0, formations.Length)
            .Where(i => CanAfford(formations[i], remaining))
            .OrderByDescending(i => exactCounts[i] - counts[i])
            .FirstOrDefault(-1);
    }

    private static bool CanAfford((double cost, double share) formation, double remaining)
    {
        return formation.share > 0 && formation.cost <= remaining + Tolerance;
    }

    private static double ComputeCost((double cost, double share)[] formations, int[] counts)
    {
        return formations.Select((f, i) => f.cost * counts[i]).Sum();
    }
}
