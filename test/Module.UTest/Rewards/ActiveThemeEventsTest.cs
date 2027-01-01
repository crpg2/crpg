using Crpg.Module.Api.Models.Themes;
using Crpg.Module.Rewards.Themes;
using Crpg.Module.UTest.Infrastructure;
using NUnit.Framework;

namespace Crpg.Module.UTest.Rewards;

public class ActiveThemeEventsTest
{
    [Test]
    public async Task Should_know_the_active_events_after_a_refresh()
    {
        // Arrange
        FakeCrpgClient crpgClient = new() { ActiveThemeEvents = [new ThemeEvent { Name = "Viking week" }] };
        ActiveThemeEvents activeThemeEvents = new(crpgClient);

        // Act
        await activeThemeEvents.RefreshAsync();

        // Assert
        Assert.That(activeThemeEvents.GetActiveAt(DateTimeOffset.UtcNow).Select(e => e.Name), Is.EqualTo(new[] { "Viking week" }));
    }

    [Test]
    public async Task Should_keep_the_last_known_events_when_the_api_is_unavailable()
    {
        // Arrange
        FakeCrpgClient crpgClient = new() { ActiveThemeEvents = [new ThemeEvent { Name = "Viking week" }] };
        ActiveThemeEvents activeThemeEvents = new(crpgClient);
        await activeThemeEvents.RefreshAsync();
        crpgClient.IsUnavailable = true;

        // Act
        await activeThemeEvents.RefreshAsync();

        // Assert
        Assert.That(activeThemeEvents.GetActiveAt(DateTimeOffset.UtcNow).Select(e => e.Name), Is.EqualTo(new[] { "Viking week" }));
    }

    [Test]
    public async Task Should_keep_the_last_known_events_when_the_api_answers_without_data()
    {
        // Arrange
        FakeCrpgClient crpgClient = new() { ActiveThemeEvents = [new ThemeEvent { Name = "Viking week" }] };
        ActiveThemeEvents activeThemeEvents = new(crpgClient);
        await activeThemeEvents.RefreshAsync();
        crpgClient.ActiveThemeEvents = null;

        // Act
        await activeThemeEvents.RefreshAsync();

        // Assert
        Assert.That(activeThemeEvents.GetActiveAt(DateTimeOffset.UtcNow).Select(e => e.Name), Is.EqualTo(new[] { "Viking week" }));
    }

    [Test]
    public async Task Should_leave_out_an_event_that_has_ended_since_the_last_refresh()
    {
        // Arrange
        DateTimeOffset end = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
        FakeCrpgClient crpgClient = new() { ActiveThemeEvents = [new ThemeEvent { Name = "Viking week", ActiveUntilUtc = end }] };
        ActiveThemeEvents activeThemeEvents = new(crpgClient);
        await activeThemeEvents.RefreshAsync();

        // Act
        var active = activeThemeEvents.GetActiveAt(end);

        // Assert
        Assert.That(active, Is.Empty);
    }
}
