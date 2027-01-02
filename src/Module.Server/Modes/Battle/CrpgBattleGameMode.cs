#if CRPG_SERVER
using Crpg.Module.Api;
using Crpg.Module.Api.Models;
using Crpg.Module.Common.BotShooting;
using Crpg.Module.Common.Chambers;
using Crpg.Module.Common.ChatCommands;
using Crpg.Module.Modes.Captain.Ai;
#else
using Crpg.Module.GUI;
using Crpg.Module.GUI.AmmoQuiverChange;
using Crpg.Module.GUI.Captain;
using Crpg.Module.GUI.Commander;
using Crpg.Module.GUI.VoiceCommands;
using Crpg.Module.GUI.EndOfRound;
using Crpg.Module.GUI.HudExtension;
using Crpg.Module.GUI.Scoreboard;
using TaleWorlds.MountAndBlade.Multiplayer.GauntletUI.Mission;
using TaleWorlds.MountAndBlade.Multiplayer.View.MissionViews;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
#endif
using Crpg.Module.Common;
using Crpg.Module.Common.VoiceCommands;
using Crpg.Module.Common.AmmoQuiverChange;
using Crpg.Module.Common.Commander;
using Crpg.Module.Common.FriendlyFireReport;
using Crpg.Module.Common.HotConstants;
using Crpg.Module.Common.TeamSelect;
using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Deployment;
using Crpg.Module.Modes.Captain.Shooting;
using Crpg.Module.Modes.Captain.TopDown;
using Crpg.Module.Modes.Skirmish;
using Crpg.Module.Modes.Warmup;
using Crpg.Module.Notifications;
using Crpg.Module.Rewards;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer;
using TaleWorlds.MountAndBlade.Source.Missions;

#pragma warning disable SA1202 // Public before private

namespace Crpg.Module.Modes.Battle;

[ViewCreatorModule] // Exposes methods with ViewMethod attribute.
internal class CrpgBattleGameMode : MissionBasedMultiplayerGameMode
{
    private const string BattleGameName = "cRPGBattle";
    private const string SkirmishGameName = "cRPGSkirmish";
    private const string CaptainGameName = "cRPGCaptain";
    private static CrpgConstants _constants = null!; // Static so it's accessible from the views.
    private readonly MultiplayerGameType _gameType;

    public CrpgBattleGameMode(CrpgConstants constants, MultiplayerGameType gameType)
        : base(gameType switch
        {
            MultiplayerGameType.Battle => BattleGameName,
            MultiplayerGameType.Skirmish => SkirmishGameName,
            MultiplayerGameType.Captain => CaptainGameName,
            _ => throw new ArgumentException(message: "Invalid game type", paramName: nameof(gameType)),
        })
    {
        _gameType = gameType;
        _constants = constants;
    }

#if CRPG_CLIENT
    // Used by MissionState.OpenNew that finds all methods having a ViewMethod attribute contained in class
    // having a ViewCreatorModule attribute.
    [ViewMethod(BattleGameName)]
    public static MissionView[] OpenCrpgBattle(Mission mission) => OpenCrpgBattleOrSkirmish(mission);
    [ViewMethod(SkirmishGameName)]
    public static MissionView[] OpenCrpgSkirmish(Mission mission) => OpenCrpgBattleOrSkirmish(mission);
    [ViewMethod(CaptainGameName)]
    public static MissionView[] OpenCrpgCaptain(Mission mission)
    {
        return OpenCrpgBattleOrSkirmish(mission)
            .Select(v => v switch
            {
                MissionGauntletMultiplayerOrderUIHandler => new CrpgCaptainOrderUiHandler(),
                OrderTroopPlacer => new CaptainOrderTroopPlacer(),
                _ => v,
            })
            .Append(new CaptainDeploymentView())
            .Append(new CaptainZoneMarkers())
            .Append(new CaptainFormationMarkersView())
            .Append(new CaptainFlagMarkersView())
            .Append(new CaptainTopDownView())
            .Append(new CaptainUnarmedView())
            .ToArray();
    }

