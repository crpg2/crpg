using Crpg.Module.Modes.Captain.Deployment;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// While captains place their formations, shows who leads the other ones of the team. It has its own layer, because the one of
/// <see cref="CaptainDeploymentView"/> takes the clicks, and formations can be placed under a name.
/// </summary>
internal class CaptainFormationMarkersView : MissionView
{
    private readonly CaptainFormationMarkersVm _dataSource = new();
    private CrpgCaptainDeploymentClient? _deployment;
    private GauntletLayer? _gauntletLayer;

    public CaptainFormationMarkersView()
    {
        ViewOrderPriority = 1; // Behind the order menu.
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _deployment = Mission.GetMissionBehavior<CrpgCaptainDeploymentClient>();
    }

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        _gauntletLayer = new GauntletLayer("CaptainFormationMarkers", ViewOrderPriority);
        _gauntletLayer.LoadMovie("CaptainFormationMarkers", _dataSource);
        MissionScreen.AddLayer(_gauntletLayer);
    }

    public override void OnMissionScreenFinalize()
    {
        MissionScreen.RemoveLayer(_gauntletLayer);
        _dataSource.OnFinalize();
        base.OnMissionScreenFinalize();
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        if (_deployment is { IsActive: true })
        {
            _dataSource.Update(Mission.PlayerTeam, MissionScreen.CombatCamera);
        }
        else if (_dataSource.Markers.Count != 0)
        {
            _dataSource.Clear();
        }
    }
}
