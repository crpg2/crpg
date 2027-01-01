using Crpg.Application.Clans.Queries;
using Crpg.Application.Common.Services;
using Crpg.Domain.Entities.Themes;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Crpg.Application.UTest.Clans.Armory;

public class GetClanArmoryQueryTest : TestBase
{
    private static readonly Mock<IActivityLogService> ActivityLogService = new() { DefaultValue = DefaultValue.Mock };
    private static readonly Mock<IUserNotificationService> UserNotificationsService = new() { DefaultValue = DefaultValue.Mock };
    private IClanService ClanService { get; } = new ClanService(ActivityLogService.Object, UserNotificationsService.Object);

    [Test]
    public async Task ShouldGetClanArmoryItems()
    {
        await ClanArmoryTestHelper.CommonSetUp(ArrangeDb);
        int count = 2;
        await ClanArmoryTestHelper.AddItems(ArrangeDb, "user0", count);
        await ClanArmoryTestHelper.BorrowItems(ArrangeDb, "user1", count);
        await ArrangeDb.SaveChangesAsync();

        var user = await ActDb.Users
            .Include(u => u.ClanMembership)
            .FirstAsync(u => u.Name == "user1");

        var handler = new GetClanArmoryQuery.Handler(ActDb, Mapper, ClanService);
        var result = await handler.Handle(new GetClanArmoryQuery
        {
            UserId = user.Id,
            ClanId = user.ClanMembership!.ClanId,
        }, CancellationToken.None);

        var items = result.Data!;
        var item = items.First();

        Assert.That(result.Errors, Is.Null);
        Assert.That(items.Count, Is.EqualTo(count));
        Assert.That(item.UserItemId, Is.Not.EqualTo(0));
        Assert.That(item.Lender, Is.Not.Null);
        Assert.That(item.Item, Is.Not.Null);
        Assert.That(item.Borrower, Is.Not.Null);
    }

    [Test]
    public async Task Should_show_the_themes_of_each_armory_item()
    {
        // Arrange
        await ClanArmoryTestHelper.CommonSetUp(ArrangeDb);
        await ClanArmoryTestHelper.AddItems(ArrangeDb, "user0", count: 1);
        var armoryItem = await ArrangeDb.ClanArmoryItems.Include(ci => ci.UserItem!.Item).SingleAsync();
        armoryItem.UserItem!.Item!.Themes.Add(new Theme("roman"));
        await ArrangeDb.SaveChangesAsync();
        var user = await ArrangeDb.Users.Include(u => u.ClanMembership).FirstAsync(u => u.Name == "user0");
        var handler = new GetClanArmoryQuery.Handler(ActDb, Mapper, ClanService);

        // Act
        var result = await handler.Handle(new GetClanArmoryQuery
        {
            UserId = user.Id,
            ClanId = user.ClanMembership!.ClanId,
        }, CancellationToken.None);

        // Assert
        Assert.That(result.Data!.Single().Item.Themes.Select(t => t.Name), Is.EqualTo(new[] { "roman" }));
    }
}
