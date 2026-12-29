using Crpg.Module.Modes.Captain;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainBotAllocatorTest
{
    [TestCase(new double[] { 3 }, new double[] { 1 }, 200, 600)]
    [TestCase(new double[] { 2 }, new double[] { 2, 2, 2, 2, 2 }, 400, 400)]
    [TestCase(new double[] { 6, 1.5, 1.5 }, new double[] { 2, 2, 2 }, 400, 400)]
    public void TeamBudgetShouldBuyAllTheBots(double[] attackerCosts, double[] defenderCosts, int expectedAttackers, int expectedDefenders)
    {
        // There can be one more bot, when what isn't enough for an expensive one buys several cheap ones.
        double budget = CaptainBotAllocator.ComputeTeamBudget(800, attackerCosts, defenderCosts);
        Assert.That(SpendTeamBudget(budget, attackerCosts).Sum(), Is.EqualTo(expectedAttackers).Within(1));
        Assert.That(SpendTeamBudget(budget, defenderCosts).Sum(), Is.EqualTo(expectedDefenders).Within(1));
    }

    [Test]
    public void CaptainsShouldGetTheSameBudget()
    {
        Assert.That(SpendTeamBudget(900, 6, 1.5, 1.5), Is.EqualTo(new[] { 50, 200, 200 }));
    }

    [Test]
    public void CaptainsShouldShareWhatTheyCannotSpend()
    {
        // 33.3 each: 1.3 of the budget of each captain is not enough for one more bot, but 4 are enough for two.
        Assert.That(SpendTeamBudget(100, 2, 2, 2), Is.EqualTo(new[] { 17, 17, 16 }));
    }

    [Test]
    public void AverageCostShouldDependOnShares()
    {
        Assert.That(CaptainBotAllocator.ComputeAverageCost(new[] { (2.0, 100.0) }), Is.EqualTo(2));

        // A quarter of the bots cost 2 and the others cost 1.
        Assert.That(CaptainBotAllocator.ComputeAverageCost(new[] { (2.0, 25.0), (1.0, 75.0) }), Is.EqualTo(1.25));
    }

    [TestCase(1200, new double[] { 150, 90 }, new double[] { 50, 50 }, new[] { 5, 5 }, Description = "As many bots with the same share, whatever they cost")]
    [TestCase(850, new double[] { 100, 50 }, new double[] { 70, 30 }, new[] { 7, 3 })]
    [TestCase(1060, new double[] { 150, 90 }, new double[] { 50, 50 }, new[] { 4, 5 }, Description = "No two-hander fits anymore but an archer does")]
    [TestCase(1000, new double[] { 100, 100 }, new double[] { 57, 43 }, new[] { 6, 4 })]
    [TestCase(1000, new double[] { 100, 100 }, new double[] { 30, 30 }, new[] { 5, 5 })]
    [TestCase(1000, new double[] { 100, 10 }, new double[] { 100, 0 }, new[] { 10, 0 })]
    [TestCase(50, new double[] { 100 }, new double[] { 100 }, new[] { 0 })]
    [TestCase(0.3, new[] { 0.1 }, new double[] { 100 }, new[] { 3 })]
    [TestCase(1000, new double[0], new double[0], new int[0])]
    public void SpendCaptainBudget(double budget, double[] costs, double[] shares, int[] expectedCounts)
    {
        Assert.That(CaptainBotAllocator.SpendCaptainBudget(budget, costs.Zip(shares).ToArray()), Is.EqualTo(expectedCounts));
    }

    [Test]
    public void ShouldNeverLeaveEnoughForOneMoreBot()
    {
        (double cost, double share)[] formations = { (1.37, 40), (0.91, 35), (0.64, 25) };
        for (double budget = 0; budget < 50; budget += 0.37)
        {
            double spent = CaptainBotAllocator.SpendCaptainBudget(budget, formations).Zip(formations, (count, f) => count * f.cost).Sum();
            Assert.That(budget - spent, Is.InRange(-1e-6, 0.64));
        }
    }

    [Test]
    public void TeamsShouldSpendTheSameWithDifferentFormations()
    {
        (double cost, double share)[][] attackers =
        {
            new[] { (1.8, 50.0), (0.7, 30.0), (1.1, 20.0) },
            new[] { (2.4, 100.0) },
            Enumerable.Range(0, 8).Select(i => (1 + 0.1 * i, 12.5)).ToArray(),
        };
        (double cost, double share)[][] defenders = { new[] { (0.9, 60.0), (2.1, 40.0) } };
        double budget = CaptainBotAllocator.ComputeTeamBudget(
            800,
            attackers.Select(CaptainBotAllocator.ComputeAverageCost).ToArray(),
            defenders.Select(CaptainBotAllocator.ComputeAverageCost).ToArray());

        int[][] attackerBots = CaptainBotAllocator.SpendTeamBudget(budget, attackers);
        int[][] defenderBots = CaptainBotAllocator.SpendTeamBudget(budget, defenders);

        Assert.That(attackerBots.Concat(defenderBots).Sum(c => c.Sum()), Is.EqualTo(800).Within(5));
        Assert.That(ComputeSpent(attackerBots, attackers), Is.InRange(budget - 0.7, budget));
        Assert.That(ComputeSpent(defenderBots, defenders), Is.InRange(budget - 0.9, budget));
    }

    private static int[] SpendTeamBudget(double budget, params double[] costs)
    {
        return CaptainBotAllocator.SpendTeamBudget(budget, costs.Select(c => new[] { (c, 100.0) }).ToArray()).Select(c => c[0]).ToArray();
    }

    private static double ComputeSpent(int[][] bots, (double cost, double share)[][] captains)
    {
        return bots.Zip(captains, (counts, formations) => counts.Zip(formations, (count, f) => count * f.cost).Sum()).Sum();
    }
}
