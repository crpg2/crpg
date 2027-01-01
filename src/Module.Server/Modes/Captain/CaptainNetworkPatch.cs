using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Crpg.Module.Common;
using TaleWorlds.MountAndBlade;
using Debug = TaleWorlds.Library.Debug;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// The engine sends each player one packet of 1400 bytes per frame, and only 30 per second without a living soldier. It fills
/// them by priority, positions last. With hundreds of bots they are always full, so positions arrive seconds late and bots
/// teleport, mostly for spectators. This changes the function of Game.dll that sends them: everyone gets the rate of living
/// players, and more packets while they are full, up to <see cref="CrpgServerConfiguration.CaptainMaxPacketsPerFrame"/>.
/// The rate is the tick rate the server was launched with: eliminated players don't follow <c>set_server_tickrate</c>, nor the
/// slowdown of living ones with <c>/serverbandwidthlimitmbps</c>.
/// </summary>
internal static class CaptainNetworkPatch
{
    private const string Library = "Game.dll";

    /// <summary>Loads the smallest countdown before a packet, clears a register, then loads the interval of spectators.</summary>
    private const string SpectatorIntervalCode = "F2 44 0F 10 0D ?? ?? ?? ?? 0F 57 FF F2 44 0F 10 05 ?? ?? ?? ??";

    /// <summary>Calls the function that sends one packet, and calls it again up to 30 times while it returns true.</summary>
    private const string SendPacketCode = "48 8D 94 24 A0 00 00 00 48 8B CB E8 ?? ?? ?? ?? FF C7 84 C0 74 05 83 FF 1E 7C";

    /// <summary>Resets <see cref="ClientPacketsSentThisFrame"/>.</summary>
    private const string PacketsSentCode = "C7 43 34 00 00 00 00 40 84 F6 74";

    /// <summary>Reads <see cref="PacketSizeInBits"/>: the packet is at 0xA0 on the stack, see <see cref="SendPacketCode"/>.</summary>
    private const string PacketSizeCode = "8B 84 24 68 06 00 00 01 43 4C FF 43 48";

    private const double SpectatorInterval = 1.0 / 30.0;
    private const int MinTickRate = 60;

    /// <summary>Fields of the engine's classes.</summary>
    private const int ClientPacketsSentThisFrame = 0x34;
    private const int PacketSizeInBits = 0x5C8;

    /// <summary>
    /// A packet has 11200 bits. Some are left when there is more to send: the engine keeps room for unreliable messages, and the
    /// next value may not fit.
    /// </summary>
    private const int FullPacketSizeInBits = 10000;

    private const int StubSize = 0x1000;
    private const uint MemoryCommitReserve = 0x3000;
    private const uint PageExecuteRead = 0x20;
    private const uint PageExecuteReadWrite = 0x40;

    /// <summary>Called by the engine: the garbage collector doesn't know, so it's kept here.</summary>
    private static readonly SendPacketDelegate SendPacketHook = SendPacket;
    private static SendPacketDelegate _engineSendPacket = null!;
    private static bool _applied;

    private delegate byte SendPacketDelegate(IntPtr client, IntPtr packet, IntPtr socket, IntPtr agents, IntPtr positionCompression);

    public static void Apply()
    {
        if (_applied || CrpgServerConfiguration.CaptainMaxPacketsPerFrame == 0)
        {
            return;
        }

        _applied = true;
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Debug.Print("Captain network patch: only for Windows servers, skipped");
            return;
        }

