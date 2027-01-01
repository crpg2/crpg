using Crpg.Module.Modes.Captain.Deployment;
using NUnit.Framework;
using TaleWorlds.Library;

namespace Crpg.Module.UTest.Captain;

public class CaptainDeploymentZoneTest
{
    private static readonly Vec2[] Attackers = { new(0, 0), new(200, 0), new(0, 30), new(200, 30) };
    private static readonly Vec2[] Defenders = { new(0, 230), new(200, 230), new(0, 250), new(200, 250) };

    [TestCase(120, 0, 40)]
    [TestCase(120, 0.5f, 40, Description = "Less than the fixed distance")]
    [TestCase(120, 0.8f, 20, Description = "More than the fixed distance")]
    [TestCase(200, 0, 0)]
    [TestCase(300, 0, 0, Description = "Spawn points already too close")]
    [TestCase(300, 0.8f, 0, Description = "Spawn points already too close")]
    public void ZonesShouldExtendUntilMinDistance(float minDistance, float minDistanceRatio, float expectedExtension)
    {
        var (attackers, defenders, extension) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, minDistance, minDistanceRatio);

        Assert.That(extension, Is.EqualTo(expectedExtension).Within(0.01));
        Assert.That(attackers.Corners.Max(c => c.y), Is.EqualTo(30 + expectedExtension).Within(0.01));
        Assert.That(defenders.Corners.Min(c => c.y), Is.EqualTo(230 - expectedExtension).Within(0.01));
        Assert.That(Attackers.All(attackers.Contains));
        Assert.That(Defenders.All(defenders.Contains));
    }

    [Test]
    public void PositionsOutsideShouldBeMovedToTheEdge()
    {
        var (_, defenders, _) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, 120, 0);

        Vec2 clamped = defenders.Clamp(new Vec2(50, 0));
        Assert.That(clamped.x, Is.EqualTo(50).Within(0.01));
        Assert.That(clamped.y, Is.EqualTo(190).Within(0.01));
        Assert.That(defenders.Contains(clamped));
        Assert.That(defenders.Clamp(new Vec2(50, 240)).Distance(new Vec2(50, 240)), Is.LessThan(0.01));
    }

    // The zone of the attackers goes from (0, -15) to (200, 70), and the enemy is upwards.
    [TestCase(50, 20, 10, 10, 0, 0, Description = "Inside")]
    [TestCase(50, 65, 10, 20, 0, -15, Description = "Too close to the enemy")]
    [TestCase(50, -20, 10, 20, 0, 5, Description = "Too far behind")]
    [TestCase(-5, 20, 10, 10, 5, 0)]
    [TestCase(195, 65, 10, 10, -5, -5, Description = "In a corner")]
    [TestCase(-20, 20, 260, 10, -10, 0, Description = "Too wide: as much on each side")]
    [TestCase(50, 0, 10, 100, 0, -30, Description = "Too deep: only on the side away from the enemy")]
    [TestCase(50, -40, 10, 100, 0, 10, Description = "Too deep, already behind")]
    public void GroupsShouldBeMovedInside(float x, float y, float width, float depth, float expectedX, float expectedY)
    {
        var (attackers, _, _) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, 120, 0);

        Vec2 move = attackers.GetMoveInside(new Vec2[] { new(x, y), new(x + width, y + depth), new(x + width / 2, y) });
        Assert.That(move.x, Is.EqualTo(expectedX).Within(0.01));
        Assert.That(move.y, Is.EqualTo(expectedY).Within(0.01));
    }

    [Test]
    public void LocalPositionsShouldFaceTheEnemy()
    {
        var (attackers, defenders, _) = CaptainDeploymentZone.CreateZones(Attackers, Defenders, 120, 0);

        // The right of the attackers is the left of the defenders.
        Assert.That(attackers.ToLocalPosition(new Vec2(200, 70)).x, Is.EqualTo(100).Within(0.01));
        Assert.That(defenders.ToLocalPosition(new Vec2(200, 190)).x, Is.EqualTo(-100).Within(0.01));
        Assert.That(defenders.ToMapPosition(defenders.ToLocalPosition(new Vec2(20, 200))).Distance(new Vec2(20, 200)), Is.LessThan(0.01));
    }
}
