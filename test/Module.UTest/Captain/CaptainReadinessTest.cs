using Crpg.Module.Modes.Captain.Deployment;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainReadinessTest
{
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 4, Description = "Exactly 80%")]
    [TestCase(6, 5)]
    [TestCase(10, 8, Description = "Exactly 80%")]
    [TestCase(24, 20)]
    public void RequiredCountShouldBeRoundedUp(int captainsCount, int expected)
    {
        Assert.That(CaptainReadiness.GetRequiredCount(captainsCount, 80), Is.EqualTo(expected));
    }
}
