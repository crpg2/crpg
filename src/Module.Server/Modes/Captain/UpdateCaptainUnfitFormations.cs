using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.Modes.Captain;

/// <summary>Tells a captain which of their formations keep them in spectator, and why.</summary>
[DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
internal sealed class UpdateCaptainUnfitFormations : GameNetworkMessage
{
    private static readonly CompressionInfo.Integer NumberCompressionInfo = new(0, 4);

    /// <summary>Empty once they can play.</summary>
    public CaptainUnfitFormations Formations { get; set; } = CaptainUnfitFormations.None;

    protected override void OnWrite()
    {
        WriteNumbers(Formations.Unarmed);
        WriteNumbers(Formations.Unspent);
    }

    protected override bool OnRead()
    {
        bool bufferReadValid = true;
        int[] unarmed = ReadNumbers(ref bufferReadValid);
        int[] unspent = ReadNumbers(ref bufferReadValid);
        Formations = new CaptainUnfitFormations(unarmed, unspent);
        return bufferReadValid;
    }

    protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.GameMode;

    protected override string OnGetLogFormat() => "Update captain unfit formations";

    private static void WriteNumbers(IReadOnlyList<int> numbers)
    {
        WriteIntToPacket(numbers.Count, NumberCompressionInfo);
        foreach (int number in numbers)
        {
            WriteIntToPacket(number, NumberCompressionInfo);
        }
    }

    private static int[] ReadNumbers(ref bool bufferReadValid)
    {
        int[] numbers = new int[ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid)];
        for (int i = 0; i < numbers.Length; i += 1)
        {
            numbers[i] = ReadIntFromPacket(NumberCompressionInfo, ref bufferReadValid);
        }

        return numbers;
    }
}
