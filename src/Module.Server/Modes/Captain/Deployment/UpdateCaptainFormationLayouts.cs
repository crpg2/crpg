using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>Tells a captain where the server placed their formations, when they spawn and after their orders.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainFormationLayouts : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer CountCompressionInfo = new(0, 4);
    private static readonly CompressionInfo.Integer UnitSpacingCompressionInfo = new(0, 4);
    private static readonly CompressionInfo.Integer ArrangementCompressionInfo = new(0, 4);

    /// <summary>Index in the team and layout of each formation.</summary>
    public IList<(int formationIndex, CaptainFormationLayout layout)> Layouts { get; set; } =
        Array.Empty<(int formationIndex, CaptainFormationLayout layout)>();

    protected override void OnWrite()
    {
        WriteIntToPacket(Layouts.Count, CountCompressionInfo);
        foreach (var (formationIndex, layout) in Layouts)
        {
            WriteIntToPacket(formationIndex, CompressionMission.FormationClassCompressionInfo);
            WriteVec2ToPacket(layout.Position, CompressionInfo.Float.FullPrecision);
            WriteVec2ToPacket(layout.Direction, CompressionInfo.Float.FullPrecision);
            WriteFloatToPacket(layout.Width, CompressionInfo.Float.FullPrecision);
            WriteIntToPacket(layout.UnitSpacing, UnitSpacingCompressionInfo);
            WriteIntToPacket((int)layout.Arrangement, ArrangementCompressionInfo);
        }
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        int count = ReadIntFromPacket(CountCompressionInfo, ref bufferReadValid);
        List<(int formationIndex, CaptainFormationLayout layout)> layouts = new(count);
        for (int i = 0; i < count; i += 1)
        {
            int formationIndex = ReadIntFromPacket(CompressionMission.FormationClassCompressionInfo, ref bufferReadValid);
            layouts.Add((formationIndex, new CaptainFormationLayout
            {
                Position = ReadVec2FromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid),
                Direction = ReadVec2FromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid),
                Width = ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref bufferReadValid),
                UnitSpacing = ReadIntFromPacket(UnitSpacingCompressionInfo, ref bufferReadValid),
                Arrangement = (ArrangementOrder.ArrangementOrderEnum)ReadIntFromPacket(ArrangementCompressionInfo, ref bufferReadValid),
            }));
        }

        Layouts = layouts;
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Formations;

    protected override string OnGetLogFormat() => "Update captain formation layouts";
}
