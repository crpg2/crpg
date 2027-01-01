using Crpg.Application.Common;
using Crpg.Application.Common.Files;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Services;
using Crpg.Application.Items.Models;
using Crpg.Application.Marketplace.Services;
using Crpg.Application.Settlements.Models;
using Crpg.Application.System.Commands;
using Crpg.Domain.Entities;
using Crpg.Domain.Entities.Characters;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Quests;
using Crpg.Domain.Entities.Settlements;
using Crpg.Domain.Entities.Themes;
using Crpg.Domain.Entities.Users;
using Crpg.Sdk.Abstractions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NetTopologySuite.Geometries;
using NUnit.Framework;

namespace Crpg.Application.UTest.System;

public class SeedDataCommandTest : TestBase
{
    private static readonly Region[] Regions = [.. Enum.GetValues<Region>().Cast<Region>()];
    private static readonly IExperienceTable ExperienceTable = Mock.Of<IExperienceTable>();
    private static readonly IActivityLogService ActivityLogService = Mock.Of<IActivityLogService>();
    private static readonly IUserNotificationService UserNotificationsService = Mock.Of<IUserNotificationService>();
    private static readonly ICharacterService CharacterService = Mock.Of<ICharacterService>();
    private static readonly IItemService ItemService = Mock.Of<IItemService>();
    private static readonly IMarketplaceService MarketplaceService = Mock.Of<IMarketplaceService>();
    private static readonly ICampaignMap CampaignMap = Mock.Of<ICampaignMap>();

    [Test]
    public async Task ShouldInsertItemsFromItemSource()
    {
        Mock<IItemsSource> itemsSource = new();
        itemsSource.Setup(s => s.LoadItems())
            .ReturnsAsync(
            [
                new ItemCreation { Id = "a", Type = ItemType.HeadArmor, Armor = new ItemArmorComponentViewModel() },
                new ItemCreation { Id = "b", Type = ItemType.HeadArmor, Armor = new ItemArmorComponentViewModel() },
            ]);

        SeedDataCommand.Handler seedDataCommandHandler = CreateSeedDataCommandHandler(itemsSource: itemsSource.Object);
        await seedDataCommandHandler.Handle(new SeedDataCommand(), CancellationToken.None);

        var items = await AssertDb.Items.ToArrayAsync();
        Assert.That(items.Length, Is.EqualTo(2));
        Assert.That(items, Has.All.Matches<Item>(i => i.Enabled));
    }

    [Test]
    public async Task ShouldModifyItem()
    {
        Item item = new()
        {
            Id = "a",
            Type = ItemType.HeadArmor,
            Armor = new ItemArmorComponent
            {
                HeadArmor = 10,
            },
            Enabled = false,
        };
        ArrangeDb.Items.Add(item);
        await ArrangeDb.SaveChangesAsync();

        Mock<IItemsSource> itemsSource = new();
        itemsSource.Setup(s => s.LoadItems())
            .ReturnsAsync(
            [
                new ItemCreation { Id = "a", Type = ItemType.HeadArmor, Armor = new ItemArmorComponentViewModel { HeadArmor = 9 } },
            ]);

        SeedDataCommand.Handler seedDataCommandHandler = CreateSeedDataCommandHandler(itemsSource: itemsSource.Object);
        await seedDataCommandHandler.Handle(new SeedDataCommand(), CancellationToken.None);

        var items = await AssertDb.Items.ToArrayAsync();
        Assert.That(items.Length, Is.EqualTo(1));
        Assert.That(items[0].Armor!.HeadArmor, Is.EqualTo(9));
        Assert.That(items[0].Enabled, Is.False, "Items seeds shouldn't enable disabled item");
    }

