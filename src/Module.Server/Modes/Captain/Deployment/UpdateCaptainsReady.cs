using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>How many captains are ready, and how many have to be for the round to start early.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainsReady : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer CountCompressionInfo = new(0, 10);

    public int ReadyCount { get; set; }
    public int RequiredCount { get; set; }

    protected override void OnWrite()
    {
        WriteIntToPacket(ReadyCount, CountCompressionInfo);
        WriteIntToPacket(RequiredCount, CountCompressionInfo);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        ReadyCount = ReadIntFromPacket(CountCompressionInfo, ref bufferReadValid);
        RequiredCount = ReadIntFromPacket(CountCompressionInfo, ref bufferReadValid);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Update captains ready";
}
