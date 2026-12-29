using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// The game gives the kills and the deaths of bots to the player who controls their formation, but it only knows one
/// formation per player. It's made to see the formation of the bot while it does so.
/// </summary>
[HarmonyPatch(typeof(MissionLobbyComponent))]
internal static class CaptainFormationsPatch
{
    [HarmonyPrefix]
    [HarmonyPatch("OnPlayerKills")]
    public static void PrefixOnPlayerKills(Agent killedAgent, out List<(MissionPeer captain, Formation formation)> __state)
    {
        __state = ShowFormationsOf(killedAgent);
    }

    // The killer is last, in case both bots have the same captain.
    [HarmonyPrefix]
    [HarmonyPatch("OnBotKills")]
    public static void PrefixOnBotKills(Agent botAgent, Agent killedAgent, out List<(MissionPeer captain, Formation formation)> __state)
    {
        __state = ShowFormationsOf(killedAgent, botAgent);
    }

    [HarmonyPrefix]
    [HarmonyPatch("OnBotDies")]
    public static void PrefixOnBotDies(Agent botAgent, out List<(MissionPeer captain, Formation formation)> __state)
    {
        __state = ShowFormationsOf(botAgent);
    }

    [HarmonyFinalizer]
    [HarmonyPatch("OnPlayerKills")]
    public static void FinalizerOnPlayerKills(List<(MissionPeer captain, Formation formation)>? __state) => HideFormations(__state);

    [HarmonyFinalizer]
    [HarmonyPatch("OnBotKills")]
    public static void FinalizerOnBotKills(List<(MissionPeer captain, Formation formation)>? __state) => HideFormations(__state);

    [HarmonyFinalizer]
    [HarmonyPatch("OnBotDies")]
    public static void FinalizerOnBotDies(List<(MissionPeer captain, Formation formation)>? __state) => HideFormations(__state);

    private static List<(MissionPeer captain, Formation formation)> ShowFormationsOf(params Agent?[] agents)
    {
        List<(MissionPeer captain, Formation formation)> hiddenFormations = new();
        foreach (Agent? agent in agents)
        {
            MissionPeer? captain = agent?.OwningAgentMissionPeer;
            // Captains who left their team don't control any formation anymore.
            if (captain?.ControlledFormation == null || agent!.Formation == null || captain.ControlledFormation == agent.Formation)
            {
                continue;
            }

            hiddenFormations.Add((captain, captain.ControlledFormation));
            captain.ControlledFormation = agent.Formation;
        }

        return hiddenFormations;
    }

    private static void HideFormations(List<(MissionPeer captain, Formation formation)>? hiddenFormations)
    {
        for (int i = (hiddenFormations?.Count ?? 0) - 1; i >= 0; i -= 1)
        {
            hiddenFormations![i].captain.ControlledFormation = hiddenFormations[i].formation;
        }
    }
}