    [Test]
    public async Task DeletedItemInSourceShouldBeDeletedInDatabaseAndUserReimbursed()
    {
        Mock<IItemsSource> itemsSource = new();
        itemsSource.SetupSequence(s => s.LoadItems())
            .ReturnsAsync(
            [
                new ItemCreation { Id = "a", Type = ItemType.HeadArmor, Price = 20, Armor = new ItemArmorComponentViewModel(), Rank = 0 },
                new ItemCreation { Id = "b", Type = ItemType.HeadArmor, Price = 20, Armor = new ItemArmorComponentViewModel(), Rank = 1 },
            ])
            .ReturnsAsync([]);

        SeedDataCommand.Handler seedDataCommandHandler = CreateSeedDataCommandHandler(
            itemsSource: itemsSource.Object,
            activityLogService: new ActivityLogService(new MetadataService()),
            userNotificationsService: new UserNotificationService(new MetadataService()),
            itemService: new ItemService(Mock.Of<IDateTime>(), new Constants()));
        await seedDataCommandHandler.Handle(new SeedDataCommand(), CancellationToken.None);
        var items = await AssertDb.Items.ToArrayAsync();
        Assert.That(items.Length, Is.EqualTo(2));

        // Users buy the new item and equip it.
        User user0 = new() { Gold = 100, HeirloomPoints = 0 };
        UserItem userItemRank0ForUser0 = new() { ItemId = items.First().Id, User = user0 };
        Character character0 = new()
        {
            User = user0,
            EquippedItems =
            {
                new EquippedItem { UserItem = userItemRank0ForUser0, Slot = ItemSlot.Weapon0 },
                new EquippedItem { UserItem = userItemRank0ForUser0, Slot = ItemSlot.Weapon1 },
            },
        };

        User user1 = new() { Gold = 200, HeirloomPoints = 0 };
        UserItem userItemRank0ForUser1 = new() { ItemId = items.First().Id, User = user1 };
        UserItem userItemRank1ForUser1 = new() { ItemId = items.Last().Id, User = user1 };
        Character character1 = new()
        {
            User = user1,
            EquippedItems = { new EquippedItem { UserItem = userItemRank0ForUser1, Slot = ItemSlot.Weapon0 } },
        };

        Character character2 = new()
        {
            User = user1,
            EquippedItems = { new EquippedItem { UserItem = userItemRank1ForUser1, Slot = ItemSlot.Weapon1 } },
        };

        ArrangeDb.Characters.AddRange(character0, character1, character2);
        await ArrangeDb.SaveChangesAsync();

        await seedDataCommandHandler.Handle(new SeedDataCommand(), CancellationToken.None);
        items = await AssertDb.Items.ToArrayAsync();
        Assert.That(items.Length, Is.EqualTo(0));
        var users = await AssertDb.Users.ToArrayAsync();
        Assert.That(users[0].Gold, Is.GreaterThan(100));
        Assert.That(users[0].HeirloomPoints, Is.EqualTo(0));
        Assert.That(users[1].Gold, Is.GreaterThan(200));
        Assert.That(users[1].HeirloomPoints, Is.EqualTo(1));
    }

    [Test]
    public async Task ShouldAddDisabledItem()
    {
        Mock<IItemsSource> itemsSource = new();
        itemsSource.Setup(s => s.LoadItems())
            .ReturnsAsync(
            [
                new ItemCreation { Id = "crpg_disabled_a", Type = ItemType.HeadArmor, Armor = new ItemArmorComponentViewModel { HeadArmor = 9 } },
            ]);

        SeedDataCommand.Handler seedDataCommandHandler = CreateSeedDataCommandHandler(itemsSource: itemsSource.Object);
        await seedDataCommandHandler.Handle(new SeedDataCommand(), CancellationToken.None);

        var items = await AssertDb.Items.ToArrayAsync();
        Assert.That(items.Length, Is.EqualTo(1));
        Assert.That(items[0].Enabled, Is.False, "items with the prefix `crpg_disabled` must be added disabled");
    }

    [Test]
    public async Task ShouldAddSettlementIfDoesntExistsInDb()
    {
        Mock<ISettlementsSource> settlementsSource = new();
        settlementsSource.Setup(s => s.LoadCampaignSettlements())
            .ReturnsAsync(
            [
                new SettlementCreation { Name = "a", Position = new Point(0, 0) },
                new SettlementCreation { Name = "b", Position = new Point(0, 0) },
            ]);

        Mock<ICampaignMap> campaignMapMock = new();
        campaignMapMock
            .Setup(m => m.TranslatePositionForRegion(It.IsAny<Point>(), It.IsAny<Region>(), It.IsAny<Region>()))
            .Returns((Point point, Region _, Region _) => point);

        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(
            settlementsSource: settlementsSource.Object,
            campaignMap: campaignMapMock.Object);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var settlements = await AssertDb.Settlements.ToArrayAsync();
        Assert.That(settlements.Length, Is.EqualTo(2 * (Regions.Length - 1)));

        Assert.That(settlements[0].Id, Is.Not.Zero);
        Assert.That(settlements[0].Name, Is.EqualTo("a"));
        Assert.That(settlements[0].Region, Is.EqualTo(Region.Eu));

        Assert.That(settlements[1].Id, Is.Not.Zero);
        Assert.That(settlements[1].Name, Is.EqualTo("a"));
        Assert.That(settlements[1].Region, Is.EqualTo(Region.Na));

        Assert.That(settlements[2].Id, Is.Not.Zero);
        Assert.That(settlements[2].Name, Is.EqualTo("a"));
        Assert.That(settlements[2].Region, Is.EqualTo(Region.As));

        Assert.That(settlements[3].Name, Is.EqualTo("b"));
    }

