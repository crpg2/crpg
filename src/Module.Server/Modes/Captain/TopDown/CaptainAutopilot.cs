using Crpg.Module.Helpers;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>
/// Lets the AI move the agent of a player. It's still their agent for the game, because it uses it to know which formations
/// they lead and whose orders to follow.
/// </summary>
internal static class CaptainAutopilot
{
    private const string ControlledAgentField = "_controlledAgent";
    private const string SetNetworkPeerMethod = "SetNetworkPeer";

    public static void Start(MissionPeer missionPeer)
    {
        Agent agent = missionPeer.ControlledAgent;
        NetworkCommunicator networkPeer = missionPeer.GetNetworkPeer();

        // The engine gets what it knows from dead players and bots: a player without agent, and an agent without player.
        // Otherwise it would expect the inputs of the player. The setter also clears the field, which is only for the game.
        networkPeer.ControlledAgent = null;
        ReflectionHelper.SetField(networkPeer, ControlledAgentField, agent);
        ReflectionHelper.InvokeMethod(agent, SetNetworkPeerMethod, new object[] { null! });
        agent.Controller = AgentControllerType.AI;
        agent.SetWatchState(Agent.WatchState.Alarmed);
        ApplyFormationOrders(agent);
    }

    public static void Stop(MissionPeer missionPeer)
    {
        Agent agent = missionPeer.ControlledAgent;
        NetworkCommunicator networkPeer = missionPeer.GetNetworkPeer();
        agent.DisableScriptedMovement();
        networkPeer.ControlledAgent = agent;
        agent.Controller = AgentControllerType.None;
        ReflectionHelper.InvokeMethod(agent, SetNetworkPeerMethod, new object[] { networkPeer });
    }

    /// <summary>The AI of an agent is new each time it starts, and only learns the orders of its formation when they change.</summary>
    private static void ApplyFormationOrders(Agent agent)
    {
        if (agent.Formation != null)
        {
            agent.RefreshBehaviorValues(agent.Formation.GetReadonlyMovementOrderReference().OrderEnum, agent.Formation.ArrangementOrder.OrderEnum);
        }
    }
}
