using Crpg.Module.Modes.Captain.Ai;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>Who a captain can play during a round: the character they spawned with, and a soldier of each of their formations.</summary>
internal class CaptainCharacters
{
    public CaptainCharacters(Agent mainCaptain)
    {
        MainCaptain = mainCaptain;
        MainCaptainAi = new MainCaptainAi(mainCaptain);
    }

    public Agent MainCaptain { get; }
    public MainCaptainAi MainCaptainAi { get; }

    /// <summary>By formation. The ones without soldiers don't have any.</summary>
    public Dictionary<Formation, Agent> Subcaptains { get; } = new();

    /// <summary>Whether the captain sees the battle from above. The AI then moves the character they play.</summary>
    public bool IsViewOpen { get; set; }

    /// <summary>Whether their character died and they haven't chosen the next one yet. Meanwhile, they have one by default.</summary>
    public bool MustChooseCharacter { get; set; }

    /// <summary>Whether the main captain takes shelter with a formation, since the player left them for a subcaptain.</summary>
    public bool IsMainCaptainSheltered { get; set; }

    /// <summary>Where the character of the player was last seen alive.</summary>
    public Vec2 LastPosition { get; set; }

    /// <summary>When the player last did something that doesn't move their character, like giving an order.</summary>
    public MissionTime LastActivity { get; set; } = MissionTime.Now;

    /// <summary>Whether the client has to be told about a change.</summary>
    public bool HasChanged { get; set; } = true;

    public bool CanPlay(Agent agent) => agent.IsActive() && (agent == MainCaptain || Subcaptains.ContainsValue(agent));
}