    [Test]
    public async Task ShouldModifySettlementIfAlreadyExistsInDb()
    {
        Settlement[] dbSettlements =
        {
            new()
            {
                Name = "a",
                Type = SettlementType.Castle,
                Culture = Culture.Aserai,
                Region = Region.Eu,
                Position = new Point(1, 2),
                Scene = "abc",
            },
            new()
            {
                Name = "a",
                Type = SettlementType.Castle,
                Culture = Culture.Aserai,
                Region = Region.Na,
                Position = new Point(1, 2),
                Scene = "abc",
            },
            new()
            {
                Name = "a",
                Type = SettlementType.Castle,
                Culture = Culture.Aserai,
                Region = Region.As,
                Position = new Point(1, 2),
                Scene = "abc",
            },
        };
        ArrangeDb.Settlements.AddRange(dbSettlements);
        await ArrangeDb.SaveChangesAsync();

        Mock<ISettlementsSource> settlementsSource = new();
        settlementsSource.Setup(s => s.LoadCampaignSettlements())
            .ReturnsAsync(
            [
                new SettlementCreation
                {
                    Name = "a",
                    Type = SettlementType.Town,
                    Culture = Culture.Battania,
                    Position = new Point(3, 4),
                    Scene = "def",
                },
            ]);

        Mock<ICampaignMap> campaignMapMock = new();
        campaignMapMock
            .Setup(m => m.TranslatePositionForRegion(It.IsAny<Point>(), Region.Eu, Region.Eu))
            .Returns(new Point(3, 4));
        campaignMapMock
            .Setup(m => m.TranslatePositionForRegion(It.IsAny<Point>(), Region.Eu, Region.Na))
            .Returns(new Point(4, 5));
        campaignMapMock
            .Setup(m => m.TranslatePositionForRegion(It.IsAny<Point>(), Region.Eu, Region.As))
            .Returns(new Point(5, 6));
        campaignMapMock
            .Setup(m => m.TranslatePositionForRegion(It.IsAny<Point>(), Region.Eu, Region.Oc))
            .Returns(new Point(5, 6));

        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(
            settlementsSource: settlementsSource.Object,
            campaignMap: campaignMapMock.Object);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var settlements = await AssertDb.Settlements.ToArrayAsync();
        Assert.That(settlements.Length, Is.EqualTo(Regions.Length - 1));

        Assert.That(settlements[0].Region, Is.EqualTo(Region.Eu));
        Assert.That(settlements[0].Position, Is.EqualTo(new Point(3, 4)));
        Assert.That(settlements[1].Region, Is.EqualTo(Region.Na));
        Assert.That(settlements[1].Position, Is.EqualTo(new Point(4, 5)));
        Assert.That(settlements[2].Region, Is.EqualTo(Region.As));
        Assert.That(settlements[2].Position, Is.EqualTo(new Point(5, 6)));
        for (int i = 0; i < settlements.Length; i += 1)
        {
            Assert.That(settlements[i].Id, Is.EqualTo(dbSettlements[i].Id));
            Assert.That(settlements[i].Name, Is.EqualTo("a"));
            Assert.That(settlements[i].Type, Is.EqualTo(SettlementType.Town));
            Assert.That(settlements[i].Culture, Is.EqualTo(Culture.Battania));
            Assert.That(settlements[i].Scene, Is.EqualTo("def"));
        }
    }

    [Test]
    public async Task ShouldDeleteSettlementIfDoesntExistInSourceAnymore()
    {
        var dbSettlements = Regions
            .Select(r => new Settlement { Name = "c", Region = r })
            .ToArray();
        ArrangeDb.Settlements.AddRange(dbSettlements);
        await ArrangeDb.SaveChangesAsync();

        Mock<ISettlementsSource> settlementsSource = new();
        settlementsSource.Setup(s => s.LoadCampaignSettlements())
            .ReturnsAsync([]);

        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(settlementsSource: settlementsSource.Object);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var settlements = await AssertDb.Settlements.ToArrayAsync();
        Assert.That(settlements.Length, Is.EqualTo(0));
    }

