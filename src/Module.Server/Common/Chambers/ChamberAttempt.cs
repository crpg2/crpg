using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common.Chambers;

internal enum ChamberResult
{
    Chambered,
    WrongDirection,
    Unarmed,
    AlreadyReleased,
    NotFacing,
    TooEarly,
    TooLate,
    NotAReaction,
}

/// <summary>A hit received by an agent who had just started an attack.</summary>
internal class ChamberAttempt
{
    public ChamberAttempt(Agent attacker, Agent defender)
    {
        Attacker = attacker;
        Defender = defender;
    }

    public Agent Attacker { get; }
    public Agent Defender { get; }
    public Agent.UsageDirection AttackerDirection { get; init; }
    public Agent.UsageDirection DefenderDirection { get; init; }

    /// <summary>Whether the defender had already released their attack.</summary>
    public bool Released { get; init; }

    /// <summary>Average ping of the defender in milliseconds.</summary>
    public float Ping { get; init; }

    /// <summary>Milliseconds between the start of the defender's attack on the server and the hit.</summary>
    public float ServerLead { get; init; }

    /// <summary><see cref="ServerLead"/> as the defender saw it, with their ping compensated.</summary>
    public float Lead { get; init; }

    /// <summary>
    /// Milliseconds between the release of the attacker, as the defender saw it, and the start of the defender's attack.
    /// Negative if the defender started first.
    /// </summary>
    public float ReactionTime { get; init; }

    /// <summary>Degrees between where the defender looked and the attacker.</summary>
    public float FacingAngle { get; init; }

    public ChamberResult Result { get; set; }
}
