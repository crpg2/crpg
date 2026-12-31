using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>Tells a captain who they can play, and whether they see the battle from above.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainCharacters : GameNetworkMessage
{
    public const int NoAgentIndex = -1;

    private static readonly CompressionInfo.Integer NumberCompressionInfo = new(0, 4);

    public bool IsViewOpen { get; set; }

    /// <summary>Whether their character died and they haven't chosen the next one yet.</summary>
    public bool MustChooseCharacter { get; set; }

    /// <summary><see cref="NoAgentIndex"/> if they are dead.</summary>
    public int MainCaptainIndex { get; set; } = NoAgentIndex;

    /// <summary>Position of the formation in the order bar, from 1, and index of its subcaptain.</summary>
    public IList<(int formationNumber, int agentIndex)> Subcaptains { get; set; } = Array.Empty<(int formationNumber, int agentIndex)>();

    protected override void OnWrite()
    {
        WriteBoolToPacket(IsViewOpen);
        WriteBoolToPacket(MustChooseCharacter);
        WriteAgentIndexToPacket(MainCaptainIndex);
        WriteIntToPacket(Subcaptains.Count, NumberCompressionInfo);
        foreach (var (formationNumber, agentIndex) in Subcaptains)
        {
            WriteIntToPacket(formationNumber, NumberCompressionInfo);
            WriteAgentIndexToPacket(agentIndex);
        }
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        IsViewOpen = ReadBoolFromPacket(ref bufferReadValid);
        MustChooseCharacter = ReadBoolFromPacket(ref bufferReadValid);
        MainCaptainIndex = ReadAgentIndexFromPacket(ref bufferReadValid);
        int count = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
        List<(int formationNumber, int agentIndex)> subcaptains = new(count);
        for (int i = 0; i < count; i += 1)
        {
            int formationNumber = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
            subcaptains.Add((formationNumber, ReadAgentIndexFromPacket(ref bufferReadValid)));
        }

        Subcaptains = subcaptains;
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Update captain characters";
}
