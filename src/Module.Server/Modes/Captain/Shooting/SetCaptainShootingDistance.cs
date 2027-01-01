using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.Shooting;

/// <summary>Sent by a captain who chose from how far one of their formations shoots.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
internal sealed class SetCaptainShootingDistance : GameNetworkMessage
{
    /// <summary>Archers shoot when they are likely to hit, like in the other modes.</summary>
    public const int AutomaticDistance = 0;

    private static readonly CompressionInfo.Integer NumberCompressionInfo = new(0, 4);
    private static readonly CompressionInfo.Integer DistanceCompressionInfo = new(0, 10);

    /// <summary>Position in the order bar, from 1.</summary>
    public int FormationNumber { get; set; }

    /// <summary>In meters, or <see cref="AutomaticDistance"/>.</summary>
    public int Distance { get; set; }

    protected override void OnWrite()
    {
        WriteIntToPacket(FormationNumber, NumberCompressionInfo);
        WriteIntToPacket(Distance, DistanceCompressionInfo);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        FormationNumber = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
        Distance = ReadIntFromPacket(DistanceCompressionInfo, ref bufferReadValid);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => $"Set shooting distance of captain formation {FormationNumber} to {Distance}";
}
