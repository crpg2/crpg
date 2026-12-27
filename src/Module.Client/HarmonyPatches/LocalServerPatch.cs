#if DEBUG
using System.Diagnostics;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Diamond;
using TaleWorlds.MountAndBlade.Multiplayer;
using Debug = TaleWorlds.Library.Debug;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// The address given to join a server is its public one, which often can't be reached from the network of the server
/// itself (e.g. behind a CGNAT). Use the local address to join your own server when it runs on this computer.
/// </summary>
[HarmonyPatch]
internal static class LocalServerPatch
{
    private const string ServerProcessName = "DedicatedCustomServer.Starter";

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MissionBasedMultiplayerGameMode), nameof(MissionBasedMultiplayerGameMode.JoinCustomGame))]
    public static void PrefixJoinCustomGame(JoinGameData joinGameData)
    {
        GameServerProperties server = joinGameData.GameServerProperties;
        if (server.HostId == NetworkMain.GameClient.PlayerID && Process.GetProcessesByName(ServerProcessName).Length > 0)
        {
            Debug.Print($"Join own server {server.Name} with the local address instead of {server.Address}");
            server.Address = "127.0.0.1";
        }
    }
}
#endif
