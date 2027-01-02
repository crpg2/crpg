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
/// Keeps captains in spectator when one of their formations has no weapon or didn't spend its points, because its bots would be
/// lost for their team. They are told why, and join a team by themselves once they have fixed it on the website: users are
/// updated at the end of each round.
/// </summary>
internal class CrpgCaptainTeamSelectServer : CrpgTeamSelectServerComponent
{
    private const float CheckInterval = 1f;

    private readonly CrpgConstants _constants;
    private readonly MultiplayerRoundController _roundController;

    /// <summary>Players who want to play but can't, with the formations they were told about.</summary>
    private readonly Dictionary<PlayerId, CaptainUnfitFormations> _benchedPlayers = new();
    private MissionTimer? _checkTimer;

    public CrpgCaptainTeamSelectServer(CrpgConstants constants, MultiplayerWarmupComponent warmupComponent, MultiplayerRoundController roundController)
        : base(warmupComponent, roundController, MultiplayerGameType.Captain)
    {
        _constants = constants;
        _roundController = roundController;
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        _checkTimer ??= new MissionTimer(CheckInterval);
        if (_checkTimer.Check(reset: true))
        {
            // During a round, a captain keeps the army they spawned with.
            CheckFormations(includeSpawnedPlayers: _roundController.CurrentRoundState == MultiplayerRoundState.WaitingForPlayers);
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
                SendUnfitFormations(peer, CaptainUnfitFormations.None);
            }

            return base.HandleTeamChange(peer, message);
        }

        // Players whose user isn't loaded yet are checked once it is.
        CrpgUser? user = peer.GetComponent<CrpgPeer>()?.User;
        CaptainUnfitFormations unfitFormations = user == null
            ? CaptainUnfitFormations.None
            : CrpgCaptainSpawningBehavior.GetUnfitFormations(user, _constants);
        if (!unfitFormations.IsEmpty)
        {
            Bench(peer, unfitFormations);
            return true;
        }

        return base.HandleTeamChange(peer, message);
    }

    protected override void BalanceTeams(bool firstBalance)
    {
        CheckFormations(includeSpawnedPlayers: true);
        base.BalanceTeams(firstBalance);
    }

    private static void SendUnfitFormations(NetworkCommunicator networkPeer, CaptainUnfitFormations unfitFormations)
    {
        GameNetwork.BeginModuleEventAsServer(networkPeer);
        GameNetwork.WriteMessage(new UpdateCaptainUnfitFormations { Formations = unfitFormations });
        GameNetwork.EndModuleEventAsServer();
    }

    private void CheckFormations(bool includeSpawnedPlayers)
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
            bool isBenched = _benchedPlayers.TryGetValue(networkPeer.VirtualPlayer.Id, out CaptainUnfitFormations? knownFormations);
            if (!isBenched && (!isInTeam || (!includeSpawnedPlayers && missionPeer.ControlledAgent != null)))
            {
                continue;
            }

            CaptainUnfitFormations unfitFormations = CrpgCaptainSpawningBehavior.GetUnfitFormations(crpgPeer.User, _constants);
            if (unfitFormations.IsEmpty)
            {
                if (isBenched)
                {
                    Unbench(networkPeer);
                }
            }
            else if (!isBenched || !unfitFormations.HasSameFormations(knownFormations!))
            {
                Bench(networkPeer, unfitFormations);
            }
        }
    }

    private void Bench(NetworkCommunicator networkPeer, CaptainUnfitFormations unfitFormations)
    {
        Debug.Print($"Captain {networkPeer.UserName} can't play, formations {unfitFormations}");
        _benchedPlayers[networkPeer.VirtualPlayer.Id] = unfitFormations;
        PlayersWaitingForTeam.Remove(networkPeer.VirtualPlayer.Id);
        networkPeer.ControlledAgent?.FadeOut(true, true);
        ChangeTeamServer(networkPeer, Mission.SpectatorTeam);
        SendUnfitFormations(networkPeer, unfitFormations);
    }

    private void Unbench(NetworkCommunicator networkPeer)
    {
        _benchedPlayers.Remove(networkPeer.VirtualPlayer.Id);
        SendUnfitFormations(networkPeer, CaptainUnfitFormations.None);
        AutoAssignTeam(networkPeer);
    }
}
