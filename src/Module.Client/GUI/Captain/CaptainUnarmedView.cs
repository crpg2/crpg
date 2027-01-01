using Crpg.Module.Modes.Captain;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace Crpg.Module.GUI.Captain;

/// <summary>Red message at the top of the screen as long as an unarmed formation keeps the captain in spectator.</summary>
internal class CaptainUnarmedView : MissionView
{
    private CrpgCaptainClient? _captainClient;
    private CaptainUnarmedVm? _dataSource;
    private GauntletLayer? _gauntletLayer;
    private IList<int>? _shownFormationNumbers;

    public CaptainUnarmedView()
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
        _dataSource = new CaptainUnarmedVm();
        _gauntletLayer = new GauntletLayer("CaptainUnarmed", ViewOrderPriority);
        _gauntletLayer.LoadMovie("CaptainUnarmed", _dataSource);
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
        if (_captainClient != null && _shownFormationNumbers != _captainClient.UnarmedFormationNumbers)
        {
            _shownFormationNumbers = _captainClient.UnarmedFormationNumbers;
            _dataSource!.Show(_shownFormationNumbers);
        }
    }
}
