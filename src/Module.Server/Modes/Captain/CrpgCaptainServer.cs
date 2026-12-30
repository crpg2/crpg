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
        _report = new CaptainRoundReport(new CaptainBotStrength(constants), constants);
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
        if (RoundController.CurrentRoundState is MultiplayerRoundState.Preparation or MultiplayerRoundState.InProgress)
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
        MakeFormationsCharge(networkPeer);
        AbandonOtherFormations(networkPeer.GetComponent<MissionPeer>());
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

    /// <summary>The bot the player is watching if it's one of theirs, or the healthiest one.</summary>
    private static Agent? FindBotToReplace(MissionPeer missionPeer, IEnumerable<Formation> formations)
    {
        Agent? followedAgent = missionPeer.FollowedAgent;
        Agent? healthiestBot = null;
        bool isFollowingOwnBot = false;
        foreach (Formation formation in formations)
        {
            formation.ApplyActionOnEachUnit(agent =>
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
        }

        return isFollowingOwnBot ? followedAgent : healthiestBot;
    }

    private void ReplaceBotsWithDeadCaptains()
    {
        if (SpawnComponent.SpawningBehavior is not CrpgCaptainSpawningBehavior spawningBehavior)
        {
            return;
        }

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

            Agent? bot = FindBotToReplace(missionPeer, spawningBehavior.GetFormations(missionPeer).Select(f => f.formation));
            if (bot != null)
            {
                missionPeer.ControlledFormation = bot.Formation;
                spawningBehavior.SendFormations(missionPeer);
                Mission.ReplaceBotWithPlayer(bot, missionPeer);
                spawningBehavior.TakeCommand(missionPeer);
            }
        }
    }

    private void WriteReport() => _report.Write(Mission, RoundController);

    private void MakeFormationsCharge(NetworkCommunicator networkPeer)
    {
        foreach (Formation formation in GetFormations(networkPeer.GetComponent<MissionPeer>()))
        {
            formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
        }
    }

    /// <summary>When a player leaves, the game only does this for the formation they are in.</summary>
    private void AbandonOtherFormations(MissionPeer? missionPeer)
    {
        foreach (Formation formation in GetFormations(missionPeer).Where(f => f != missionPeer!.ControlledFormation))
        {
            formation.PlayerOwner = null;
            Mission.GetMissionBehavior<MissionScoreboardComponent>().Sides[(int)formation.Team.Side].BotScores.AliveCount +=
                formation.GetCountOfUnitsWithCondition(a => a.IsActive());
        }
    }

    /// <summary>Formations that the player still controls. There are none once they left their team.</summary>
    private IEnumerable<Formation> GetFormations(MissionPeer? missionPeer)
    {
        return missionPeer?.ControlledFormation != null && SpawnComponent.SpawningBehavior is CrpgCaptainSpawningBehavior spawningBehavior
            ? spawningBehavior.GetFormations(missionPeer).Select(f => f.formation).Distinct()
            : Enumerable.Empty<Formation>();
    }

    private void OnPreTeamChanged(NetworkCommunicator networkPeer, Team currentTeam, Team newTeam)
    {
        MakeFormationsCharge(networkPeer);
    }
}