        try
        {
            ApplyToLibrary();
            Debug.Print("Captain network patch: applied");
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            Debug.Print($"Captain network patch: skipped, the network code of the game is untouched. {e.Message}", 0, Debug.DebugColor.Red);
        }
    }

    private static void ApplyToLibrary()
    {
        ProcessModule library = Process.GetCurrentProcess().Modules.Cast<ProcessModule>()
            .FirstOrDefault(m => string.Equals(m.ModuleName, Library, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"{Library} isn't loaded.");
        byte[] code = new byte[library.ModuleMemorySize];
        Marshal.Copy(library.BaseAddress, code, 0, code.Length);

        IntPtr intervalOffset = library.BaseAddress + FindCode(code, SpectatorIntervalCode) + 17;
        IntPtr sendPacketOffset = library.BaseAddress + FindCode(code, SendPacketCode) + 12;

        // Only to be sure that the fields are still where SendPacket reads them.
        FindCode(code, PacketsSentCode);
        FindCode(code, PacketSizeCode);

        double interval = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(ReadTarget(intervalOffset)));
        if (interval != SpectatorInterval)
        {
            throw new InvalidOperationException($"Spectators get a packet every {interval}s instead of {SpectatorInterval}s.");
        }

        // The engine reaches code and data with 32 bits offsets, so ours has to be close to it.
        IntPtr stub = AllocateNear(library.BaseAddress);
        _engineSendPacket = Marshal.GetDelegateForFunctionPointer<SendPacketDelegate>(ReadTarget(sendPacketOffset));
        int tickRate = Math.Max(TaleWorlds.MountAndBlade.Module.CurrentModule.StartupInfo.ServerTickRate, MinTickRate);
        Marshal.WriteInt64(stub, BitConverter.DoubleToInt64Bits(1.0 / tickRate));
        IntPtr jump = stub + sizeof(double);
        Marshal.Copy(new byte[] { 0xFF, 0x25, 0, 0, 0, 0 }, 0, jump, 6); // jmp to the address that follows.
        Marshal.WriteIntPtr(jump + 6, Marshal.GetFunctionPointerForDelegate(SendPacketHook));
        Protect(stub, StubSize, PageExecuteRead);

        WriteTarget(intervalOffset, stub);
        WriteTarget(sendPacketOffset, jump);
    }

    /// <summary>Returns whether the engine has to send another packet to that player during this frame. Runs on several threads.</summary>
    private static byte SendPacket(IntPtr client, IntPtr packet, IntPtr socket, IntPtr agents, IntPtr positionCompression)
    {
        byte hasReliableMessages = _engineSendPacket(client, packet, socket, agents, positionCompression);
        bool sendMore = hasReliableMessages != 0
            || (Marshal.ReadInt32(client, ClientPacketsSentThisFrame) < CrpgServerConfiguration.CaptainMaxPacketsPerFrame
                && Marshal.ReadInt32(packet, PacketSizeInBits) >= FullPacketSizeInBits);
        return (byte)(sendMore ? 1 : 0);
    }

    private static int FindCode(byte[] code, string pattern)
    {
        int[] bytes = pattern.Split(' ').Select(b => b == "??" ? -1 : Convert.ToInt32(b, 16)).ToArray();
        int found = -1;
        for (int i = 0; i <= code.Length - bytes.Length; i += 1)
        {
            int matching = 0;
            while (matching < bytes.Length && (bytes[matching] == -1 || bytes[matching] == code[i + matching]))
            {
                matching += 1;
            }

            if (matching != bytes.Length)
            {
                continue;
            }

            if (found != -1)
            {
                throw new InvalidOperationException($"Code found several times: {pattern}");
            }

            found = i;
        }

        return found != -1 ? found : throw new InvalidOperationException($"Code not found: {pattern}");
    }

    /// <summary>Offsets are relative to the end of the instruction, and they are the last thing in it.</summary>
    private static IntPtr ReadTarget(IntPtr offset) => offset + sizeof(int) + Marshal.ReadInt32(offset);

    private static void WriteTarget(IntPtr offset, IntPtr target)
    {
        uint protection = Protect(offset, sizeof(int), PageExecuteReadWrite);
        Marshal.WriteInt32(offset, checked((int)(target.ToInt64() - offset.ToInt64() - sizeof(int))));
        Protect(offset, sizeof(int), protection);
        FlushInstructionCache(GetCurrentProcess(), offset, (UIntPtr)sizeof(int));
    }

    private static uint Protect(IntPtr address, int size, uint protection)
    {
        return VirtualProtect(address, (UIntPtr)(uint)size, protection, out uint previous) ? previous : throw new Win32Exception();
    }

    private static IntPtr AllocateNear(IntPtr address)
    {
        const int allocationGranularity = 0x10000;
        const int maxDistance = 0x70000000;
        for (long distance = allocationGranularity; distance < maxDistance; distance += allocationGranularity)
        {
            IntPtr memory = VirtualAlloc((IntPtr)(address.ToInt64() - distance), (UIntPtr)StubSize, MemoryCommitReserve, PageExecuteReadWrite);
            if (memory != IntPtr.Zero)
            {
                return memory;
            }
        }

        throw new InvalidOperationException($"No free memory near {Library}.");
    }

    [DllImport("kernel32", SetLastError = true)]
    private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protection);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint protection, out uint previousProtection);

    [DllImport("kernel32")]
    private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);

    [DllImport("kernel32")]
    private static extern IntPtr GetCurrentProcess();
}
