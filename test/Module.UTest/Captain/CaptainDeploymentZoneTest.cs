using Crpg.Module.Modes.Captain.Deployment;
using NUnit.Framework;
using TaleWorlds.Library;

namespace Crpg.Module.UTest.Captain;

public class CaptainDeploymentZoneTest
{
    private static readonly Vec2[] Attackers = { new(0, 0), new(200, 0), new(0, 30), new(200, 30) };
    private static readonly Vec2[] Defenders = { new(0, 230), new(200, 230), new(0, 250), new(200, 250) };

    [TestCase(120, 40)]
    [TestCase(200, 0)]
    [TestCase(300, 0, Description = "Spawn points already too close")]
    public void ZonesShouldExtendUntilMinDistance(float minDistance, float expectedExtension)
    {
        var (attackers, defenders, extension) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, minDistance);

        Assert.That(extension, Is.EqualTo(expectedExtension).Within(0.01));
        Assert.That(attackers.Corners.Max(c => c.y), Is.EqualTo(30 + expectedExtension).Within(0.01));
        Assert.That(defenders.Corners.Min(c => c.y), Is.EqualTo(230 - expectedExtension).Within(0.01));
        Assert.That(Attackers.All(attackers.Contains));
        Assert.That(Defenders.All(defenders.Contains));
    }

    [Test]
    public void PositionsOutsideShouldBeMovedToTheEdge()
    {
        var (_, defenders, _) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, 120);

        Vec2 clamped = defenders.Clamp(new Vec2(50, 0));
        Assert.That(clamped.x, Is.EqualTo(50).Within(0.01));
        Assert.That(clamped.y, Is.EqualTo(190).Within(0.01));
        Assert.That(defenders.Contains(clamped));
        Assert.That(defenders.Clamp(new Vec2(50, 240)).Distance(new Vec2(50, 240)), Is.LessThan(0.01));
    }

    [Test]
    public void LocalPositionsShouldFaceTheEnemy()
    {
        var (attackers, defenders, _) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, 120);

        // The right of the attackers is the left of the defenders.
        Assert.That(attackers.ToLocalPosition(new Vec2(200, 70)).x, Is.EqualTo(100).Within(0.01));
        Assert.That(defenders.ToLocalPosition(new Vec2(200, 190)).x, Is.EqualTo(-100).Within(0.01));
        Assert.That(defenders.ToMapPosition(defenders.ToLocalPosition(new Vec2(20, 200))).Distance(new Vec2(20, 200)), Is.LessThan(0.01));
    }
}
