using System.Reflection;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Lets the server have players without a client. The engine removes the ones that don't send anything, so they are kept
/// from it: everything it's asked about a player is answered here. Broadcasts still go through the engine, but messages
/// for a single player are dropped.
/// </summary>
internal static class FakeNetwork
{
    private static readonly Queue<int> PlayersToRemove = new();
    private static int _playersCount;
    private static bool _writingPlayerMessage;

    public static void Install()
    {
        FieldInfo peerApi = AccessTools.Field(AccessTools.TypeByName("TaleWorlds.MountAndBlade.MBAPI"), "IMBPeer");
        object fakePeerApi = typeof(DispatchProxy)
            .GetMethod(nameof(DispatchProxy.Create), 2, Type.EmptyTypes)!
            .MakeGenericMethod(peerApi.FieldType, typeof(PeerApi))
            .Invoke(null, null)!;
        peerApi.SetValue(null, fakePeerApi);

        Harmony harmony = new(nameof(FakeNetwork));
        Type networkApi = GetApiType("IMBNetwork");
        Type agentApi = GetApiType("IMBAgent");
        Patch(harmony, AccessTools.Method(networkApi, "AddNewPlayerOnServer"), nameof(AddPlayer));
        Patch(harmony, AccessTools.Method(networkApi, "AddPeerToDisconnect"), nameof(RemovePlayer));
        Patch(harmony, AccessTools.Method(networkApi, "EndBroadcastModuleEvent"), nameof(BroadcastToEveryone));
        Patch(harmony, AccessTools.Method(typeof(GameNetwork), "PrepareNewUdpSession"), nameof(Skip));
        Patch(harmony, AccessTools.Method(agentApi, "SetNetworkPeer"), nameof(Skip));
        Patch(harmony, AccessTools.Method(agentApi, "LockAgentReplicationTableDataWithCurrentReliableSequenceNo"), nameof(Skip));
        Patch(harmony, AccessTools.Method(typeof(GameNetwork), nameof(GameNetwork.WriteMessage)), nameof(CanWriteMessage));
    }

    /// <summary>Players are removed on the next tick, like the engine does.</summary>
    public static void Tick()
    {
        while (PlayersToRemove.Count > 0)
        {
            int index = PlayersToRemove.Dequeue();
            NetworkCommunicator peer = GameNetwork.NetworkPeers.First(p => p.Index == index);
            AccessTools.Method(typeof(GameNetwork), "HandleRemovePlayerInternal").Invoke(null, new object[] { peer, false });
        }
    }

    private static Type GetApiType(string name)
    {
        return AccessTools.Field(AccessTools.TypeByName("TaleWorlds.MountAndBlade.MBAPI"), name).GetValue(null)!.GetType();
    }

    private static void Patch(Harmony harmony, MethodInfo method, string prefix)
    {
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(FakeNetwork), prefix));
    }

    private static bool AddPlayer(ref int __result)
    {
        __result = _playersCount;
        _playersCount += 1;
        return false;
    }

    private static bool RemovePlayer(int peer)
    {
        PlayersToRemove.Enqueue(peer);
        return false;
    }

    /// <summary>The engine can't exclude a player it doesn't know.</summary>
    private static void BroadcastToEveryone(ref int __0, ref int __1)
    {
        __0 = (int)GameNetwork.EventBroadcastFlags.None;
        __1 = -1;
    }

    private static bool Skip() => false;

    private static bool CanWriteMessage() => !_writingPlayerMessage;

    /// <summary>Has to be public for <see cref="DispatchProxy"/>.</summary>
    public class PeerApi : DispatchProxy
    {
        private readonly HashSet<int> _synchronizedPlayers = new();

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "SetIsSynchronized":
                    if ((bool)args![1]!)
                    {
                        _synchronizedPlayers.Add((int)args[0]!);
                    }
                    else
                    {
                        _synchronizedPlayers.Remove((int)args[0]!);
                    }

                    return null;
                case "GetIsSynchronized":
                    return _synchronizedPlayers.Contains((int)args![0]!);
                case "IsActive":
                    return true;
                case "BeginModuleEvent":
                    _writingPlayerMessage = true;
                    return null;
                case "EndModuleEvent":
                    _writingPlayerMessage = false;
                    return null;
                default:
                    return method.ReturnType == typeof(void) ? null : Activator.CreateInstance(method.ReturnType);
            }
        }
    }
}
