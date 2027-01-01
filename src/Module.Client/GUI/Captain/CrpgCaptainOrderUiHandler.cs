using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Deployment;
using Crpg.Module.Modes.Captain.TopDown;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer.GauntletUI.Mission;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// The order menu of the game, that stays open with a cursor while the captain places their formations, or sees the battle from
/// above. Clicking on a soldier selects their formation, with Ctrl to add it to the selection.
/// </summary>
internal class CrpgCaptainOrderUiHandler : MissionGauntletMultiplayerOrderUIHandler
{
    private const float OpenMenuInterval = 0.5f;
    private const float SoldierClickRadius = 0.3f;

    private CrpgCaptainClient? _captainClient;
    private CrpgCaptainDeploymentClient? _deployment;
    private CrpgCaptainTopDownClient? _topDown;
    private bool _isDeploymentMenuUsed;
    private bool _isSelectingWithMouse;
    private float _timeUntilNextOpening;

    public override bool IsDeployment => _deployment is { IsActive: true } || _topDown is { IsOpen: true };

    public override void AfterStart()
    {
        base.AfterStart();
        _captainClient = Mission.GetMissionBehavior<CrpgCaptainClient>();
        _deployment = Mission.GetMissionBehavior<CrpgCaptainDeploymentClient>();
        _topDown = Mission.GetMissionBehavior<CrpgCaptainTopDownClient>();
    }

    public override void OnMissionScreenTick(float dt)
    {
        if (_dataSource != null)
        {
            if (IsDeployment)
            {
                KeepMenuOpen(dt);
                SelectClickedFormation();
            }
            else if (_isDeploymentMenuUsed)
            {
                CloseMenu();
            }
        }

        base.OnMissionScreenTick(dt);
    }

    public override bool OnEscape()
    {
        // The menu can't be closed, so without this the escape menu couldn't be opened.
        return (!IsDeployment || _dataSource?.SelectedOrderSet != null) && base.OnEscape();
    }

    private void KeepMenuOpen(float dt)
    {
        _isDeploymentMenuUsed = true;

        // The menu closes after each order, unless the player is holding its key.
        _dataSource.IsHolding = true;

        // It can't be opened until the captain has bots, and each try sends a message to the server.
        _timeUntilNextOpening -= dt;
        if (!_dataSource.IsToggleOrderShown && Agent.Main != null && _timeUntilNextOpening <= 0f)
        {
            _timeUntilNextOpening = OpenMenuInterval;
            _dataSource.OpenToggleOrder(fromHold: false, displayMessage: false);
        }

        // Selecting a formation closes the menu and opens it again, which hides the cursor.
        _gauntletLayer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
    }

    private void CloseMenu()
    {
        _isDeploymentMenuUsed = false;
        _isSelectingWithMouse = false;
        _timeUntilNextOpening = 0f;
        _dataSource.IsHolding = false;
        _dataSource.TryCloseToggleOrder();
        _gauntletLayer.InputRestrictions.ResetInputRestrictions();
    }

    private void SelectClickedFormation()
    {
        if (_isSelectingWithMouse && !Input.IsKeyDown(InputKey.LeftMouseButton))
        {
            _isSelectingWithMouse = false;
            _orderTroopPlacer.SuspendTroopPlacer = false;
        }

        if (!_dataSource.IsToggleOrderShown || !Input.IsKeyPressed(InputKey.LeftMouseButton))
        {
            return;
        }

        MissionScreen.ScreenPointToWorldRay(Input.GetMousePositionRanged(), out Vec3 rayBegin, out Vec3 rayEnd);
        Agent? agent = Mission.RayCastForClosestAgent(rayBegin, rayEnd, -1, SoldierClickRadius, out _);
        Formation? formation = agent?.Formation ?? agent?.RiderAgent?.Formation;
        if (formation == null || formation.Team != Mission.PlayerTeam)
        {
            return;
        }

        // Otherwise the player is dragging the formation from where it is.
        bool isAddingToSelection = Input.IsKeyDown(InputKey.LeftControl);
        if (!isAddingToSelection && _dataSource.OrderController.SelectedFormations.Contains(formation))
        {
            return;
        }

        foreach (var numberAndIndex in _captainClient!.FormationIndexesByNumber)
        {
            if (numberAndIndex.Value == formation.Index)
            {
                _dataSource.OnTroopFormationSelected(numberAndIndex.Key - 1);
                _isSelectingWithMouse = true;
                _orderTroopPlacer.SuspendTroopPlacer = true; // So that the click doesn't also move the formation.
                return;
            }
        }
    }
}
