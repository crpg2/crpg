#:property TargetFramework=net10.0-windows
#:property PublishAot=false

// dotnet run FakeClients.cs -- <port> <results file of the server> <threads to use, in hexadecimal>
//
// Plays the network side of many game clients, for the network section of CaptainSelfTest.cs. Reads the PLAYER lines that the
// server writes to its results file, connects each player, sends 60 packets per second and acknowledges what it receives, 40 ms
// late like over the internet. Players do nothing. Prints, every second, what players get with and without a living soldier.
// The formats come from Clientside_udp_session in libGame.so of the Linux server, which has symbols.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

const int workers = 4;
int port = int.Parse(args[0]);
string resultsPath = args[1];
Process.GetCurrentProcess().ProcessorAffinity = (nint)Convert.ToInt64(args[2], 16);

ConcurrentBag<FakeClient>[] clients = Enumerable.Range(0, workers).Select(_ => new ConcurrentBag<FakeClient>()).ToArray();
Stopwatch clock = Stopwatch.StartNew();
bool stopped = false;
for (int i = 0; i < workers; i += 1)
{
    ConcurrentBag<FakeClient> mine = clients[i];
    new Thread(() =>
    {
        while (!stopped)
        {
            foreach (FakeClient client in mine)
            {
                client.Tick(clock.Elapsed.TotalSeconds);
            }

            Thread.Sleep(1);
        }
    }) { IsBackground = true }.Start();
}

int linesRead = 0;
int players = 0;
while (!stopped)
{
    Thread.Sleep(1000);
    string[] lines = ReadLines();
    foreach (string line in lines.Skip(linesRead))
    {
        string[] fields = line.Split('|');
        switch (fields[0])
        {
            case "PLAYER":
                clients[players % workers].Add(new FakeClient(port, int.Parse(fields[1]), int.Parse(fields[2])));
                players += 1;
                break;
            case "VIEW":
                FakeClient.View = fields.Skip(1).Select(f => float.Parse(f, CultureInfo.InvariantCulture)).ToArray();
                break;
            case "DONE":
                stopped = true;
                break;
        }
    }

    linesRead = lines.Length;
    List<ClientStats> stats = clients.SelectMany(c => c).Select(c => c.TakeStats()).ToList();
    Console.WriteLine($"CLIENTS|{DateTime.UtcNow:HH:mm:ss}|{Describe(stats.Where(s => s.HasSoldier))}|{Describe(stats.Where(s => !s.HasSoldier))}");
}

// Number of players, packets per second and kbit/s for each.
static string Describe(IEnumerable<ClientStats> stats)
{
    List<ClientStats> list = stats.Where(s => s.Packets > 0).ToList();
    return list.Count == 0 ? "0|0|0" : $"{list.Count}|{list.Average(s => s.Packets):0}|{list.Average(s => s.Bytes) * 8 / 1000:0}";
}

