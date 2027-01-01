using Crpg.Module.Api.Models.Users;
using Crpg.Module.Common;
using Crpg.Module.Common.TeamSelect;
using NetworkMessages.FromClient;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.PlayerServices;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Keeps captains with an unarmed formation in spectator, because its bots would be lost for their team. They are told why, and
/// join a team by themselves once they have equipped a weapon on the website: users are updated at the end of each round.
/// </summary>
internal class CrpgCaptainTeamSelectServer : CrpgTeamSelectServerComponent
{
    private const float CheckInterval = 1f;

    private readonly MultiplayerRoundController _roundController;

    /// <summary>Players who want to play but can't, with the unarmed formations they were told about.</summary>
    private readonly Dictionary<PlayerId, int[]> _benchedPlayers = new();
    private MissionTimer? _checkTimer;

    public CrpgCaptainTeamSelectServer(MultiplayerWarmupComponent warmupComponent, MultiplayerRoundController roundController)
        : base(warmupComponent, roundController, MultiplayerGameType.Captain)
    {
        _roundController = roundController;
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        _checkTimer ??= new MissionTimer(CheckInterval);
        if (_checkTimer.Check(reset: true))
        {
            // During a round, a captain keeps the army they spawned with.
            CheckWeapons(includeSpawnedPlayers: _roundController.CurrentRoundState == MultiplayerRoundState.WaitingForPlayers);
        }
    }

    public override void OnPlayerDisconnectedFromServer(NetworkCommunicator networkPeer)
    {
        base.OnPlayerDisconnectedFromServer(networkPeer);
        _benchedPlayers.Remove(networkPeer.VirtualPlayer.Id);
    }

    protected override bool HandleTeamChange(NetworkCommunicator peer, TeamChange message)
    {
        if (message.TeamIndex == Mission.SpectatorTeam.TeamIndex && !message.AutoAssign)
        {
            if (_benchedPlayers.Remove(peer.VirtualPlayer.Id))
            {
                SendUnarmedFormations(peer, Array.Empty<int>());
            }

            return base.HandleTeamChange(peer, message);
        }

        // Players whose user isn't loaded yet are checked once it is.
        CrpgUser? user = peer.GetComponent<CrpgPeer>()?.User;
        int[] unarmedFormations = user == null ? Array.Empty<int>() : CrpgCaptainSpawningBehavior.GetUnarmedFormations(user);
        if (unarmedFormations.Length != 0)
        {
            Bench(peer, unarmedFormations);
            return true;
        }

        return base.HandleTeamChange(peer, message);
    }

    protected override void BalanceTeams(bool firstBalance)
    {
        CheckWeapons(includeSpawnedPlayers: true);
        base.BalanceTeams(firstBalance);
    }

    private static void SendUnarmedFormations(NetworkCommunicator networkPeer, int[] unarmedFormations)
    {
        GameNetwork.BeginModuleEventAsServer(networkPeer);
        GameNetwork.WriteMessage(new UpdateCaptainUnarmedFormations { FormationNumbers = unarmedFormations });
        GameNetwork.EndModuleEventAsServer();
    }

    private void CheckWeapons(bool includeSpawnedPlayers)
    {
        foreach (NetworkCommunicator networkPeer in GameNetwork.NetworkPeers)
        {
            MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
            CrpgPeer? crpgPeer = networkPeer.GetComponent<CrpgPeer>();
            if (!networkPeer.IsSynchronized || missionPeer == null || crpgPeer?.User == null || crpgPeer.UserLoading)
            {
                continue;
            }

            bool isInTeam = missionPeer.Team != null && missionPeer.Team.Side != BattleSideEnum.None;
            bool isBenched = _benchedPlayers.TryGetValue(networkPeer.VirtualPlayer.Id, out int[]? knownFormations);
            if (!isBenched && (!isInTeam || (!includeSpawnedPlayers && missionPeer.ControlledAgent != null)))
            {
                continue;
            }

            int[] unarmedFormations = CrpgCaptainSpawningBehavior.GetUnarmedFormations(crpgPeer.User);
            if (unarmedFormations.Length == 0)
            {
                if (isBenched)
                {
                    Unbench(networkPeer);
                }
            }
            else if (!isBenched || !unarmedFormations.SequenceEqual(knownFormations!))
            {
                Bench(networkPeer, unarmedFormations);
            }
        }
    }

    private void Bench(NetworkCommunicator networkPeer, int[] unarmedFormations)
    {
        Debug.Print($"Captain {networkPeer.UserName} can't play, unarmed formations: {string.Join(", ", unarmedFormations)}");
        _benchedPlayers[networkPeer.VirtualPlayer.Id] = unarmedFormations;
        PlayersWaitingForTeam.Remove(networkPeer.VirtualPlayer.Id);
        networkPeer.ControlledAgent?.FadeOut(true, true);
        ChangeTeamServer(networkPeer, Mission.SpectatorTeam);
        SendUnarmedFormations(networkPeer, unarmedFormations);
    }

    private void Unbench(NetworkCommunicator networkPeer)
    {
        _benchedPlayers.Remove(networkPeer.VirtualPlayer.Id);
        SendUnarmedFormations(networkPeer, Array.Empty<int>());
        AutoAssignTeam(networkPeer);
    }
}
