using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Deployment;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace Crpg.Module.GUI.Captain;

/// <summary>Shows the formations of the captain from above when they can place them, with the time left and a ready button.</summary>
internal class CaptainDeploymentView : MissionView
{
    private CrpgCaptainClient? _captainClient;
    private CrpgCaptainDeploymentClient? _deployment;
    private CaptainDeploymentVm? _dataSource;
    private GauntletLayer? _gauntletLayer;

    public CaptainDeploymentView()
    {
        ViewOrderPriority = 20; // In front of the order menu.
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _captainClient = Mission.GetMissionBehavior<CrpgCaptainClient>();
        _deployment = Mission.GetMissionBehavior<CrpgCaptainDeploymentClient>();
    }

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        _dataSource = new CaptainDeploymentVm(() => _deployment?.SetReady(!_deployment.IsReady));
        _gauntletLayer = new GauntletLayer("CaptainDeployment", ViewOrderPriority);
        _gauntletLayer.LoadMovie("CaptainDeployment", _dataSource);
        MissionScreen.AddLayer(_gauntletLayer);
    }

    public override void OnMissionScreenFinalize()
    {
        MissionScreen.RemoveLayer(_gauntletLayer);
        _dataSource!.OnFinalize();
        base.OnMissionScreenFinalize();
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        CaptainDeploymentZone? zone = _deployment?.Zone;
        if (_dataSource!.IsActive != (zone != null))
        {
            _dataSource.IsActive = zone != null;
            if (zone != null)
            {
                _dataSource.RefreshValues(); // The player may have changed their keys.
                _gauntletLayer!.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
                PlaceCamera(zone);
            }
            else
            {
                _gauntletLayer!.InputRestrictions.ResetInputRestrictions();
            }
        }

        if (zone != null)
        {
            _dataSource.Update(_deployment!);
        }
    }

    /// <summary>Behind the formations of the captain, looking down at them with the enemy at the top of the screen.</summary>
    private void PlaceCamera(CaptainDeploymentZone zone)
    {
        Formation[] formations = _captainClient!.FormationIndexesByNumber.Values
            .Select(i => Mission.PlayerTeam.GetFormation((FormationClass)i))
            .Where(f => f.CountOfUnits != 0)
            .ToArray();
        Vec2 target = formations.Length == 0
            ? zone.Center
            : new Vec2(formations.Average(f => f.OrderPosition.x), formations.Average(f => f.OrderPosition.y));
        CaptainCamera.LookDownAt(MissionScreen, target, zone.Direction);
    }
}
