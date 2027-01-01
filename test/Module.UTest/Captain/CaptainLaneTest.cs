using Crpg.Module.Modes.Captain.Deployment;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainLaneTest
{
    [Test]
    public void LanesShouldShareTheZone()
    {
        Assert.That(CaptainLane.GetLane(300, 0, 3), Is.EqualTo((-150f, 100f)));
        Assert.That(CaptainLane.GetLane(300, 2, 3), Is.EqualTo((50f, 100f)));
    }

    [TestCase(40, 100, 10, 8, Description = "4 ranks")]
    [TestCase(40, 8, 5, 16, Description = "More ranks in a narrow lane")]
    [TestCase(1, 100, 1, 2)]
    [TestCase(5, 1, 1, 10, Description = "Never less than a file")]
    public void FormationSizeShouldFitInTheLane(int unitsCount, float laneWidth, float expectedWidth, float expectedDepth)
    {
        Assert.That(CaptainLane.GetFormationSize(unitsCount, 1, 2, laneWidth), Is.EqualTo((expectedWidth, expectedDepth)));
    }

    [Test]
    public void FormationsShouldNotOverlap()
    {
        // Two lines of soldiers that don't fit side by side with the third one, and archers.
        var positions = CaptainLane.Place(new[] { (1, 10f, 8f), (0, 20f, 8f), (0, 20f, 6f), (0, 20f, 8f) }, 50);

        Assert.That(positions[1].x, Is.EqualTo(-11.5f));
        Assert.That(positions[2].x, Is.EqualTo(11.5f));
        Assert.That(positions.Select(p => p.y), Is.EqualTo(new[] { -22f, 0f, 0f, -11f }));
        Assert.That(positions[0].x, Is.EqualTo(0));
    }
}
