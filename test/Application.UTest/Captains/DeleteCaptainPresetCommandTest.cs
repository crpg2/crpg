using Crpg.Application.Captains.Commands;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Crpg.Application.UTest.Captains;

public class DeleteCaptainPresetCommandTest : TestBase
{
    [Test]
    public async Task ShouldDeletePreset()
    {
        CaptainPreset preset = new() { User = new User() };
        ArrangeDb.CaptainPresets.Add(preset);
        await ArrangeDb.SaveChangesAsync();

        var result = await new DeleteCaptainPresetCommand.Handler(ActDb).Handle(new DeleteCaptainPresetCommand
        {
            UserId = preset.UserId,
            CaptainPresetId = preset.Id,
        }, CancellationToken.None);

        Assert.That(result.Errors, Is.Null);
        Assert.That(await AssertDb.CaptainPresets.AnyAsync(), Is.False);
    }

    [TestCase(new[] { 34, 33, 33 }, new[] { 50, 50 })]
    [TestCase(new[] { 25, 25, 25, 25 }, new[] { 34, 33, 33 })]
    [TestCase(new[] { 13, 13, 13, 13, 12, 12, 12, 12 }, new[] { 15, 15, 14, 14, 14, 14, 14 })]
    [TestCase(new[] { 60, 30, 10 }, new[] { 75, 25 })]
    [TestCase(new[] { 10, 60, 25, 5 }, new[] { 67, 28, 5 })]
    [TestCase(new[] { 100, 0 }, new[] { 100 })]
    [TestCase(new[] { 100 }, new int[0])]
    public async Task ShouldGiveTheShareOfDeletedFormationsToTheOthers(int[] shares, int[] expectedShares)
    {
        User user = new();
        CaptainPreset deletedPreset = new() { User = user };
        CaptainPreset otherPreset = new() { User = user };
        ArrangeDb.CaptainPresets.AddRange(deletedPreset, otherPreset);
        ArrangeDb.CaptainFormations.AddRange(shares.Select((share, i) => new CaptainFormation
        {
            User = user,
            Number = i + 1,
            CaptainPreset = i == 0 ? deletedPreset : otherPreset,
            Share = share,
        }));
        CaptainPreset presetOfAnotherUser = new() { User = new User() };
        ArrangeDb.CaptainFormations.Add(new CaptainFormation { User = presetOfAnotherUser.User, Number = 1, CaptainPreset = presetOfAnotherUser, Share = 40 });
        await ArrangeDb.SaveChangesAsync();

        await new DeleteCaptainPresetCommand.Handler(ActDb).Handle(new DeleteCaptainPresetCommand
        {
            UserId = user.Id,
            CaptainPresetId = deletedPreset.Id,
        }, CancellationToken.None);

        var formations = await AssertDb.CaptainFormations.OrderBy(f => f.Number).ToArrayAsync();
        Assert.That(formations.Where(f => f.UserId == user.Id).Select(f => f.Share), Is.EqualTo(expectedShares));
        Assert.That(formations.Single(f => f.UserId != user.Id).Share, Is.EqualTo(40));
    }

    [Test]
    public async Task ShouldNotDeletePresetOfAnotherUser()
    {
        CaptainPreset preset = new() { User = new User() };
        User user = new();
        ArrangeDb.CaptainPresets.Add(preset);
        ArrangeDb.Users.Add(user);
        await ArrangeDb.SaveChangesAsync();

        var result = await new DeleteCaptainPresetCommand.Handler(ActDb).Handle(new DeleteCaptainPresetCommand
        {
            UserId = user.Id,
            CaptainPresetId = preset.Id,
        }, CancellationToken.None);

        Assert.That(result.Errors![0].Code, Is.EqualTo(ErrorCode.CaptainPresetNotFound));
        Assert.That(await AssertDb.CaptainPresets.AnyAsync(), Is.True);
    }
}