    [Test]
    public async Task ShouldInsertQuestsFromQuestsSource()
    {
        Mock<IQuestsSource> questsSource = new();
        questsSource.Setup(s => s.LoadQuests())
            .ReturnsAsync(
            [
                new QuestDefinition { Id = 1, Type = QuestType.Daily, RewardGold = 100 },
                new QuestDefinition { Id = 2, Type = QuestType.Weekly, RewardGold = 500 },
            ]);

        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(questsSource: questsSource.Object);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var quests = await AssertDb.QuestDefinitions.ToArrayAsync();
        Assert.That(quests.Length, Is.EqualTo(2));
        Assert.That(quests.Any(q => q.Id == 1 && q.Type == QuestType.Daily && q.RewardGold == 100), Is.True);
        Assert.That(quests.Any(q => q.Id == 2 && q.Type == QuestType.Weekly && q.RewardGold == 500), Is.True);
    }

    [Test]
    public async Task ShouldUpdateExistingQuestFromQuestsSource()
    {
        ArrangeDb.QuestDefinitions.Add(new QuestDefinition { Id = 1, Type = QuestType.Daily, RewardGold = 100 });
        await ArrangeDb.SaveChangesAsync();

        Mock<IQuestsSource> questsSource = new();
        questsSource.Setup(s => s.LoadQuests())
            .ReturnsAsync(
            [
                new QuestDefinition { Id = 1, Type = QuestType.Daily, RewardGold = 200 },
            ]);

        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(questsSource: questsSource.Object);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var quests = await AssertDb.QuestDefinitions.ToArrayAsync();
        Assert.That(quests.Length, Is.EqualTo(1));
        Assert.That(quests[0].RewardGold, Is.EqualTo(200));
    }

    [Test]
    public async Task ShouldDeleteQuestIfDoesntExistInSourceAnymore()
    {
        ArrangeDb.QuestDefinitions.Add(new QuestDefinition { Id = 1, Type = QuestType.Daily, RewardGold = 100 });
        await ArrangeDb.SaveChangesAsync();

        Mock<IQuestsSource> questsSource = new();
        questsSource.Setup(s => s.LoadQuests())
            .ReturnsAsync([]);

        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(questsSource: questsSource.Object);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var quests = await AssertDb.QuestDefinitions.ToArrayAsync();
        Assert.That(quests.Length, Is.EqualTo(0));
    }

    [Test]
    public async Task ShouldSeedDevelopmentCharacterThatCanJoinServers()
    {
        SeedDataCommand.Handler handler = CreateSeedDataCommandHandler(
            itemsSource: new FileItemsSource(),
            settlementsSource: new FileSettlementsSource(),
            campaignMap: new CampaignMap(new FileConstantsSource().LoadConstants(), Mock.Of<IRandom>()),
            activityLogService: new ActivityLogService(new MetadataService()),
            userNotificationsService: new UserNotificationService(new MetadataService()),
            environment: HostingEnvironment.Development);
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        var user = await AssertDb.Users
            .Include(u => u.Items).ThenInclude(ui => ui.Item)
            .Include(u => u.ActiveCharacter!.EquippedItems)
            .FirstAsync(u => u.Name == "Namidaka");
        Assert.That(user.ActiveCharacter!.Level, Is.EqualTo(30));
        Assert.That(user.ActiveCharacter.EquippedItems.Select(ei => ei.Slot), Has.Member(ItemSlot.Weapon0));
        Assert.That(user.Items, Has.All.Matches<UserItem>(ui => ui.Item is { Enabled: true }));
        Assert.That(user.Items.Select(ui => ui.Item!.Type).Distinct(), Is.EquivalentTo(Enum.GetValues<ItemType>()
            .Except([ItemType.Undefined, ItemType.Pistol, ItemType.Banner])));
    }

    [Test]
    public async Task Should_carry_themes_over_to_the_new_version_of_a_reworked_item()
    {
        // Arrange
        Theme roman = new("roman");
        ArrangeDb.Items.Add(CreateDefaultItem(baseId: "crpg_voulge_v2", themes: [roman]));
        await ArrangeDb.SaveChangesAsync();
        var handler = CreateSeedDataCommandHandler(itemsSource: CreateItemsSource("crpg_voulge_v3"));

        // Act
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        // Assert
        var item = await AssertDb.Items.Include(i => i.Themes).SingleAsync();
        Assert.That(item.BaseId, Is.EqualTo("crpg_voulge_v3"));
        Assert.That(item.Themes.Select(t => t.Name), Is.EqualTo(new[] { "roman" }));
    }

