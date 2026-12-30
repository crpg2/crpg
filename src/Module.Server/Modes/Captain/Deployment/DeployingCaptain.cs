using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>State of a captain during a <see cref="CrpgCaptainDeploymentServer"/>.</summary>
internal class DeployingCaptain
{
    public DeployingCaptain(int laneIndex, int lanesCount)
    {
        LaneIndex = laneIndex;
        LanesCount = lanesCount;
    }

    public int LaneIndex { get; }
    public int LanesCount { get; }

    /// <summary>By their position in the order bar. Empty until the captain spawns.</summary>
    public IReadOnlyList<(int number, Formation formation)> Formations { get; set; } = Array.Empty<(int number, Formation formation)>();

    /// <summary>
    /// Where the formations were placed. Their own position can't be used for that, because some orders change it although the
    /// soldiers don't move, for example to advance.
    /// </summary>
    public Dictionary<Formation, CaptainFormationLayout> Layouts { get; } = new();

    /// <summary>Where the captain themselves has to stay.</summary>
    public Vec2 Position { get; set; }
    public Vec2 Direction { get; set; }
    public bool HasGivenOrders { get; set; }
    public bool IsReady { get; set; }
}