// The last line may be incomplete.
string[] ReadLines()
{
    try
    {
        using FileStream file = new(resultsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(file);
        return reader.ReadToEnd().Split('\n')[..^1];
    }
    catch (IOException)
    {
        return Array.Empty<string>();
    }
}

internal record struct ClientStats(int Packets, int Bytes, bool HasSoldier);

internal class FakeClient(int port, int index, int sessionKey)
{
    private const double SendInterval = 1.0 / 60.0;
    private const double Latency = 0.04;

    /// <summary>Reliable messages are numbered up to this, then from 0 again.</summary>
    private const int ReliableIdsCount = 0xFFA;

    /// <summary>Packets are numbered up to this, then from 1 again.</summary>
    private const int PacketIdsCount = 0xFFDC;

    private readonly Socket _socket = Connect(port);
    private readonly byte[] _received = new byte[2048];
    private readonly Queue<(double time, uint id, uint subId)> _packetsToAcknowledge = new();
    private readonly HashSet<int> _reliableIds = new();
    private readonly object _statsLock = new();
    private ClientStats _stats;
    private int _nextReliableId;
    private double _nextSend;
    private int _packetsSent;

    /// <summary>Position and direction of the camera of players without a living soldier.</summary>
    public static float[] View { get; set; } = { 0, 0, 0, 1, 0, 0 };

    public ClientStats TakeStats()
    {
        lock (_statsLock)
        {
            ClientStats stats = _stats;
            _stats = new ClientStats(0, 0, stats.HasSoldier);
            return stats;
        }
    }

    public void Tick(double time)
    {
        try
        {
            while (_socket.Available > 0)
            {
                Receive(_socket.Receive(_received), time);
            }
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
        {
            // The server isn't there yet, or not anymore.
        }

        if (_packetsToAcknowledge.Count > 0 && _packetsToAcknowledge.Peek().time <= time)
        {
            SendAcknowledgements(time);
        }

        if (time >= _nextSend)
        {
            _nextSend = Math.Max(_nextSend + SendInterval, time);
            SendData(time);
        }
    }

    private static Socket Connect(int port)
    {
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 1 << 22 };
        socket.Connect(new IPEndPoint(IPAddress.Loopback, port));
        return socket;
    }

    private void Receive(int size, double time)
    {
        BitReader reader = new(_received);
        bool hasSoldier = _stats.HasSoldier;
        if (reader.Read(1) == 0)
        {
            reader.Read(30); // Number of the connection.
            (uint id, uint subId) = ReadPacketId(ref reader);
            ReadPacketId(ref reader); // Last packet that the server received.
            _packetsToAcknowledge.Enqueue((time + Latency, id, subId));
            ReadReliableMessages(ref reader);
            reader.Skip(reader.Read(1) == 1 ? 63 : 22); // Time of the mission.
            hasSoldier = reader.Read(1) == 1;
        }

        lock (_statsLock)
        {
            _stats = new ClientStats(_stats.Packets + 1, _stats.Bytes + size, hasSoldier);
        }
    }

    private void ReadReliableMessages(ref BitReader reader)
    {
        reader.Read(12); // First message that the server didn't receive.
        if (reader.Read(1) == 1)
        {
            reader.Read(12);
        }

        while (reader.Read(1) == 1)
        {
            reader.Read(8); // Messages received after that one.
        }

        uint count = reader.Read(8);
        for (int i = 0; i < count; i += 1)
        {
            int id = (int)reader.Read(12);
            reader.Skip((int)reader.Read(13));
            int distance = (id - (_nextReliableId % ReliableIdsCount) + ReliableIdsCount) % ReliableIdsCount;
            if (distance < ReliableIdsCount / 2)
            {
                _reliableIds.Add(_nextReliableId + distance);
            }
        }

        while (_reliableIds.Remove(_nextReliableId))
        {
            _nextReliableId += 1;
        }
    }

    private void SendAcknowledgements(double time)
    {
        List<(uint id, uint subId)> packets = new();
        while (packets.Count < 100 && _packetsToAcknowledge.Count > 0 && _packetsToAcknowledge.Peek().time <= time)
        {
            (_, uint id, uint subId) = _packetsToAcknowledge.Dequeue();
            packets.Add((id, subId));
        }

        BitWriter writer = new();
        WriteHeader(writer, type: 1);
        writer.Write((uint)packets.Count, 8);
        foreach ((uint id, uint subId) in packets)
        {
            WritePacketId(writer, id, subId);
        }

        _socket.Send(writer.ToArray());
    }

    private void SendData(double time)
    {
        _packetsSent += 1;
        BitWriter writer = new();
        WriteHeader(writer, type: 0);
        WritePacketId(writer, (uint)((_packetsSent - 1) % PacketIdsCount) + 1, 0);
        writer.Write((uint)(_nextReliableId % ReliableIdsCount), 12);
        writer.Write(0, 1); // No message received after a missing one: nothing is lost on this PC.
        writer.Write(0, 1);
        writer.Write(0, 8); // No reliable message.
        ulong ticks = (ulong)(time * 100000);
        writer.Write((uint)ticks, 32);
        writer.Write((uint)(ticks >> 32), 31);
        writer.Write(0, 1); // Short time.
        writer.Write(0, 22);
        writer.Write(1, 1); // In a mission,
        writer.Write(0, 1); // without input for a soldier.
        foreach (float value in View)
        {
            writer.Write(BitConverter.SingleToUInt32Bits(value), 32);
        }

        writer.Write(0, 1); // No unreliable message.
        _socket.Send(writer.ToArray());
    }

    private void WriteHeader(BitWriter writer, uint type)
    {
        writer.Write(type, 2);
        writer.Write((uint)index + 1, 10);
        writer.Write((uint)sessionKey, 30);
    }

    /// <summary>The second number counts the packets of a same frame.</summary>
    private static (uint id, uint subId) ReadPacketId(ref BitReader reader)
    {
        uint id = reader.Read(16);
        return (id, reader.Read(1) == 1 ? 0 : reader.Read(6));
    }

    private static void WritePacketId(BitWriter writer, uint id, uint subId)
    {
        writer.Write(id, 16);
        writer.Write(subId == 0 ? 1u : 0u, 1);
        if (subId != 0)
        {
            writer.Write(subId, 6);
        }
    }
}

internal ref struct BitReader(byte[] buffer)
{
    private int _position;

    public void Skip(int bits) => _position += bits;

    public uint Read(int bits)
    {
        uint value = 0;
        for (int i = 0; i < bits; i += 1, _position += 1)
        {
            value |= (uint)((buffer[_position >> 3] >> (_position & 7)) & 1) << i;
        }

        return value;
    }
}

internal class BitWriter
{
    private readonly byte[] _buffer = new byte[1400];
    private int _position;

    public void Write(uint value, int bits)
    {
        for (int i = 0; i < bits; i += 1, _position += 1)
        {
            _buffer[_position >> 3] |= (byte)(((value >> i) & 1) << (_position & 7));
        }
    }

    public byte[] ToArray() => _buffer[..((_position + 7) / 8)];
}
