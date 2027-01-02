using Crpg.Module.Modes.Captain;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace Crpg.Module.GUI.Captain;

/// <summary>Red message at the top of the screen as long as a formation keeps the captain in spectator.</summary>
internal class CaptainUnfitView : MissionView
{
    private CrpgCaptainClient? _captainClient;
    private CaptainUnfitVm? _dataSource;
    private GauntletLayer? _gauntletLayer;
    private CaptainUnfitFormations? _shownFormations;

    public CaptainUnfitView()
    {
        ViewOrderPriority = 23; // In front of the team selection.
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _captainClient = Mission.GetMissionBehavior<CrpgCaptainClient>();
    }

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        _dataSource = new CaptainUnfitVm();
        _gauntletLayer = new GauntletLayer("CaptainUnfit", ViewOrderPriority);
        _gauntletLayer.LoadMovie("CaptainUnfit", _dataSource);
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
        if (_captainClient != null && _shownFormations != _captainClient.UnfitFormations)
        {
            _shownFormations = _captainClient.UnfitFormations;
            _dataSource!.Show(_shownFormations);
        }
    }
}
