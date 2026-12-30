namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>Decides when a deployment ends early.</summary>
internal static class CaptainReadiness
{
    /// <summary>
    /// How many captains have to be ready: a share of them, rounded up. With integers, because with floats 80% of 5 captains is
    /// a bit more than 4.
    /// </summary>
    public static int GetRequiredCount(int captainsCount, int percentage)
    {
        return (captainsCount * percentage + 99) / 100;
    }
}
