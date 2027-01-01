using Crpg.Module.Api.Models;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Rewards;

[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class CrpgRewardUser : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer Int32CompressionInfo = new(int.MinValue, int.MaxValue, true);

    public CrpgUserEffectiveReward Reward { get; set; } = null!;
    public bool Valour { get; set; }
    public List<string> ThemeEventNames { get; set; } = new();
    public bool LowPopulation { get; set; }
    public int RepairCost { get; set; }
    public int Compensation { get; set; }
    public List<string> BrokeItemIds { get; set; } = new();

    protected override void OnWrite()
    {
        WriteIntToPacket(Reward.Gold, Int32CompressionInfo);
        WriteIntToPacket(Reward.Experience, Int32CompressionInfo);
        WriteBoolToPacket(Reward.LevelUp);
        WriteBoolToPacket(Valour);
        WriteIntToPacket(ThemeEventNames.Count, Int32CompressionInfo);
        foreach (string themeEventName in ThemeEventNames)
        {
            WriteStringToPacket(themeEventName);
        }

        WriteBoolToPacket(LowPopulation);
        WriteIntToPacket(RepairCost, Int32CompressionInfo);
        WriteIntToPacket(Compensation, Int32CompressionInfo);
        WriteIntToPacket(BrokeItemIds.Count, Int32CompressionInfo);
        foreach (string soldItem in BrokeItemIds)
        {
            WriteStringToPacket(soldItem);
        }
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        int gold = ReadIntFromPacket(Int32CompressionInfo, ref bufferReadValid);
        int experience = ReadIntFromPacket(Int32CompressionInfo, ref bufferReadValid);
        bool levelUp = ReadBoolFromPacket(ref bufferReadValid);
        Reward = new CrpgUserEffectiveReward { Gold = gold, Experience = experience, LevelUp = levelUp };
        Valour = ReadBoolFromPacket(ref bufferReadValid);
        int themeEventNames = ReadIntFromPacket(Int32CompressionInfo, ref bufferReadValid);
        for (int i = 0; i < themeEventNames; i += 1)
        {
            ThemeEventNames.Add(ReadStringFromPacket(ref bufferReadValid));
        }

        LowPopulation = ReadBoolFromPacket(ref bufferReadValid);
        RepairCost = ReadIntFromPacket(Int32CompressionInfo, ref bufferReadValid);
        Compensation = ReadIntFromPacket(Int32CompressionInfo, ref bufferReadValid);
        int brokeItemIds = ReadIntFromPacket(Int32CompressionInfo, ref bufferReadValid);
        for (int i = 0; i < brokeItemIds; i += 1)
        {
            BrokeItemIds.Add(ReadStringFromPacket(ref bufferReadValid));
        }

        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter()
    {
        return MultiplayerMessageFilter.GameMode;
    }

    protected override string OnGetLogFormat()
    {
        return "cRPG Reward User";
    }
}
