using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>Sent by a captain who wants to see the battle from above, or to go back to their character.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
internal sealed class SetCaptainTopDownView : GameNetworkMessage
{
    public bool IsOpen { get; set; }

    protected override void OnWrite()
    {
        WriteBoolToPacket(IsOpen);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        IsOpen = ReadBoolFromPacket(ref bufferReadValid);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Set captain top-down view";
}
