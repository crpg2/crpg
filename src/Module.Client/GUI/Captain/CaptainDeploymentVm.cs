using Crpg.Module.Modes.Captain.Deployment;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.GUI.Captain;

internal class CaptainDeploymentVm : ViewModel
{
    private const int LowRemainingTime = 5;
    private const string OrderKeysCategory = "MissionOrderHotkeyCategory";

    /// <summary>The game key that selects the first formation. The ones of the 7 others follow.</summary>
    private const int FirstFormationKeyId = 79;

    private readonly Action _toggleReady;
    private bool _isActive;
    private bool _isReady;
    private bool _isTimeLow;
    private string _title = string.Empty;
    private string _help = string.Empty;
    private string _readyText = string.Empty;

    public CaptainDeploymentVm(Action toggleReady)
    {
        _toggleReady = toggleReady;
        RefreshValues();
    }

    [DataSourceProperty]
    public bool IsActive
    {
        get => _isActive;
        set => SetField(ref _isActive, value, nameof(IsActive));
    }

    [DataSourceProperty]
    public bool IsReady
    {
        get => _isReady;
        set => SetField(ref _isReady, value, nameof(IsReady));
    }

    [DataSourceProperty]
    public bool IsTimeLow
    {
        get => _isTimeLow;
        set => SetField(ref _isTimeLow, value, nameof(IsTimeLow));
    }

    [DataSourceProperty]
    public string Title
    {
        get => _title;
        set => SetField(ref _title, value, nameof(Title));
    }

    [DataSourceProperty]
    public string Help
    {
        get => _help;
        set => SetField(ref _help, value, nameof(Help));
    }

    [DataSourceProperty]
    public string ReadyText
    {
        get => _readyText;
        set => SetField(ref _readyText, value, nameof(ReadyText));
    }

    public sealed override void RefreshValues()
    {
        base.RefreshValues();
        TextObject help = new("{=W8xOeUBH}Select a formation by clicking on a soldier or with its key ({KEYS}), then drag on the ground to place it. Hold the right mouse button to turn the camera.");
        help.SetTextVariable("KEYS", string.Join(" ", Enumerable.Range(FirstFormationKeyId, 8)
            .Select(id => Game.Current.GameTextManager.GetHotKeyGameText(OrderKeysCategory, id).ToString())));
        Help = help.ToString();
    }

    public void Update(CrpgCaptainDeploymentClient deployment)
    {
        int remainingTime = MathF.Max(MathF.Ceiling(deployment.RemainingTime), 0);
        TextObject title = new("{=80yneKQy}Place your formations - {TIME}");
        title.SetTextVariable("TIME", $"{remainingTime / 60}:{remainingTime % 60:00}");
        Title = title.ToString();
        IsTimeLow = remainingTime <= LowRemainingTime;

        TextObject readyText = new("{=jUJ1rMRS}Ready ({READY}/{REQUIRED})");
        readyText.SetTextVariable("READY", deployment.ReadyCount);
        readyText.SetTextVariable("REQUIRED", deployment.RequiredReadyCount);
        ReadyText = readyText.ToString();
        IsReady = deployment.IsReady;
    }

    public void ExecuteToggleReady() => _toggleReady();
}
