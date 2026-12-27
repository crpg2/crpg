using Crpg.Module.Modes.Captain;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainBotAllocatorTest
{
    [TestCase(new double[] { 60_000 }, new double[] { 20_000 }, 200, 600)]
    [TestCase(new double[] { 40_000 }, new double[] { 40_000, 40_000, 40_000, 40_000, 40_000 }, 400, 400)]
    [TestCase(new double[] { 60_000, 15_000, 15_000 }, new double[] { 20_000, 20_000, 20_000 }, 400, 400)]
    public void SplitBetweenTeams(double[] attackerStrengths, double[] defenderStrengths, int expectedAttackers, int expectedDefenders)
    {
        var (attackers, defenders) = CaptainBotAllocator.SplitBetweenTeams(800, attackerStrengths, defenderStrengths);
        Assert.That(attackers, Is.EqualTo(expectedAttackers));
        Assert.That(defenders, Is.EqualTo(expectedDefenders));
    }

    [Test]
    public void SplitWithinTeamShouldGiveTheSameBotStrengthToEachCaptain()
    {
        int[] bots = CaptainBotAllocator.SplitWithinTeam(450, new double[] { 60_000, 15_000, 15_000 });
        Assert.That(bots, Is.EqualTo(new[] { 50, 200, 200 }));
    }

    [Test]
    public void SplitWithinTeamShouldNotLoseBotsWhenRounding()
    {
        int[] bots = CaptainBotAllocator.SplitWithinTeam(100, new double[] { 10_000, 10_000, 10_000 });
        Assert.That(bots, Is.EqualTo(new[] { 34, 33, 33 }));
    }

    [Test]
    public void TeamsShouldGetTheSameBotStrength()
    {
        double[] attackerStrengths = { 80_000, 40_000, 20_000, 20_000, 10_000 };
        double[] defenderStrengths = { 30_000, 55_000 };
        var (attackers, defenders) = CaptainBotAllocator.SplitBetweenTeams(800, attackerStrengths, defenderStrengths);

        double attackersStrength = CaptainBotAllocator.SplitWithinTeam(attackers, attackerStrengths).Zip(attackerStrengths, (b, s) => b * s).Sum();
        double defendersStrength = CaptainBotAllocator.SplitWithinTeam(defenders, defenderStrengths).Zip(defenderStrengths, (b, s) => b * s).Sum();
        Assert.That(attackersStrength, Is.EqualTo(defendersStrength).Within(1).Percent);
    }
}
