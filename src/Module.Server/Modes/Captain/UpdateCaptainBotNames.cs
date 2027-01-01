using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Tells the players what the bots of a captain are called. The game names them after their character, which is the same for the
/// bots of all captains. Has to be sent before <see cref="NetworkMessages.FromServer.SetAgentOwningMissionPeer"/>, which is when
/// clients name a bot.
/// </summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainBotNames : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer NumberCompressionInfo = new(0, 4);
    private static readonly CompressionInfo.Integer TroopTypeCompressionInfo = new(0, 4);

    public NetworkCommunicator? Captain { get; set; }

    /// <summary>
    /// Position of the formation in the order bar, from 1, and name of its bots. Without a name, they are called after their type
    /// in the language of each player.
    /// </summary>
    public IList<(int formationNumber, string name, CaptainTroopType troopType)> Names { get; set; } =
        Array.Empty<(int formationNumber, string name, CaptainTroopType troopType)>();

    protected override void OnWrite()
    {
        WriteNetworkPeerReferenceToPacket(Captain);
        WriteIntToPacket(Names.Count, NumberCompressionInfo);
        foreach (var (formationNumber, name, troopType) in Names)
        {
            WriteIntToPacket(formationNumber, NumberCompressionInfo);
            WriteStringToPacket(name);
            WriteIntToPacket((int)troopType, TroopTypeCompressionInfo);
        }
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        Captain = ReadNetworkPeerReferenceFromPacket(ref bufferReadValid);
        int count = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
        List<(int formationNumber, string name, CaptainTroopType troopType)> names = new(count);
        for (int i = 0; i < count; i += 1)
        {
            int formationNumber = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
            string name = ReadStringFromPacket(ref bufferReadValid);
            names.Add((formationNumber, name, (CaptainTroopType)ReadIntFromPacket(TroopTypeCompressionInfo, ref bufferReadValid)));
        }

        Names = names;
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Update captain bot names";
}
