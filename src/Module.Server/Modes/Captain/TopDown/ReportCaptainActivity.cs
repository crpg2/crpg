using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>Sent from time to time by a captain who moves the camera of the top-down view, so that they don't pass for inactive.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
internal sealed class ReportCaptainActivity : GameNetworkMessage
{
    protected override void OnWrite()
    {
    }

    protected override bool OnRead() => true;

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Report captain activity";
}
