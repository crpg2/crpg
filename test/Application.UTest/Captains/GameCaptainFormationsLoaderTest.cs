using Crpg.Application.Captains;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Characters;
using Crpg.Domain.Entities.Clans;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Users;
using NUnit.Framework;

namespace Crpg.Application.UTest.Captains;

public class GameCaptainFormationsLoaderTest : TestBase
{
    [Test]
    public async Task ShouldOnlyGiveItemsThatCanBeEquipped()
    {
        Clan clan = new();
        User user = new() { ClanMembership = new ClanMember { Clan = clan } };
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        UserItem sword = new() { User = user, Item = new Item { Id = "sword", Enabled = true } };
        UserItem brokenHelmet = new() { User = user, IsBroken = true, Item = new Item { Id = "helmet", Enabled = true } };
        UserItem disabledGloves = new() { User = user, Item = new Item { Id = "gloves", Enabled = false } };
        UserItem personalBoots = new() { User = user, Item = new Item { Id = "boots", Enabled = false }, PersonalItem = new PersonalItem() };
        UserItem lentArmor = new()
        {
            User = user,
            Item = new Item { Id = "armor", Enabled = true },
            ClanArmoryItem = new ClanArmoryItem { LenderClanId = clan.Id, LenderUserId = user.Id },
        };
        UserItem tradedCape = new() { User = new User(), Item = new Item { Id = "cape", Enabled = true } };
        CaptainPreset preset = new()
        {
            User = user,
            Name = "Swordsmen",
            Characteristics = new CharacterCharacteristics { Attributes = new CharacterAttributes { Strength = 18 } },
            Items =
            {
                new CaptainPresetItem { Slot = ItemSlot.Weapon0, UserItem = sword },
                new CaptainPresetItem { Slot = ItemSlot.Head, UserItem = brokenHelmet },
                new CaptainPresetItem { Slot = ItemSlot.Hand, UserItem = disabledGloves },
                new CaptainPresetItem { Slot = ItemSlot.Leg, UserItem = personalBoots },
                new CaptainPresetItem { Slot = ItemSlot.Body, UserItem = lentArmor },
                new CaptainPresetItem { Slot = ItemSlot.Shoulder, UserItem = tradedCape },
            },
        };
        ArrangeDb.CaptainFormations.AddRange(
            new CaptainFormation { User = user, Number = 2, CaptainPreset = preset, Share = 40 },
            new CaptainFormation { User = user, Number = 3, CaptainPreset = preset, Share = 0 },
            new CaptainFormation { User = user, Number = 1, CaptainPreset = preset, Share = 60 });
        await ArrangeDb.SaveChangesAsync();

        var formationsByUserId = await GameCaptainFormationsLoader.LoadAsync(ActDb, Mapper, [user.Id, 1000], CancellationToken.None);

        Assert.That(formationsByUserId.Keys, Is.EqualTo(new[] { user.Id }));
        var formations = formationsByUserId[user.Id];
        Assert.That(formations.Select(f => (f.Number, f.Share, f.PresetName)), Is.EqualTo(new[] { (1, 60, "Swordsmen"), (2, 40, "Swordsmen") }));
        Assert.That(formations[0].Characteristics.Attributes.Strength, Is.EqualTo(18));
        foreach (var formation in formations)
        {
            Assert.That(formation.EquippedItems.Select(i => i.UserItem.ItemId), Is.EquivalentTo(new[] { "sword", "boots" }));
        }
    }
}
