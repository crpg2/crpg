using Crpg.Module.Api;
using Crpg.Module.Api.Models;
using Crpg.Module.Api.Models.ActivityLogs;
using Crpg.Module.Api.Models.Clans;
using Crpg.Module.Api.Models.GameEvents;
using Crpg.Module.Api.Models.Restrictions;
using Crpg.Module.Api.Models.Themes;
using Crpg.Module.Api.Models.Users;

namespace Crpg.Module.UTest.Infrastructure;

internal class FakeCrpgClient : ICrpgClient
{
    public List<ThemeEvent>? ActiveThemeEvents { get; set; } = new();
    public bool IsUnavailable { get; set; }

    public Task<CrpgResult<List<ThemeEvent>>> GetActiveThemeEventsAsync(CancellationToken cancellationToken = default) =>
        IsUnavailable
            ? Task.FromException<CrpgResult<List<ThemeEvent>>>(new HttpRequestException("The API is unavailable"))
            : Task.FromResult(new CrpgResult<List<ThemeEvent>> { Data = ActiveThemeEvents });

    public Task<CrpgResult<CrpgUser>> GetUserAsync(Platform platform, string platformUserId, CrpgRegion region,
        CrpgGameMode gameMode, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<CrpgResult<CrpgUser>> GetTournamentUserAsync(Platform platform, string platformUserId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task CreateActivityLogsAsync(IList<CrpgActivityLog> activityLogs,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<CrpgResult<CrpgClan>> GetClanAsync(int clanId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<CrpgResult<CrpgUsersUpdateResponse>> UpdateUsersAsync(CrpgGameUsersUpdateRequest req,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<CrpgResult<CrpgRestriction>> RestrictUserAsync(CrpgRestrictionRequest req,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task CreateGameEventsAsync(CrpgGameEventsCreateRequest req,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void Dispose()
    {
    }
}
