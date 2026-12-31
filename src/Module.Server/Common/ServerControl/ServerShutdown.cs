using Crpg.Module.Api;
using Crpg.Module.Helpers;
using JetBrains.Annotations;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ListedServer;

namespace Crpg.Module.Common.ServerControl;

/// <summary>
/// Closes the server without interrupting the round. <see cref="ServerShutdownBehavior"/> ends the mission, then the
/// process exits. An empty server exits right away.
/// </summary>
internal static class ServerShutdown
{
    // Longer than the timeout of the requests to the API, for the last rewards, and than the 10 seconds between two
    // missions, after which the lobby is told that the server is finished.
    private const int ExitDelaySeconds = 20;

    // Covers the moment between two tries of a request to the API.
    private static readonly TimeSpan IdleDuration = TimeSpan.FromSeconds(1);

    private static DateTime? _idleSince;
    private static bool _isExiting;

    public static bool IsRequested { get; private set; }
    public static bool IsForUpdate { get; private set; }

    /// <summary>Gets the number of players, including the ones who are loading.</summary>
    public static int PlayersCount => GameNetwork.NetworkPeers?.Count(p => !p.IsServerPeer) ?? 0;

    public static void Init()
    {
        DedicatedServerConsoleCommandManager.AddType(typeof(ServerShutdown));
    }

    public static void Tick()
    {
        if (!IsRequested
            || _isExiting
            || ServerSideIntermissionManager.Instance.AutomatedBattleState == AutomatedBattleState.StartingNextBattle)
        {
            return;
        }

        if (IsIdle())
        {
            Exit(1);
        }
        else if (Mission.Current == null)
        {
            Exit(ExitDelaySeconds);
        }
    }

    private static bool IsIdle()
    {
        if (PlayersCount == 0)
        {
            // They only send what they still hold when the mission ends, which would be too late.
            Mission.Current?.GetMissionBehavior<CrpgActivityLogsBehavior>()?.FlushLogs();
            Mission.Current?.GetMissionBehavior<CrpgGameEventTrackingBehavior>()?.FlushBuffer();
        }

        if (PlayersCount > 0 || HttpCrpgClient.HasPendingRequests)
        {
            _idleSince = null;
            return false;
        }

        _idleSince ??= DateTime.UtcNow;
        return DateTime.UtcNow - _idleSince >= IdleDuration;
    }

    private static void Exit(int delaySeconds)
    {
        _isExiting = true;
        TaleWorlds.MountAndBlade.Module.CurrentModule.ShutDownWithDelay("Requested by a command", delaySeconds);
    }

    [UsedImplicitly]
    [ConsoleCommandMethod("crpg_shutdown", "Closes the server for an update at the end of the round, or of the match for the game modes without rounds")]
    private static void CloseForUpdate()
    {
        IsForUpdate = true;
        RequestShutdown();
    }

    [UsedImplicitly]
    [ConsoleCommandMethod("crpg_restart", "Same as crpg_shutdown but tells the players that the server restarts. The script that runs the server has to start it again")]
    private static void Restart()
    {
        RequestShutdown();
    }

    private static void RequestShutdown()
    {
        if (IsRequested)
        {
            return;
        }

        IsRequested = true;

        // Prevents another mission from starting. end_game_after_mission_is_over can't be used because it ignores the
        // mission that is already running.
        ReflectionHelper.SetField(ServerSideIntermissionManager.Instance, "_remainedAutomatedBattleCount", 0);
        Debug.Print("The server will close at the end of the round or of the match");
    }
}
