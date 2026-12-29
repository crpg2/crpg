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
