using Crpg.Module.Common;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

internal enum CaptainBattlePlanType
{
    /// <summary>Heavy two handed weapons run to one end of the enemy line and roll it up.</summary>
    EliteAssault,

    /// <summary>The same with shields.</summary>
    ShieldAssault,

    /// <summary>Archers shoot from the front of a line of shields, until the enemy comes or they run out of arrows.</summary>
    ShootingLine,

    /// <summary>Holds a height and shoots from there.</summary>
    HighGround,

    /// <summary>Two groups attack both ends of the enemy line at the same time.</summary>
    SplitAttack,
}

/// <summary>
/// How an army without captain fights a round, and the troops it brings for it. The troops are few but good ones: armies
/// are shared by strength, so better equipment means less men.
/// </summary>
internal class CaptainBattlePlan
{
    private static readonly string[] Shields = { "crpg_dtv_greyorder_shielder", "crpg_dtv_greyorder_lieutenant_harpag", "crpg_dtv_templar_lieutenant" };
    private static readonly string[] Heavies = { "crpg_dtv_greyorder_heavy_polearm", "crpg_dtv_greyorder_heavy_two_handed", "crpg_dtv_dwarven_axelord" };
    private static readonly string[] Archers = { "crpg_dtv_tincan_archer" };

    // TODO: placeholder shares, to tune once the plans have been played.
    private static readonly CaptainBattlePlan[] Plans =
    {
        new(CaptainBattlePlanType.EliteAssault, new CaptainTroopGroup(CaptainTroopRole.Main, 1f, Heavies)),
        new(CaptainBattlePlanType.ShieldAssault, new CaptainTroopGroup(CaptainTroopRole.Main, 1f, Shields)),
        new(CaptainBattlePlanType.ShootingLine,
            new CaptainTroopGroup(CaptainTroopRole.Main, 0.6f, Shields),
            new CaptainTroopGroup(CaptainTroopRole.Archers, 0.4f, Archers)),
        new(CaptainBattlePlanType.HighGround,
            new CaptainTroopGroup(CaptainTroopRole.Main, 0.6f, Shields),
            new CaptainTroopGroup(CaptainTroopRole.Archers, 0.4f, Archers)),
        new(CaptainBattlePlanType.SplitAttack,
            new CaptainTroopGroup(CaptainTroopRole.Main, 0.5f, Shields),
            new CaptainTroopGroup(CaptainTroopRole.Wing, 0.5f, Heavies)),
    };

    public CaptainBattlePlanType Type { get; }
    public IReadOnlyList<CaptainTroopGroup> Groups { get; }

    private CaptainBattlePlan(CaptainBattlePlanType type, params CaptainTroopGroup[] groups)
    {
        Type = type;
        Groups = groups;
    }

    public static CaptainBattlePlan Get(CaptainBattlePlanType type) => Plans.First(p => p.Type == type);

    /// <summary>Picks a plan at random, but never the same twice in a row.</summary>
    public static CaptainBattlePlan Choose(CaptainBattlePlanType? previous, Func<int, int> random)
    {
        CaptainBattlePlan[] candidates = Plans.Where(p => p.Type != previous).ToArray();
        return candidates[random(candidates.Length)];
    }

    /// <summary>
    /// The same plan with an army that suits the enemy. Archers do badly in tests against other shooters, shields and spears,
    /// so shields take their place.
    /// </summary>
    public CaptainBattlePlan Against(CaptainFightingStyle enemyStyle)
    {
        if (enemyStyle is not (CaptainFightingStyle.Bow or CaptainFightingStyle.Crossbow or CaptainFightingStyle.Shield or CaptainFightingStyle.Spear))
        {
            return this;
        }

        float archersShare = Groups.Where(g => g.Role == CaptainTroopRole.Archers).Sum(g => g.Share);
        return new CaptainBattlePlan(Type, Groups
            .Where(g => g.Role != CaptainTroopRole.Archers)
            .Select(g => g.Role == CaptainTroopRole.Main ? new CaptainTroopGroup(g.Role, g.Share + archersShare, g.ClassDivisionIds) : g)
            .ToArray());
    }

    /// <summary>The troops of an army of that size: the role and the class of each bot.</summary>
    public IEnumerable<(CaptainTroopRole role, string classDivisionId)> CreateTroops(int count)
    {
        float share = 0f;
        int start = 0;
        foreach (CaptainTroopGroup group in Groups)
        {
            share += group.Share;
            int end = group == Groups[Groups.Count - 1] ? count : (int)Math.Round(count * share);
            for (int i = start; i < end; i += 1)
            {
                yield return (group.Role, group.ClassDivisionIds[(i - start) % group.ClassDivisionIds.Count]);
            }

            start = end;
        }
    }

    /// <summary>Average strength of a bot of the army.</summary>
    public double ComputeStrength(CaptainBotStrength botStrength)
    {
        return Groups.Sum(g => g.Share * g.ClassDivisionIds.Average(id => MultiplayerClassDivisions.GetMPHeroClasses()
            .First(c => c.StringId == id)
            .HeroCharacter.BattleEquipments.Average(e => botStrength.Compute(e))));
    }
}

internal enum CaptainTroopRole
{
    Main,
    Archers,
    Wing,
}

internal class CaptainTroopGroup
{
    public CaptainTroopRole Role { get; }

    /// <summary>Between 0 and 1. The groups of a plan add up to 1.</summary>
    public float Share { get; }

    public IReadOnlyList<string> ClassDivisionIds { get; }

    public CaptainTroopGroup(CaptainTroopRole role, float share, IReadOnlyList<string> classDivisionIds)
    {
        Role = role;
        Share = share;
        ClassDivisionIds = classDivisionIds;
    }
}

internal static class CaptainTroopRoleExtensions
{
    public static Formation GetFormation(this Team team, CaptainTroopRole role)
    {
        return team.GetFormation(role switch
        {
            CaptainTroopRole.Archers => FormationClass.Ranged,
            CaptainTroopRole.Wing => FormationClass.HeavyInfantry,
            _ => FormationClass.Infantry,
        });
    }
}