    [ViewMethod("")] // All static instances in ViewCreatorModule classes are expected to have a ViewMethod attribute.
    private static MissionView[] OpenCrpgBattleOrSkirmish(Mission mission)
    {
        CrpgExperienceTable experienceTable = new(_constants);
        MissionMultiplayerGameModeBaseClient gameModeClient = mission.GetMissionBehavior<MissionMultiplayerGameModeBaseClient>();
        MissionView crpgEscapeMenu = ViewCreatorManager.CreateMissionView<CrpgMissionMultiplayerEscapeMenu>(isNetwork: false, null, "Battle", gameModeClient);

        return new[]
        {
            MultiplayerViewCreator.CreateMultiplayerFactionBanVoteUIHandler(),
            ViewCreator.CreateMissionAgentStatusUIHandler(mission),
            ViewCreator.CreateMissionMainAgentEquipmentController(mission), // Pick/drop items.
            new MissionGauntletMultiplayerOrderUIHandler(),
            new OrderTroopPlacer(null),
            crpgEscapeMenu,
            new CrpgAgentLabelView(),
            MultiplayerViewCreator.CreateMultiplayerTeamSelectUIHandler(),
            new CrpgMissionScoreboardUIHandler(false),
            new CrpgEndOfRoundUiHandler(),
            MultiplayerViewCreator.CreatePollProgressUIHandler(),
            new CommanderPollingProgressUiHandler(),
            new MissionItemContourControllerView(), // Draw contour of item on the ground when pressing ALT.
            new MissionAgentContourControllerView(),
            MultiplayerViewCreator.CreateMissionKillNotificationUIHandler(),
            new CrpgHudExtensionHandler(),
            new AmmoQuiverChangeUiHandler(),
            new CrpgVoiceCommandsUiHandler(),
            MultiplayerViewCreator.CreateMultiplayerMissionDeathCardUIHandler(),
            ViewCreator.CreateOptionsUIHandler(),
            ViewCreator.CreateMissionMainAgentEquipDropView(mission),
            ViewCreator.CreateMissionBoundaryCrossingView(),
            new MissionBoundaryWallView(),
            new SpectatorCameraView(),
            new CrpgAgentHud(experienceTable),
            // Draw flags but also player names when pressing ALT. (Native: CreateMissionFlagMarkerUIHandler)
            ViewCreatorManager.CreateMissionView<CrpgMarkerUiHandler>(isNetwork: false, null, gameModeClient),
        };
    }
#endif

