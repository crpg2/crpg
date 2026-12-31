using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>Sent by a captain who chose one of their characters in the top-down view.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
internal sealed class PlayCaptainCharacter : GameNetworkMessage
{
    public int AgentIndex { get; set; }

    protected override void OnWrite()
    {
        WriteAgentIndexToPacket(AgentIndex);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        AgentIndex = ReadAgentIndexFromPacket(ref bufferReadValid);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => $"Play captain character {AgentIndex}";
}
