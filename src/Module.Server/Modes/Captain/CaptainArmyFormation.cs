using Crpg.Module.Api.Models.Captains;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain;

/// <summary>Formation of a <see cref="CaptainArmy"/>.</summary>
internal class CaptainArmyFormation
{
    public CrpgCaptainFormation Troop { get; }
    public double BotCost { get; }
    public int BotsCount { get; set; }

    /// <summary>Null until the captain spawns, or if there is no bot in it.</summary>
    public Formation? Formation { get; set; }

    public CaptainArmyFormation(CrpgCaptainFormation troop, double botCost)
    {
        Troop = troop;
        BotCost = botCost;
    }
}