    public override void StartMultiplayerGame(string scene)
    {
        // Inherits the MultiplayerGameNotificationsComponent component.
        // used to send notifications (e.g. flag captured, round won) to peer
        CrpgNotificationComponent notificationsComponent = new();
        var lobbyComponent = MissionLobbyComponent.CreateBehavior();

#if CRPG_SERVER
        ICrpgClient crpgClient = CrpgClient.Create();
        Game.Current.GetGameHandler<ChatCommandsComponent>()?.InitChatCommands(crpgClient);
        ChatBox chatBox = Game.Current.GetGameHandler<ChatBox>();

        MultiplayerRoundController roundController = new(); // starts/stops round, ends match
        CrpgCaptainDeploymentServer captainDeployment = new(_constants, roundController);
        CrpgCaptainTopDownServer captainTopDown = new(roundController);
        SpawningBehaviorBase spawningBehavior = _gameType switch
        {
            MultiplayerGameType.Battle => new CrpgBattleSpawningBehavior(_constants, roundController),
            MultiplayerGameType.Skirmish => new CrpgSkirmishSpawningBehavior(_constants, roundController),
            MultiplayerGameType.Captain => new CrpgCaptainSpawningBehavior(_constants, roundController, captainDeployment),
            _ => throw new ArgumentException(message: "Invalid game type", paramName: nameof(_gameType)),
        };
        CrpgWarmupComponent warmupComponent = new(_constants, () =>
            (new FlagDominationSpawnFrameBehavior(), spawningBehavior));
        CrpgTeamSelectServerComponent teamSelectComponent = _gameType == MultiplayerGameType.Captain
            ? new CrpgCaptainTeamSelectServer(warmupComponent, roundController)
            : new CrpgTeamSelectServerComponent(warmupComponent, roundController, _gameType);
        CrpgGameMode crpgGameMode = _gameType switch
        {
            MultiplayerGameType.Battle => CrpgGameMode.CRPGBattle,
            MultiplayerGameType.Skirmish => CrpgGameMode.CRPGSkirmish,
            MultiplayerGameType.Captain => CrpgGameMode.CRPGCaptain,
            _ => CrpgGameMode.CRPGUnknownGameMode,
        };
        CrpgRewardServer rewardServer = new(
            crpgClient,
            _constants,
            warmupComponent,
            enableTeamHitCompensations: true,
            enableRating: true,
            gameMode: crpgGameMode,
            goldMultiplier: _gameType == MultiplayerGameType.Captain ? _constants.CaptainGoldMultiplier : 1f);
#else
        CrpgWarmupComponent warmupComponent = new(_constants, null);
        CrpgTeamSelectClientComponent teamSelectComponent = new();
        CrpgCaptainDeploymentClient captainDeployment = new();
        CrpgCaptainTopDownClient captainTopDown = new();
#endif
        CrpgBattleClient battleClient = _gameType == MultiplayerGameType.Captain
            ? new CrpgCaptainClient(_constants)
            : new CrpgBattleClient(_gameType);
#if CRPG_SERVER
        CrpgBattleServer battleServer = battleClient is CrpgCaptainClient captainClient
            ? new CrpgCaptainServer(captainClient, rewardServer, _constants)
            : new CrpgBattleServer(battleClient, _gameType, rewardServer);
#endif

        // Nobody drowns in captain mode, because bots walk into deep water by themselves.
        MissionBehavior[] gameTypeBehaviors = _gameType == MultiplayerGameType.Captain
#if CRPG_SERVER
            ? new MissionBehavior[] { captainDeployment, captainTopDown, new CrpgCaptainShootingServer(_constants), new CrpgCaptainSwimmingServer() }
            : new MissionBehavior[] { new DrowningBehavior(), new BotShootingServer(_constants) };
#else
            ? new MissionBehavior[] { captainDeployment, captainTopDown }
            : Array.Empty<MissionBehavior>();
#endif

        MissionState.OpenNew(
            Name,
            new MissionInitializerRecord(scene),
            _ =>
                new MissionBehavior[]
                {
                    lobbyComponent,
#if CRPG_CLIENT
                    new CrpgUserManagerClient(), // Needs to be loaded before the Client mission part.
                    new MultiplayerMissionAgentVisualSpawnComponent(), // expose method to spawn an agent
                    new CrpgCommanderBehaviorClient(),
                    new AmmoQuiverChangeBehaviorClient(),
                    new FriendlyFireReportClientBehavior(), // Ctrl+M to report friendly fire
#endif
                    battleClient,
                    new MultiplayerTimerComponent(), // round timer
                    new MissionLobbyEquipmentNetworkComponent(), // logic to change troop or perks
                    teamSelectComponent,
                    new MissionHardBorderPlacer(),
                    new MissionBoundaryPlacer(), // set walkable boundaries
                    new AgentVictoryLogic(), // AI cheering when winning round
                    new MissionBoundaryCrossingHandler(), // kills agent out of mission boundaries
                    new MultiplayerPollComponent(), // poll logic to kick player, ban player, change game
                    new CrpgCommanderPollComponent(),
                    new AmmoQuiverChangeComponent(),
                    new MissionOptionsComponent(),
                    new CrpgScoreboardComponent(_gameType switch
                            {
                                    MultiplayerGameType.Battle => new CrpgBattleScoreboardData(),
                                    MultiplayerGameType.Skirmish => new CrpgSkirmishScoreboardData(),
                                    MultiplayerGameType.Captain => new CrpgBattleScoreboardData(),
                                    _ => throw new ArgumentException(message: "Invalid game type", paramName: nameof(_gameType)),
                            }),
                    new MissionAgentPanicHandler(),
                    new EquipmentControllerLeaveLogic(),
                    new MultiplayerPreloadHelper(),
                    warmupComponent,
                    notificationsComponent,
                    new WelcomeMessageBehavior(warmupComponent),

#if CRPG_SERVER
                    new CrpgVoiceCommandsBehaviorServer(),
                    roundController,
                    battleServer,
                    rewardServer,
                    // SpawnFrameBehaviour: where to spawn, SpawningBehaviour: when to spawn
                    new SpawnComponent(new BattleSpawnFrameBehavior(), spawningBehavior),
                    new AgentHumanAILogic(), // bot intelligence
                    new MultiplayerAdminComponent(), // admin UI to kick player or restart game
                    new CrpgUserManagerServer(crpgClient, _constants, crpgGameMode),
                    new KickInactiveBehavior(inactiveTimeLimit: _gameType == MultiplayerGameType.Captain ? 120 : 30, warmupComponent, teamSelectComponent),
                    new CrpgActivityLogsBehavior(warmupComponent, chatBox, crpgClient),
                    new CrpgGameEventTrackingBehavior(warmupComponent, crpgClient, crpgGameMode),
                    new CrpgChamberBehaviorServer(),
                    new ServerMetricsBehavior(),
                    new NotAllPlayersReadyComponent(),
                    new PopulationBasedEntityVisibilityBehavior(lobbyComponent),
                    new BreakableWeaponsBehaviorServer(),
                    new CrpgCustomTeamBannersAndNamesServer(roundController),
                    new CrpgCommanderBehaviorServer(),
                    new FriendlyFireReportServerBehavior(), // Ctrl+M to report friendly fire
#else
                    new MultiplayerRoundComponent(),
                    new MultiplayerAchievementComponent(),
                    MissionMatchHistoryComponent.CreateIfConditionsAreMet(),
                    new MissionRecentPlayersComponent(),
                    new CrpgRewardClient(),
                    new HotConstantsClient(),
                    new BreakableWeaponsBehaviorClient(),
                    new CrpgCustomTeamBannersAndNamesClient(),
#endif
                }.Concat(gameTypeBehaviors));
    }
}
