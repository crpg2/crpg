using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Ai;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainBattlePlanTest
{
    private static readonly CaptainBattlePlanType[] Types = (CaptainBattlePlanType[])Enum.GetValues(typeof(CaptainBattlePlanType));

    [TestCaseSource(nameof(Types))]
    public void ShouldCreateAsManyTroopsAsAsked(object type)
    {
        CaptainBattlePlan plan = CaptainBattlePlan.Get((CaptainBattlePlanType)type);
        foreach (int count in new[] { 0, 1, 7, 100, 401 })
        {
            Assert.That(plan.CreateTroops(count).Count(), Is.EqualTo(count));
        }
    }

    [TestCaseSource(nameof(Types))]
    public void SharesShouldAddUpToOne(object type)
    {
        Assert.That(CaptainBattlePlan.Get((CaptainBattlePlanType)type).Groups.Sum(g => g.Share), Is.EqualTo(1f).Within(0.0001f));
    }

    [Test]
    public void ShouldNotChooseTheSamePlanTwiceInARow()
    {
        foreach (CaptainBattlePlanType previous in Types)
        {
            foreach (CaptainBattlePlan plan in GetCandidates(previous))
            {
                Assert.That(plan.Type, Is.Not.EqualTo(previous));
            }
        }
    }

    [TestCaseSource(nameof(Types))]
    public void ShouldReplaceArchersWhenTheyDoBadlyAgainstTheEnemy(object type)
    {
        CaptainBattlePlan plan = CaptainBattlePlan.Get((CaptainBattlePlanType)type);
        CaptainBattlePlan adapted = plan.Against(CaptainFightingStyle.Shield);
        Assert.That(adapted.Type, Is.EqualTo(plan.Type));
        Assert.That(adapted.Groups.Select(g => g.Role), Does.Not.Contain(CaptainTroopRole.Archers));
        Assert.That(adapted.Groups.Sum(g => g.Share), Is.EqualTo(1f).Within(0.0001f));
        Assert.That(plan.Against(CaptainFightingStyle.TwoHanded), Is.SameAs(plan));
    }

    private static List<CaptainBattlePlan> GetCandidates(CaptainBattlePlanType? previous)
    {
        int candidatesCount = 1;
        List<CaptainBattlePlan> candidates = new();
        for (int i = 0; i < candidatesCount; i += 1)
        {
            int index = i;
            candidates.Add(CaptainBattlePlan.Choose(previous, count =>
            {
                candidatesCount = count;
                return index;
            }));
        }

        return candidates;
    }
}
