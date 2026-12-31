using Crpg.Module.Helpers;
using Crpg.Module.Modes.Dtv;
using Crpg.Module.Modes.Duel;
using Crpg.Module.Modes.TrainingGround;
using Crpg.Module.Notifications;
using TaleWorlds.MountAndBlade;
using static TaleWorlds.MountAndBlade.MissionLobbyComponent;

namespace Crpg.Module.Common.ServerControl;

/// <summary>
/// Warns the players when a <see cref="ServerShutdown"/> is requested and ends the mission at the end of the round. The
/// game modes without rounds finish their match, except the duel ones, where a match lasts for hours. DTV has its own
/// rounds, so <see cref="CrpgDtvServer"/> ends the game itself.
/// </summary>
internal class ServerShutdownBehavior : MissionNetwork
{
    // Placeholder.
    private const int DuelDelaySeconds = 60;

    private MissionLobbyComponent _lobbyComponent = null!;
    private MissionMultiplayerGameModeBase _gameMode = null!;
    private MultiplayerRoundController? _roundController;
    private MissionTimer? _duelTimer;
    private bool _isAnnounced;
    private bool _isEndAnnounced;

    private bool IsDuel => _gameMode is CrpgDuelServer or CrpgTrainingGroundServer;

    public override void AfterStart()
    {
        base.AfterStart();
        _lobbyComponent = Mission.GetMissionBehavior<MissionLobbyComponent>();
        _gameMode = Mission.GetMissionBehavior<MissionMultiplayerGameModeBase>();
        _roundController = Mission.GetMissionBehavior<MultiplayerRoundController>();
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (!ServerShutdown.IsRequested)
        {
            return;
        }

        if (_lobbyComponent.CurrentMultiplayerState == MultiplayerGameState.Ending)
        {
            if (!_isEndAnnounced)
            {
                _isEndAnnounced = true;
                Broadcast(CreateDelayNotification((int)PostMatchWaitDuration));
            }

            return;
        }

        if (IsNothingInProgress() || _duelTimer?.Check() == true)
        {
            _lobbyComponent.SetStateEndingAsServer();
            return;
        }

        if (!_isAnnounced)
        {
            _isAnnounced = true;
            _duelTimer = IsDuel ? new MissionTimer(DuelDelaySeconds) : null;
            Broadcast(CreateNotification());
        }

        if (_roundController is { CurrentRoundState: MultiplayerRoundState.Ending or MultiplayerRoundState.Ended, IsMatchEnding: false })
        {
            // Makes the round controller end the match instead of starting another round. Set from Ending so that the teams
            // are not balanced after the last round.
            ReflectionHelper.SetProperty(_roundController, nameof(MultiplayerRoundController.IsMatchEnding), true);
        }
    }

    protected override void HandleNewClientAfterSynchronized(NetworkCommunicator networkPeer)
    {
        base.HandleNewClientAfterSynchronized(networkPeer);
        if (!_isAnnounced || _isEndAnnounced)
        {
            return;
        }

        GameNetwork.BeginModuleEventAsServer(networkPeer);
        GameNetwork.WriteMessage(CreateNotification());
        GameNetwork.EndModuleEventAsServer();
    }

    private static void Broadcast(CrpgNotificationId notification)
    {
        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(notification);
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }

    private static CrpgNotificationId CreateDelayNotification(int seconds)
    {
        CrpgNotificationId notification = CreateNotification("delay");
        notification.Variables["SECONDS"] = seconds.ToString();
        return notification;
    }

    private static CrpgNotificationId CreateNotification(string moment)
    {
        return new CrpgNotificationId
        {
            Type = CrpgNotificationType.Announcement,
            TextId = "str_notification",
            TextVariation = $"{(ServerShutdown.IsForUpdate ? "server_closing" : "server_restarting")}_{moment}",
            SoundEvent = string.Empty,
        };
    }

    private CrpgNotificationId CreateNotification()
    {
        if (_duelTimer != null)
        {
            return CreateDelayNotification((int)Math.Ceiling(_duelTimer.GetRemainingTimeInSeconds()));
        }

        bool hasRounds = _roundController != null || _gameMode is CrpgDtvServer;
        return CreateNotification(hasRounds ? "round" : "match");
    }

    private bool IsNothingInProgress()
    {
        return _lobbyComponent.CurrentMultiplayerState == MultiplayerGameState.WaitingFirstPlayers // Includes the warmup.
               || _roundController?.CurrentRoundState == MultiplayerRoundState.WaitingForPlayers;
    }
}
