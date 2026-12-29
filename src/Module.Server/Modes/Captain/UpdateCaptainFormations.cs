using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain;

/// <summary>Tells a captain which formations of their team are theirs. The game only knows one formation per player.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainFormations : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer NumberCompressionInfo = new(0, 4);

    /// <summary>Index of the formation the captain is in.</summary>
    public int ControlledFormationIndex { get; set; }

    /// <summary>Position in the order bar, from 1, and index in the team of each formation.</summary>
    public IList<(int number, int formationIndex)> Formations { get; set; } = Array.Empty<(int number, int formationIndex)>();

    protected override void OnWrite()
    {
        WriteIntToPacket(ControlledFormationIndex, CompressionMission.FormationClassCompressionInfo);
        WriteIntToPacket(Formations.Count, NumberCompressionInfo);
        foreach (var (number, formationIndex) in Formations)
        {
            WriteIntToPacket(number, NumberCompressionInfo);
            WriteIntToPacket(formationIndex, CompressionMission.FormationClassCompressionInfo);
        }
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        ControlledFormationIndex = ReadIntFromPacket(CompressionMission.FormationClassCompressionInfo, ref bufferReadValid);
        int count = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
        List<(int number, int formationIndex)> formations = new(count);
        for (int i = 0; i < count; i += 1)
        {
            int number = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
            formations.Add((number, ReadIntFromPacket(CompressionMission.FormationClassCompressionInfo, ref bufferReadValid)));
        }

        Formations = formations;
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Formations;

    protected override string OnGetLogFormat() => "Update captain formations";
}
