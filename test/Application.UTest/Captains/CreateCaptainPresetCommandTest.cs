using Crpg.Application.Captains.Commands;
using Crpg.Application.Captains.Models;
using Crpg.Application.Characters.Models;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Clans;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Crpg.Application.UTest.Captains;

public class CreateCaptainPresetCommandTest : TestBase
{
    [Test]
    public async Task ShouldCreatePreset()
    {
        UserItem sword = new() { Item = new Item { Id = "sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        User user = new() { Items = { sword } };
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, sword.Id)));

        Assert.That(result.Errors, Is.Null);
        Assert.That(result.Data!.Name, Is.EqualTo("Swordsmen"));
        Assert.That(result.Data.Items[0].UserItem.Item.Id, Is.EqualTo("sword"));

        var preset = await AssertDb.CaptainPresets.Include(p => p.Items).FirstAsync(p => p.UserId == user.Id);
        Assert.That(preset.Characteristics.Attributes.Strength, Is.EqualTo(18));
        Assert.That(preset.Characteristics.Attributes.Points, Is.Zero);
        Assert.That(preset.Characteristics.Skills.Points, Is.Zero);
        Assert.That(preset.Items.Select(i => (i.Slot, i.UserItemId)), Is.EqualTo(new[] { (ItemSlot.Weapon0, sword.Id) }));
    }

    [Test]
    public async Task ShouldAllowTheSameItemInSeveralPresets()
    {
        UserItem sword = new() { Item = new Item { Id = "sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        User user = new() { Items = { sword } };
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        await Handle(user.Id, CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, sword.Id)));
        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, sword.Id)));

        Assert.That(result.Errors, Is.Null);
        Assert.That(await AssertDb.CaptainPresetItems.CountAsync(i => i.UserItemId == sword.Id), Is.EqualTo(2));
    }

    [Test]
    public async Task ShouldAllowPresetWithoutItems()
    {
        User user = new();
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate());

        Assert.That(result.Errors, Is.Null);
    }

    [Test]
    public async Task ShouldConvertPoints()
    {
        User user = new();
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        // 6 attribute points too many, paid with 12 of the 32 skill points.
        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate(new CharacterCharacteristicsViewModel
        {
            Attributes = new CharacterAttributesViewModel { Strength = 24, Agility = 18 },
            Skills = new CharacterSkillsViewModel { IronFlesh = 8, PowerStrike = 6, Athletics = 5 },
        }));

        Assert.That(result.Errors, Is.Null);
        Assert.That(result.Data!.Characteristics.Attributes.Points, Is.Zero);
        Assert.That(result.Data.Characteristics.Skills.Points, Is.EqualTo(1));
    }

    [TestCase(30, 30, 0, ErrorCode.NotEnoughAttributePoints)]
    [TestCase(18, 18, 7, ErrorCode.SkillRequirementNotMet)]
    [TestCase(2, 18, 0, ErrorCode.CharacteristicDecreased)]
    [TestCase(int.MaxValue, 10, 0, ErrorCode.NotEnoughAttributePoints)]
    public async Task ShouldRefuseImpossibleBuilds(int strength, int agility, int powerStrike, ErrorCode expectedError)
    {
        User user = new();
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate(new CharacterCharacteristicsViewModel
        {
            Attributes = new CharacterAttributesViewModel { Strength = strength, Agility = agility },
            Skills = new CharacterSkillsViewModel { PowerStrike = powerStrike },
        }));

        Assert.That(result.Errors![0].Code, Is.EqualTo(expectedError));
        Assert.That(await AssertDb.CaptainPresets.AnyAsync(), Is.False);
    }

    [Test]
    public async Task ShouldRefuseItemOfAnotherUser()
    {
        UserItem sword = new() { Item = new Item { Id = "sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        User user = new();
        ArrangeDb.Users.AddRange(user, new User { Items = { sword } });
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, sword.Id)));

        Assert.That(result.Errors![0].Code, Is.EqualTo(ErrorCode.UserItemNotFound));
    }

    [Test]
    public async Task ShouldAllowItemBorrowedFromTheClanArmory()
    {
        Clan clan = new();
        User lender = new() { ClanMembership = new ClanMember { Clan = clan } };
        User borrower = new() { ClanMembership = new ClanMember { Clan = clan } };
        ArrangeDb.Users.AddRange(lender, borrower);
        await ArrangeDb.SaveChangesAsync();

        UserItem sword = new()
        {
            UserId = lender.Id,
            Item = new Item { Id = "sword", Type = ItemType.OneHandedWeapon, Enabled = true },
            ClanArmoryItem = new ClanArmoryItem { LenderClanId = clan.Id, LenderUserId = lender.Id },
            ClanArmoryBorrowedItem = new ClanArmoryBorrowedItem { BorrowerClanId = clan.Id, BorrowerUserId = borrower.Id },
        };
        ArrangeDb.UserItems.Add(sword);
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(borrower.Id, CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, sword.Id)));

        Assert.That(result.Errors, Is.Null);
    }

    [Test]
    public async Task ShouldRefuseItemInTheWrongSlot()
    {
        UserItem sword = new() { Item = new Item { Id = "sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        User user = new() { Items = { sword } };
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate(items: (ItemSlot.Head, sword.Id)));

        Assert.That(result.Errors![0].Code, Is.EqualTo(ErrorCode.ItemBadSlot));
    }

    [Test]
    public async Task ShouldRefuseMorePresetsThanTheLimit()
    {
        User user = new();
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();
        ArrangeDb.CaptainPresets.AddRange(Enumerable.Range(0, CaptainTestHelper.Constants.CaptainMaxPresets)
            .Select(_ => new CaptainPreset { UserId = user.Id }));
        await ArrangeDb.SaveChangesAsync();

        var result = await Handle(user.Id, CaptainTestHelper.CreateUpdate());

        Assert.That(result.Errors![0].Code, Is.EqualTo(ErrorCode.CaptainPresetLimitReached));
    }

    [Test]
    public void ValidatorShouldRefuseSeveralItemsInTheSameSlot()
    {
        CaptainPresetUpdateViewModel update = CaptainTestHelper.CreateUpdate(items: new[] { (ItemSlot.Head, 1), (ItemSlot.Head, 2) });

        Assert.That(new CaptainPresetUpdateViewModel.Validator().Validate(update).IsValid, Is.False);
    }

    private async Task<Result<CaptainPresetViewModel>> Handle(int userId, CaptainPresetUpdateViewModel update)
    {
        CreateCaptainPresetCommand.Handler handler = new(ActDb, Mapper, CaptainTestHelper.CreatePresetService(), CaptainTestHelper.Constants);
        return await handler.Handle(new CreateCaptainPresetCommand { UserId = userId, Preset = update }, CancellationToken.None);
    }
}
