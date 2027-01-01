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

    /// <summary>After that many seconds without being ready, the button draws the attention of the captain.</summary>
    private const float PulseDelay = 30f;
    private const string OrderKeysCategory = "MissionOrderHotkeyCategory";

    /// <summary>The game key that selects the first formation. The ones of the 7 others follow.</summary>
    private const int FirstFormationKeyId = 79;

    private readonly Action _toggleReady;
    private bool _isActive;
    private bool _isReady;
    private bool _isPulsing;
    private bool _isTimeLow;
    private string _title = string.Empty;
    private string _help = string.Empty;
    private string _readyText = string.Empty;
    private string _readyCountText = string.Empty;
    private float _timeNotReady;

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

    /// <summary>Whether the others wait for the captain, or the captain may not have noticed the button.</summary>
    [DataSourceProperty]
    public bool IsPulsing
    {
        get => _isPulsing;
        set => SetField(ref _isPulsing, value, nameof(IsPulsing));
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

    [DataSourceProperty]
    public string ReadyCountText
    {
        get => _readyCountText;
        set => SetField(ref _readyCountText, value, nameof(ReadyCountText));
    }

    public sealed override void RefreshValues()
    {
        base.RefreshValues();
        TextObject help = new("{=W8xOeUBH}Select a formation by clicking on a soldier or with its key ({KEYS}), then drag on the ground to place it. Hold the right mouse button to turn the camera.");
        help.SetTextVariable("KEYS", string.Join(" ", Enumerable.Range(FirstFormationKeyId, 8)
            .Select(id => Game.Current.GameTextManager.GetHotKeyGameText(OrderKeysCategory, id).ToString())));
        Help = help.ToString();
    }

    public void Open()
    {
        RefreshValues(); // The player may have changed their keys.
        _timeNotReady = 0f;
        IsActive = true;
    }

    public void Close() => IsActive = false;

    public void Update(CrpgCaptainDeploymentClient deployment, float dt)
    {
        int remainingTime = MathF.Max(MathF.Ceiling(deployment.RemainingTime), 0);
        TextObject title = new("{=80yneKQy}Place your formations - {TIME}");
        title.SetTextVariable("TIME", $"{remainingTime / 60}:{remainingTime % 60:00}");
        Title = title.ToString();
        IsTimeLow = remainingTime <= LowRemainingTime;

        IsReady = deployment.IsReady;
        _timeNotReady = IsReady ? 0f : _timeNotReady + dt;
        IsPulsing = !IsReady && (deployment.ReadyCount > 0 || _timeNotReady >= PulseDelay);
        ReadyText = (IsReady ? new TextObject("{=7sILkmlL}Ready") : new TextObject("{=07xApKHw}Click when ready")).ToString();
        ReadyCountText = GetReadyCountText(deployment).ToString();
    }

    public void ExecuteToggleReady() => _toggleReady();

    private static TextObject GetReadyCountText(CrpgCaptainDeploymentClient deployment)
    {
        if (deployment.ReadyCount >= deployment.RequiredReadyCount)
        {
            // From then on, nobody can stop it.
            return new TextObject("{=n4SViTVd}The round is starting");
        }

        TextObject text = deployment.IsReady
            ? new TextObject("{=mLADPDnA}{READY} ready, {REQUIRED} needed to start - click to cancel")
            : new TextObject("{=CfSeS3LQ}{READY} ready, {REQUIRED} needed to start");
        text.SetTextVariable("READY", deployment.ReadyCount);
        text.SetTextVariable("REQUIRED", deployment.RequiredReadyCount);
        return text;
    }
}
