using Crpg.Module.Modes.Captain;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// Always shows captains where the flag is, in commander view too. Seen from above, also shows where it can come up, so that they
/// can plan for it.
/// </summary>
internal class CaptainFlagMarkersView : MissionView
{
    private CaptainFlagMarkersVm? _dataSource;
    private GauntletLayer? _gauntletLayer;

    public CaptainFlagMarkersView()
    {
        ViewOrderPriority = 1; // Behind the order menu.
    }

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        _dataSource = new CaptainFlagMarkersVm(Mission.GetMissionBehavior<CrpgCaptainClient>());
        _gauntletLayer = new GauntletLayer("CaptainFlagMarkers", ViewOrderPriority);
        _gauntletLayer.LoadMovie("CaptainFlagMarkers", _dataSource);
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
        if (BannerlordConfig.HideBattleUI)
        {
            _dataSource!.Hide();
        }
        else
        {
            _dataSource!.Update(MissionScreen.CombatCamera, showPossibleFlags: Mission.Mode == MissionMode.Deployment);
        }
    }
}
