using Crpg.Module.Api;
using Crpg.Module.Api.Models.Themes;
using TaleWorlds.Library;

namespace Crpg.Module.Rewards.Themes;

/// <summary>
/// Keeps the active theme events at hand so that rewards can be computed without waiting for the API.
/// </summary>
internal class ActiveThemeEvents
{
    private readonly ICrpgClient _crpgClient;

    private List<ThemeEvent> _lastKnown = new();

    public ActiveThemeEvents(ICrpgClient crpgClient)
    {
        _crpgClient = crpgClient;
    }

    public List<ThemeEvent> GetActiveAt(DateTimeOffset time) => _lastKnown
        .Where(e => e.ActiveUntilUtc == null || e.ActiveUntilUtc > time)
        .ToList();

    public async Task RefreshAsync()
    {
        try
        {
            _lastKnown = (await _crpgClient.GetActiveThemeEventsAsync()).Data ?? _lastKnown;
        }
        catch (Exception e)
        {
            Debug.Print($"Couldn't get active theme events - {e}");
        }
    }
}