    [Test]
    public async Task Should_not_give_a_new_item_the_themes_of_an_unrelated_removed_item()
    {
        // Arrange
        ArrangeDb.Items.Add(CreateDefaultItem(baseId: "crpg_voulge_v2", themes: [new Theme("roman")]));
        await ArrangeDb.SaveChangesAsync();
        var handler = CreateSeedDataCommandHandler(itemsSource: CreateItemsSource("crpg_helmet_v3"));

        // Act
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        // Assert
        var item = await AssertDb.Items.Include(i => i.Themes).SingleAsync();
        Assert.That(item.Themes, Is.Empty);
    }

    [Test]
    public async Task Should_not_copy_themes_from_an_item_version_that_is_still_in_use()
    {
        // Arrange
        ArrangeDb.Items.Add(CreateDefaultItem(baseId: "crpg_voulge_v2", themes: [new Theme("roman")]));
        await ArrangeDb.SaveChangesAsync();
        var handler = CreateSeedDataCommandHandler(itemsSource: CreateItemsSource("crpg_voulge_v2", "crpg_voulge_v3"));

        // Act
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        // Assert
        var newItem = await AssertDb.Items.Include(i => i.Themes).SingleAsync(i => i.BaseId == "crpg_voulge_v3");
        Assert.That(newItem.Themes, Is.Empty);
    }

    [Test]
    public async Task Should_keep_the_themes_of_an_item_that_is_updated()
    {
        // Arrange
        ArrangeDb.Items.Add(CreateDefaultItem(baseId: "crpg_voulge_v2", themes: [new Theme("roman")]));
        await ArrangeDb.SaveChangesAsync();
        var handler = CreateSeedDataCommandHandler(itemsSource: CreateItemsSource("crpg_voulge_v2"));

        // Act
        await handler.Handle(new SeedDataCommand(), CancellationToken.None);

        // Assert
        var item = await AssertDb.Items.Include(i => i.Themes).SingleAsync();
        Assert.That(item.Themes.Select(t => t.Name), Is.EqualTo(new[] { "roman" }));
    }

    private static Item CreateDefaultItem(string baseId = "crpg_item_v1", List<Theme>? themes = null) => new()
    {
        Id = $"{baseId}_h0",
        BaseId = baseId,
        Type = ItemType.HeadArmor,
        Armor = new ItemArmorComponent(),
        Enabled = true,
        Themes = themes ?? [],
    };

    private static IItemsSource CreateItemsSource(params string[] baseIds)
    {
        var items = baseIds.Select(baseId => new ItemCreation
        {
            Id = $"{baseId}_h0",
            BaseId = baseId,
            Type = ItemType.HeadArmor,
            Armor = new ItemArmorComponentViewModel(),
        });

        Mock<IItemsSource> itemsSource = new();
        itemsSource.Setup(s => s.LoadItems()).ReturnsAsync(items.ToArray());
        return itemsSource.Object;
    }

    private SeedDataCommand.Handler CreateSeedDataCommandHandler(
        IItemsSource? itemsSource = null,
        ISettlementsSource? settlementsSource = null,
        ICampaignMap? campaignMap = null,
        IActivityLogService? activityLogService = null,
        IUserNotificationService? userNotificationsService = null,
        IItemService? itemService = null,
        IMarketplaceService? marketplaceService = null,
        IQuestsSource? questsSource = null,
        HostingEnvironment environment = HostingEnvironment.Production)
    {
        return new SeedDataCommand.Handler(
            ActDb,
            itemsSource ?? Mock.Of<IItemsSource>(),
            CreateAppEnv(environment),
            CharacterService,
            ExperienceTable,
            campaignMap ?? CampaignMap,
            settlementsSource ?? Mock.Of<ISettlementsSource>(),
            activityLogService ?? ActivityLogService,
            userNotificationsService ?? UserNotificationsService,
            itemService ?? ItemService,
            marketplaceService ?? MarketplaceService,
            questsSource ?? Mock.Of<IQuestsSource>());
    }

    private static IApplicationEnvironment CreateAppEnv(HostingEnvironment environment)
    {
        Mock<IApplicationEnvironment> appEnv = new();
        appEnv.Setup(e => e.Environment).Returns(environment);
        return appEnv.Object;
    }
}
