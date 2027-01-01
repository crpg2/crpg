using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>Tells a captain who just spawned that they can place their formations, and where.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class StartCaptainDeployment : GameNetworkMessage
{
    public CaptainDeploymentZone Zone { get; set; } = null!;

    protected override void OnWrite()
    {
        WriteVec2ToPacket(Zone.Center, CompressionInfo.Float.FullPrecision);
        WriteVec2ToPacket(Zone.Direction, CompressionInfo.Float.FullPrecision);
        WriteFloatToPacket(Zone.Width, CompressionInfo.Float.FullPrecision);
        WriteFloatToPacket(Zone.Depth, CompressionInfo.Float.FullPrecision);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        Zone = new CaptainDeploymentZone(
            ReadVec2FromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid),
            ReadVec2FromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid),
            ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid),
            ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid));
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Formations;

    protected override string OnGetLogFormat() => "Start captain deployment";
}
