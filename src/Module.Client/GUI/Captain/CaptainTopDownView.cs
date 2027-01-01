using Crpg.Module.Common.KeyBinder;
using Crpg.Module.Common.KeyBinder.Models;
using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.TopDown;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// Key that shows the battle from above to a captain, called commander view in the game, with buttons above the characters they
/// can play and on the cards of their formations, where they also choose from how far their archers shoot.
/// </summary>
internal class CaptainTopDownView : MissionView, IUseKeyBinder
{
    private const string ViewKeyId = "key_captain_top_down_view";
    private const float CameraReportInterval = 5f;
    private static readonly string KeyCategoryId = KeyBinder.Categories.CrpgGeneral.CategoryId;

    private CrpgCaptainTopDownClient? _topDown;
    private CaptainTopDownVm? _dataSource;
    private GauntletLayer? _gauntletLayer;
    private GameKey? _viewKey;

    /// <summary>How the captain was looking from above the last time.</summary>
    private (float bearing, float elevation, float height)? _lastView;

    private MatrixFrame? _reportedCamera;
    private float _nextCameraReportTime;

    public CaptainTopDownView()
    {
        ViewOrderPriority = 20; // In front of the order menu.
    }

    BindedKeyCategory IUseKeyBinder.BindedKeys => new()
    {
        CategoryId = KeyCategoryId,
        Category = KeyBinder.Categories.CrpgGeneral.CategoryName,
        Keys = new List<BindedKey>
        {
            new()
            {
                Id = ViewKeyId,
                Name = "{=DrvjUzct}Captain: commander view",
                Description = "{=SPeWkaTQ}See the battle from above in captain mode to command your formations, and go back to your character",
                DefaultInputKey = InputKey.B,
            },
        },
    };

    public override void EarlyStart()
    {
        base.EarlyStart();
        _viewKey = HotKeyManager.GetCategory(KeyCategoryId).RegisteredGameKeys.Find(k => k != null && k.StringId == ViewKeyId);
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _topDown = Mission.GetMissionBehavior<CrpgCaptainTopDownClient>();
    }

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        _dataSource = new CaptainTopDownVm(
            Mission.GetMissionBehavior<CrpgCaptainClient>().ShootingDistances,
            agent => _topDown?.Play(agent),
            (formationNumber, distance) => _topDown?.SetShootingDistance(formationNumber, distance));
        _gauntletLayer = new GauntletLayer("CaptainTopDown", ViewOrderPriority);
        _gauntletLayer.LoadMovie("CaptainTopDown", _dataSource);
        MissionScreen.AddLayer(_gauntletLayer);
    }

    public override void OnMissionScreenFinalize()
    {
        MissionScreen.RemoveLayer(_gauntletLayer);
        _dataSource!.OnFinalize();
        base.OnMissionScreenFinalize();
    }

    public override void OnMissionModeChange(MissionMode oldMissionMode, bool atStart)
    {
        base.OnMissionModeChange(oldMissionMode, atStart);
        KeepCameraFromKiller();
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
        KeepCameraFromKiller();
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        if (_topDown == null)
        {
            return;
        }

        // The input of the view, unlike the global one, ignores what is typed in the chat.
        if (_viewKey != null && (Input.IsKeyPressed(_viewKey.KeyboardKey.InputKey) || Input.IsKeyPressed(_viewKey.ControllerKey.InputKey)))
        {
            _topDown.Toggle();
        }

        if (_dataSource!.IsActive != _topDown.IsOpen)
        {
            if (_topDown.IsOpen)
            {
                _dataSource.Open(_topDown, _viewKey);
                _reportedCamera = null;
                _nextCameraReportTime = Mission.CurrentTime + CameraReportInterval;

                // Without showing the cursor: the order menu does it, and hides it while the player turns the camera.
                _gauntletLayer!.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Mouse);
                Vec2 position = MissionScreen.CombatCamera.Position.AsVec2;
                if (_lastView == null)
                {
                    CaptainCamera.LookDownAt(MissionScreen, position, Vec2.FromRotation(MissionScreen.CameraBearing));
                }
                else
                {
                    // Not where their character looks, so that the map doesn't turn each time they come back to command.
                    CaptainCamera.LookAt(MissionScreen, position, _lastView.Value);
                }
            }
            else
            {
                _dataSource.Close();
                _gauntletLayer!.InputRestrictions.ResetInputRestrictions();
            }
        }

        // Also during the deployment, to start the round like they left it.
        if (Mission.Mode == MissionMode.Deployment)
        {
            _lastView = CaptainCamera.GetView(MissionScreen);
        }

        if (_topDown.IsOpen)
        {
            ReportCameraMoves();
            // The character they get by default when theirs dies isn't shown as played, because they still have to click on it.
            Agent? playedAgent = _topDown.MustChooseCharacter ? null : GameNetwork.MyPeer.ControlledAgent;
            _dataSource.Update(_topDown, playedAgent, MissionScreen.CombatCamera, !TaleWorlds.InputSystem.Input.IsGamepadActive);
        }

        bool isHintVisible = _viewKey != null && _topDown.CanOpen && !BannerlordConfig.HideBattleUI;
        if (!isHintVisible)
        {
            _dataSource.IsHintVisible = false;
        }
        else if (!_dataSource.IsHintVisible)
        {
            _dataSource.ShowHint(_viewKey!);
        }
    }

    /// <summary>When the character of a player dies, the game moves the camera of this view to their killer.</summary>
    private void KeepCameraFromKiller()
    {
        if (_topDown is { IsOpen: true })
        {
            MissionScreen.SetAgentToFollow(null);
        }
    }

    /// <summary>The server doesn't see the camera, and would take a captain who only watches the battle for an inactive player.</summary>
    private void ReportCameraMoves()
    {
        if (Mission.CurrentTime < _nextCameraReportTime)
        {
            return;
        }

        _nextCameraReportTime = Mission.CurrentTime + CameraReportInterval;
        MatrixFrame camera = MissionScreen.CombatCamera.Frame;
        if (_reportedCamera != null && !_reportedCamera.Value.NearlyEquals(camera, 0.01f))
        {
            _topDown!.ReportActivity();
        }

        _reportedCamera = camera;
    }
}
