using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>
/// The clients only know the duration of the preparation from a game option, which doesn't allow more than a minute and doesn't
/// change when the round starts early.
/// </summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainDeploymentTimer : GameNetworkMessage
{
    public float StartTime { get; set; }
    public float Duration { get; set; }

    protected override void OnWrite()
    {
        WriteFloatToPacket(StartTime, CompressionInfo.Float.FullPrecision);
        WriteFloatToPacket(Duration, CompressionInfo.Float.FullPrecision);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        StartTime = ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid);
        Duration = ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Update captain deployment timer";
}
