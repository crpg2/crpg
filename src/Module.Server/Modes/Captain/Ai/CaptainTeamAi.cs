using Crpg.Module.Helpers;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>
/// Runs the tactical AI of single player on the server, for a team without captain. The game leaves most of its behaviors
/// out in multiplayer, so they are added here.
/// </summary>
internal class CaptainTeamAi : TeamAIGeneral
{
    private CaptainTeamAi(Mission mission, Team team)
        : base(mission, team)
    {
    }

    /// <summary>Has to be called before the bots of the team spawn.</summary>
    public static CaptainPlanTactic Start(Team team, CaptainBattlePlan plan)
    {
        Stop(team);
        team.AddTeamAI(new CaptainTeamAi(team.Mission, team));
        CaptainPlanTactic tactic = new(team, plan);
        team.AddTacticOption(tactic);
        return tactic;
    }

    /// <summary>
    /// Gives the formations back to the orders of captains. Has to be called after the mission was reset, which removes the
    /// behaviors.
    /// </summary>
    public static void Stop(Team team)
    {
        if (team.HasTeamAi)
        {
            ReflectionHelper.SetProperty(team, nameof(Team.TeamAI), null!);
        }
    }

    public override void OnUnitAddedToFormationForTheFirstTime(Formation formation)
    {
        formation.ForceCalculateCaches();
        if (formation.AI.GetBehavior<CaptainChargeBehavior>() != null)
        {
            return;
        }

        formation.AI.AddAiBehavior(new BehaviorAdvance(formation));
        formation.AI.AddAiBehavior(new BehaviorDefend(formation));
        formation.AI.AddAiBehavior(new BehaviorSkirmishLine(formation));
        formation.AI.AddAiBehavior(new CaptainChargeBehavior(formation));
        formation.AI.AddAiBehavior(new CaptainEscortBehavior(formation));
        formation.AI.AddAiBehavior(new CaptainFlankBehavior(formation));
        formation.AI.AddAiBehavior(new CaptainMoveBehavior(formation));
        formation.AI.AddAiBehavior(new CaptainShootBehavior(formation));
    }
}
