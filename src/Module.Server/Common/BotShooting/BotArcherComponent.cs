using Crpg.Module.Common.Models;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common.BotShooting;

/// <summary>
/// On the server, bot with a ranged weapon. <see cref="CrpgAgentStatCalculateModel"/> reads it, so the properties of the agent
/// have to be updated after each change.
/// </summary>
internal class BotArcherComponent : AgentComponent
{
    public BotArcherComponent(Agent agent)
        : base(agent)
    {
    }

    /// <summary>In meters. Null if the bot decides, which depends on its accuracy.</summary>
    public float? ShootingDistance { get; set; }

    /// <summary>In meters. Not null if the bot has to come closer than that before it shoots.</summary>
    public float? ClosingDistance { get; set; }

    /// <summary>Whether an enemy is closer than that, or than what the weapon can reach. Otherwise the bot doesn't shoot.</summary>
    public bool IsEnemyInRange { get; set; } = true;
}
