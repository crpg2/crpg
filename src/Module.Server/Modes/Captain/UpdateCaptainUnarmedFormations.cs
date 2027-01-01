using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain;

/// <summary>Tells a captain which of their formations keep them in spectator because they have no usable weapon.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainUnarmedFormations : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer NumberCompressionInfo = new(0, 4);

    /// <summary>
    /// Positions in the order bar, from 1. Only 0 for a captain who made no formation and whose character is unarmed. Empty once
    /// they can play.
    /// </summary>
    public IList<int> FormationNumbers { get; set; } = Array.Empty<int>();

    protected override void OnWrite()
    {
        WriteIntToPacket(FormationNumbers.Count, NumberCompressionInfo);
        foreach (int number in FormationNumbers)
        {
            WriteIntToPacket(number, NumberCompressionInfo);
        }
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        int count = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
        List<int> numbers = new(count);
        for (int i = 0; i < count; i += 1)
        {
            numbers.Add(ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid));
        }

        FormationNumbers = numbers;
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Update captain unarmed formations";
}
