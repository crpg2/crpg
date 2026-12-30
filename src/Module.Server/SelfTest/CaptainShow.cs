using Crpg.Module.Common;
using Crpg.Module.Common.Network;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Plays the battles of <see cref="CaptainSimulation"/> on a normal server, launched with <c>/crpg_captain_show results.txt</c>,
/// so that they can be watched with the game. They start once a player is there.
/// </summary>
internal static class CaptainShow
{
    private const string LaunchArgument = "/crpg_captain_show";
    private static readonly string? ResultsPath = Environment.GetCommandLineArgs().SkipWhile(a => a != LaunchArgument).Skip(1).FirstOrDefault();
    private static Mission? _mission;
    private static IEnumerator<bool>? _simulation;

    public static void Tick()
    {
        if (ResultsPath == null)
        {
            return;
        }

        Mission? mission = Mission.Current;
        if (mission?.CurrentState != Mission.State.Continuing || !GameNetwork.NetworkPeers.Any(p => p.IsSynchronized && !p.IsServerPeer))
        {
            return;
        }

        if (_mission != mission)
        {
            _mission = mission;
            KickInactiveBehavior? kickInactive = mission.GetMissionBehavior<KickInactiveBehavior>();
            if (kickInactive != null)
            {
                mission.RemoveMissionBehavior(kickInactive);
            }

            _simulation = new CaptainSimulation(mission, Write, ResultsPath + ".order").Run().GetEnumerator();
        }

        try
        {
            _simulation?.MoveNext();
        }
        catch (Exception e)
        {
            _simulation = null;
            Write($"FAIL {e.Message}");
        }
    }

    private static void Write(string line)
    {
        File.AppendAllText(ResultsPath!, line + Environment.NewLine);
        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(new CrpgServerMessage { Message = line, Red = 1f, Green = 0.8f, Blue = 0.3f, Alpha = 1f });
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }
}
