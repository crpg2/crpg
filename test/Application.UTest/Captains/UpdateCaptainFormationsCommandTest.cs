using Crpg.Application.Captains.Commands;
using Crpg.Application.Captains.Models;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Crpg.Application.UTest.Captains;

public class UpdateCaptainFormationsCommandTest : TestBase
{
    [Test]
    public async Task ShouldReplaceFormations()
    {
        User user = new();
        CaptainPreset archers = new() { User = user };
        CaptainPreset swordsmen = new() { User = user };
        ArrangeDb.CaptainPresets.AddRange(archers, swordsmen);
        ArrangeDb.CaptainFormations.AddRange(
            new CaptainFormation { User = user, Number = 1, CaptainPreset = archers, Share = 50 },
            new CaptainFormation { User = user, Number = 2, CaptainPreset = archers, Share = 50 });
        await ArrangeDb.SaveChangesAsync();

        UpdateCaptainFormationsCommand.Handler handler = new(ActDb, Mapper);
        var result = await handler.Handle(new UpdateCaptainFormationsCommand
        {
            UserId = user.Id,
            Formations = new[]
            {
                new CaptainFormationViewModel { Number = 8, CaptainPresetId = archers.Id, Share = 30 },
                new CaptainFormationViewModel { Number = 1, CaptainPresetId = swordsmen.Id, Share = 70 },
            },
        }, CancellationToken.None);

        Assert.That(result.Data!.Select(f => f.Number), Is.EqualTo(new[] { 1, 8 }));
        var formations = await AssertDb.CaptainFormations.OrderBy(f => f.Number).ToArrayAsync();
        Assert.That(formations.Select(f => (f.Number, f.CaptainPresetId, f.Share)),
            Is.EqualTo(new[] { (1, swordsmen.Id, 70), (8, archers.Id, 30) }));
    }

    [Test]
    public async Task ShouldRefusePresetOfAnotherUser()
    {
        User user = new();
        CaptainPreset preset = new() { User = new User() };
        ArrangeDb.Users.Add(user);
        ArrangeDb.CaptainPresets.Add(preset);
        await ArrangeDb.SaveChangesAsync();

        UpdateCaptainFormationsCommand.Handler handler = new(ActDb, Mapper);
        var result = await handler.Handle(new UpdateCaptainFormationsCommand
        {
            UserId = user.Id,
            Formations = new[] { new CaptainFormationViewModel { Number = 1, CaptainPresetId = preset.Id, Share = 100 } },
        }, CancellationToken.None);

        Assert.That(result.Errors![0].Code, Is.EqualTo(ErrorCode.CaptainPresetNotFound));
    }

    [TestCase(new int[0], new int[0], true)]
    [TestCase(new[] { 1 }, new[] { 100 }, true)]
    [TestCase(new[] { 1, 8 }, new[] { 100, 0 }, true)]
    [TestCase(new[] { 1, 2 }, new[] { 50, 49 }, false)]
    [TestCase(new[] { 1, 2 }, new[] { 60, 60 }, false)]
    [TestCase(new[] { 1, 2 }, new[] { 120, -20 }, false)]
    [TestCase(new[] { 1, 1 }, new[] { 50, 50 }, false)]
    [TestCase(new[] { 0 }, new[] { 100 }, false)]
    [TestCase(new[] { 9 }, new[] { 100 }, false)]
    public void ValidatorShouldCheckNumbersAndShares(int[] numbers, int[] shares, bool expectedValid)
    {
        UpdateCaptainFormationsCommand cmd = new()
        {
            Formations = numbers
                .Select((n, i) => new CaptainFormationViewModel { Number = n, CaptainPresetId = 1, Share = shares[i] })
                .ToArray(),
        };

        var res = new UpdateCaptainFormationsCommand.Validator(CaptainTestHelper.Constants).Validate(cmd);
        Assert.That(res.IsValid, Is.EqualTo(expectedValid));
    }
}
