using Crpg.Application.Captains.Commands;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Characters;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Crpg.Application.UTest.Captains;

public class UpdateCaptainPresetCommandTest : TestBase
{
    [Test]
    public async Task ShouldReplaceBuildAndItems()
    {
        UserItem oldSword = new() { Item = new Item { Id = "old_sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        UserItem newSword = new() { Item = new Item { Id = "new_sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        UserItem helmet = new() { Item = new Item { Id = "helmet", Type = ItemType.HeadArmor, Enabled = true } };
        User user = new() { Items = { oldSword, newSword, helmet } };
        CaptainPreset preset = new()
        {
            User = user,
            Name = "Archers",
            Characteristics = new CharacterCharacteristics { Attributes = new CharacterAttributes { Strength = 30, Agility = 6 } },
            Items =
            {
                new CaptainPresetItem { Slot = ItemSlot.Weapon0, UserItem = oldSword },
                new CaptainPresetItem { Slot = ItemSlot.Head, UserItem = helmet },
            },
        };
        ArrangeDb.CaptainPresets.Add(preset);
        await ArrangeDb.SaveChangesAsync();

        UpdateCaptainPresetCommand.Handler handler = new(ActDb, Mapper, CaptainTestHelper.CreatePresetService());
        var result = await handler.Handle(new UpdateCaptainPresetCommand
        {
            UserId = user.Id,
            CaptainPresetId = preset.Id,
            Preset = CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, newSword.Id)),
        }, CancellationToken.None);

        Assert.That(result.Errors, Is.Null);
        var dbPreset = await AssertDb.CaptainPresets.Include(p => p.Items).FirstAsync(p => p.Id == preset.Id);
        Assert.That(dbPreset.Name, Is.EqualTo("Swordsmen"));
        Assert.That(dbPreset.Characteristics.Attributes.Strength, Is.EqualTo(18));
        Assert.That(dbPreset.Items.Select(i => (i.Slot, i.UserItemId)), Is.EqualTo(new[] { (ItemSlot.Weapon0, newSword.Id) }));
    }

    [Test]
    public async Task ShouldKeepBrokenItems()
    {
        UserItem sword = new() { IsBroken = true, Item = new Item { Id = "sword", Type = ItemType.OneHandedWeapon, Enabled = true } };
        User user = new() { Items = { sword } };
        CaptainPreset preset = new() { User = user, Items = { new CaptainPresetItem { Slot = ItemSlot.Weapon0, UserItem = sword } } };
        ArrangeDb.CaptainPresets.Add(preset);
        await ArrangeDb.SaveChangesAsync();

        UpdateCaptainPresetCommand.Handler handler = new(ActDb, Mapper, CaptainTestHelper.CreatePresetService());
        var result = await handler.Handle(new UpdateCaptainPresetCommand
        {
            UserId = user.Id,
            CaptainPresetId = preset.Id,
            Preset = CaptainTestHelper.CreateUpdate(items: (ItemSlot.Weapon0, sword.Id)),
        }, CancellationToken.None);

        Assert.That(result.Errors, Is.Null);
        Assert.That(result.Data!.Items[0].UserItem.IsBroken, Is.True);
    }

    [Test]
    public async Task ShouldNotUpdatePresetOfAnotherUser()
    {
        User user = new();
        CaptainPreset preset = new() { User = new User() };
        ArrangeDb.Users.Add(user);
        ArrangeDb.CaptainPresets.Add(preset);
        await ArrangeDb.SaveChangesAsync();

        UpdateCaptainPresetCommand.Handler handler = new(ActDb, Mapper, CaptainTestHelper.CreatePresetService());
        var result = await handler.Handle(new UpdateCaptainPresetCommand
        {
            UserId = user.Id,
            CaptainPresetId = preset.Id,
            Preset = CaptainTestHelper.CreateUpdate(),
        }, CancellationToken.None);

        Assert.That(result.Errors![0].Code, Is.EqualTo(ErrorCode.CaptainPresetNotFound));
    }
}
