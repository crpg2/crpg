using Crpg.Module.Modes.Captain.Ai;
using NUnit.Framework;
using TaleWorlds.Library;

namespace Crpg.Module.UTest.Captain;

public class CaptainRefugeTest
{
    private static readonly Vec2 North = new(0f, 1f);

    [Test]
    public void PlacesShouldStartBehind()
    {
        Vec2 place = CaptainRefuge.GetPlacesAround(new Vec2(100f, 50f), North, width: 20f, depth: 4f, distance: 6f).First();

        Assert.That(place.Distance(new Vec2(100f, 42f)), Is.LessThan(0.01f));
    }

    [Test]
    public void PlacesShouldAllBeOutsideOfTheFormation()
    {
        Vec2[] places = CaptainRefuge.GetPlacesAround(Vec2.Zero, North, width: 20f, depth: 4f, distance: 6f).ToArray();

        Assert.That(places, Has.All.Matches<Vec2>(p => Math.Abs(p.x) > 10f || Math.Abs(p.y) > 2f));
    }

    [TestCase(0f, 100f, 0f, -8f, Description = "Enemies in front")]
    [TestCase(0f, -100f, 0f, 8f, Description = "Enemies behind")]
    [TestCase(100f, 0f, -16f, 0f, Description = "Enemies on the right")]
    public void SafestPlaceShouldBeOnTheOtherSideOfTheFormation(float enemyX, float enemyY, float expectedX, float expectedY)
    {
        Vec2[] enemies = { new(enemyX, enemyY) };
        var places = CaptainRefuge.GetPlacesAround(Vec2.Zero, North, width: 20f, depth: 4f, distance: 6f);

        Vec2 safest = CaptainRefuge.OrderBySafety(Vec2.Zero, places, enemies).First();

        Assert.That(safest.Distance(new Vec2(expectedX, expectedY)), Is.LessThan(0.01f));
    }

    [Test]
    public void SafestPlaceShouldBeBehindWithoutEnemies()
    {
        var places = CaptainRefuge.GetPlacesAround(Vec2.Zero, North, width: 20f, depth: 4f, distance: 6f);

        Vec2 safest = CaptainRefuge.OrderBySafety(Vec2.Zero, places, Array.Empty<Vec2>()).First();

        Assert.That(safest.Distance(new Vec2(0f, -8f)), Is.LessThan(0.01f));
    }

    [Test]
    public void ShouldNotRunThroughAnEnemyToGetFurther()
    {
        Vec2[] enemies = { new(0f, 10f) };
        Vec2[] places = { new(0f, 60f), new(0f, -20f) };

        Vec2 safest = CaptainRefuge.OrderBySafety(Vec2.Zero, places, enemies).First();

        Assert.That(safest, Is.EqualTo(new Vec2(0f, -20f)));
    }

    [TestCase(-19f, -19f, Description = "The other place is hardly safer")]
    [TestCase(5f, -20f, Description = "The enemy is on the way")]
    public void ShouldOnlyChangeOfDestinationForAMuchSaferPlace(float destinationY, float expectedY)
    {
        Vec2 destination = new(0f, destinationY);
        Vec2[] places = { new(0f, -20f), destination };
        Vec2[] enemies = { new(0f, 3f) };

        Vec2 safest = CaptainRefuge.OrderBySafety(new Vec2(0f, -5f), places, enemies, destination).First();

        Assert.That(safest, Is.EqualTo(new Vec2(0f, expectedY)));
    }

    [Test]
    public void ShouldStayWhenEveryOtherPlaceIsCloserToTheEnemy()
    {
        Vec2 position = Vec2.Zero;
        Vec2[] enemies = { new(0f, 20f) };
        Vec2[] places = { new(0f, 15f), new(5f, 15f), position };

        Vec2 safest = CaptainRefuge.OrderBySafety(position, places, enemies).First();

        Assert.That(safest, Is.EqualTo(position));
    }
}
