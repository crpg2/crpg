using Crpg.Module.Common;
using Crpg.Module.Modes.Battle;
using Crpg.Module.Rewards;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using static TaleWorlds.MountAndBlade.MissionLobbyComponent;

namespace Crpg.Module.Modes.Captain;

/// <summary>Battle where players control bots and continue the round as one of them after dying.</summary>
internal class CrpgCaptainServer : CrpgBattleServer
{
    private readonly CaptainRoundReport _report;

    public CrpgCaptainServer(CrpgCaptainClient captainClient, CrpgRewardServer rewardServer, CrpgConstants constants)
        : base(captainClient, MultiplayerGameType.Captain, rewardServer)
    {
        _report = new CaptainRoundReport(new CaptainBotStrength(constants));
    }

    public override void AfterStart()
    {
        base.AfterStart();
        MissionPeer.OnPreTeamChanged += OnPreTeamChanged;
        RoundController.OnRoundStarted += _report.Reset;
        RoundController.OnRoundEnding += WriteReport;
        CrpgCharacterBuilder.LogBowsWithoutBotVersion();

        // The game ends the match when a team has no players, unless it's supposed to have bots. The number itself is
        // not used, see crpg_controlled_bots_count.
        foreach (var option in new[] { MultiplayerOptions.OptionType.NumberOfBotsTeam1, MultiplayerOptions.OptionType.NumberOfBotsTeam2 })
        {
            if (option.GetIntValue() == 0)
            {
                option.SetValue(1);
            }
        }
    }

    public override void OnRemoveBehavior()
    {
        MissionPeer.OnPreTeamChanged -= OnPreTeamChanged;
        RoundController.OnRoundStarted -= _report.Reset;
        RoundController.OnRoundEnding -= WriteReport;
        base.OnRemoveBehavior();
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (MissionLobbyComponent.CurrentMultiplayerState == MultiplayerGameState.Playing
            && RoundController.IsRoundInProgress
            && CanGameModeSystemsTickThisFrame)
        {
            ReplaceBotsWithDeadCaptains();
            _report.OnTick(Mission.CurrentTime);
        }
    }

    public override void OnAgentBuild(Agent agent, Banner banner)
    {
        base.OnAgentBuild(agent, banner);
        if (RoundController.IsRoundInProgress)
        {
            _report.OnAgentBuild(agent);
        }
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
        if (RoundController.IsRoundInProgress)
        {
            _report.OnAgentRemoved(affectedAgent, affectorAgent, agentState);
        }
    }

    public override void OnScoreHit(
        Agent affectedAgent,
        Agent affectorAgent,
        WeaponComponentData attackerWeapon,
        bool isBlocked,
        bool isSiegeEngineHit,
        in Blow blow,
        in AttackCollisionData collisionData,
        float damagedHp,
        float hitDistance,
        float shotDifficulty)
    {
        base.OnScoreHit(affectedAgent, affectorAgent, attackerWeapon, isBlocked, isSiegeEngineHit, blow, collisionData, damagedHp, hitDistance, shotDifficulty);
        if (RoundController.IsRoundInProgress)
        {
            _report.OnHit(affectedAgent, affectorAgent, damagedHp, blow.IsMissile, isBlocked);
        }
    }

    public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
    {
        base.OnAgentShootMissile(shooterAgent, weaponIndex, position, velocity, orientation, hasRigidBody, forcedMissileIndex);
        if (RoundController.IsRoundInProgress)
        {
            _report.OnShot(shooterAgent);
        }
    }

    protected override void HandleEarlyPlayerDisconnect(NetworkCommunicator networkPeer)
    {
        base.HandleEarlyPlayerDisconnect(networkPeer);
        MakeFormationCharge(networkPeer);
    }

    /// <summary>The game doesn't tell joining clients who owns the existing bots, which they need to compute their stats.</summary>
    protected override void HandleLateNewClientAfterSynchronized(NetworkCommunicator networkPeer)
    {
        base.HandleLateNewClientAfterSynchronized(networkPeer);
        if (networkPeer.IsServerPeer)
        {
            return;
        }

        foreach (Agent agent in Mission.Agents)
        {
            if (agent.OwningAgentMissionPeer == null)
            {
                continue;
            }

            GameNetwork.BeginModuleEventAsServer(networkPeer);
            GameNetwork.WriteMessage(new SetAgentOwningMissionPeer(agent.Index, agent.OwningAgentMissionPeer.Peer));
            GameNetwork.EndModuleEventAsServer();
        }
    }

    private static Agent? FindBotToReplace(MissionPeer missionPeer)
    {
        Agent? followedAgent = missionPeer.FollowedAgent;
        Agent? healthiestBot = null;
        bool isFollowingOwnBot = false;
        missionPeer.ControlledFormation.ApplyActionOnEachUnit(agent =>
        {
            if (!agent.IsActive() || !agent.IsAIControlled)
            {
                return;
            }

            isFollowingOwnBot |= agent == followedAgent;
            if (healthiestBot == null || agent.Health > healthiestBot.Health)
            {
                healthiestBot = agent;
            }
        });

        return isFollowingOwnBot ? followedAgent : healthiestBot;
    }

    private void ReplaceBotsWithDeadCaptains()
    {
        foreach (NetworkCommunicator networkPeer in GameNetwork.NetworkPeers)
        {
            var missionPeer = networkPeer.GetComponent<MissionPeer>();
            if (!networkPeer.IsSynchronized
                || missionPeer?.Team == null
                || missionPeer.ControlledAgent != null
                || missionPeer.ControlledFormation == null
                || missionPeer.SpawnCountThisRound == 0
                || !missionPeer.SpawnTimer.Check(Mission.CurrentTime))
            {
                continue;
            }

            Agent? bot = FindBotToReplace(missionPeer);
            if (bot != null)
            {
                Mission.ReplaceBotWithPlayer(bot, missionPeer);
            }
        }
    }

    private void WriteReport() => _report.Write(Mission, RoundController);

    private void MakeFormationCharge(NetworkCommunicator networkPeer)
    {
        networkPeer.GetComponent<MissionPeer>()?.ControlledFormation?.SetMovementOrder(MovementOrder.MovementOrderCharge);
    }

    private void OnPreTeamChanged(NetworkCommunicator networkPeer, Team currentTeam, Team newTeam)
    {
        MakeFormationCharge(networkPeer);
    }
}
