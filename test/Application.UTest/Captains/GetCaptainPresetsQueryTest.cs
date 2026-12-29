using Crpg.Application.Captains.Queries;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Users;
using NUnit.Framework;

namespace Crpg.Application.UTest.Captains;

public class GetCaptainPresetsQueryTest : TestBase
{
    [Test]
    public async Task ShouldGetPresetsWithoutTheItemsTheUserDoesNotHaveAnymore()
    {
        UserItem sword = new() { Item = new Item { Id = "sword" } };
        UserItem tradedHelmet = new() { User = new User(), Item = new Item { Id = "helmet" } };
        User user = new() { Items = { sword } };
        ArrangeDb.CaptainPresets.AddRange(
            new CaptainPreset
            {
                User = user,
                Name = "Swordsmen",
                Items =
                {
                    new CaptainPresetItem { Slot = ItemSlot.Weapon0, UserItem = sword },
                    new CaptainPresetItem { Slot = ItemSlot.Head, UserItem = tradedHelmet },
                },
            },
            new CaptainPreset { User = new User() });
        await ArrangeDb.SaveChangesAsync();

        var result = await new GetCaptainPresetsQuery.Handler(ActDb, Mapper)
            .Handle(new GetCaptainPresetsQuery { UserId = user.Id }, CancellationToken.None);

        Assert.That(result.Data!.Select(p => p.Name), Is.EqualTo(new[] { "Swordsmen" }));
        Assert.That(result.Data![0].Items.Select(i => i.UserItem.Item.Id), Is.EqualTo(new[] { "sword" }));
    }
}
