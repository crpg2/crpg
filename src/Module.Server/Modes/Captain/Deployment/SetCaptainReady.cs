using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>Sent by a captain who is done placing their formations, or who isn't anymore.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
internal sealed class SetCaptainReady : GameNetworkMessage
{
    public bool IsReady { get; set; }

    protected override void OnWrite()
    {
        WriteBoolToPacket(IsReady);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        IsReady = ReadBoolFromPacket(ref bufferReadValid);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Set captain ready";
}
