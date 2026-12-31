using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Helpers;

internal static class AgentExtensions
{
    /// <summary>
    /// The player to hold responsible for what the agent does. Unlike <see cref="Agent.MissionPeer"/>, it's null when the AI
    /// moves the agent of a player, which happens while a captain commands from above. The victim of a hit is still the player.
    /// </summary>
    public static MissionPeer? GetResponsiblePlayer(this Agent agent) => agent.IsAIControlled ? null : agent.MissionPeer;
}
