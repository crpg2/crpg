using Crpg.Module.Helpers;
using JetBrains.Annotations;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ListedServer;

namespace Crpg.Module.Common.ServerControl;

/// <summary>
/// Closes the server without interrupting the round. <see cref="ServerShutdownBehavior"/> ends the mission, then the
/// process exits.
/// </summary>
internal static class ServerShutdown
{
    // Longer than the timeout of the requests to the API, for the last rewards, and than the 10 seconds between two
    // missions, after which the lobby is told that the server is finished.
    private const int ExitDelaySeconds = 20;

    private static bool _isExiting;

    public static bool IsRequested { get; private set; }
    public static bool IsForUpdate { get; private set; }

    public static void Init()
    {
        DedicatedServerConsoleCommandManager.AddType(typeof(ServerShutdown));
    }

    public static void Tick()
    {
        if (!IsRequested
            || _isExiting
            || Mission.Current != null
            || ServerSideIntermissionManager.Instance.AutomatedBattleState == AutomatedBattleState.StartingNextBattle)
        {
            return;
        }

        _isExiting = true;
        TaleWorlds.MountAndBlade.Module.CurrentModule.ShutDownWithDelay("Requested by a command", ExitDelaySeconds);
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
