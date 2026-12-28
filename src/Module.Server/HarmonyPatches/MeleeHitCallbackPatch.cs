using Crpg.Module.Common.Chambers;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.HarmonyPatches;

/// <summary>
/// Lets <see cref="CrpgChamberBehaviorServer"/> cancel a melee hit. The engine picks the reaction of the attacker from what
/// this callback returns.
/// </summary>
[HarmonyPatch(typeof(Mission), "MeleeHitCallback")]
internal static class MeleeHitCallbackPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        Mission __instance,
        ref AttackCollisionData collisionData,
        Agent? attacker,
        Agent? victim,
        ref float inOutMomentumRemaining,
        ref MeleeCollisionReaction colReaction,
        CrushThroughState crushThroughState,
        Vec3 blowDir,
        Vec3 swingDir,
        ref HitParticleResultData hitParticleResultData)
    {
        if (attacker == null || victim == null || crushThroughState != CrushThroughState.None)
        {
            return true;
        }

        CrpgChamberBehaviorServer? chamberBehavior = __instance.GetMissionBehavior<CrpgChamberBehaviorServer>();
        if (chamberBehavior == null || !chamberBehavior.TryChamber(ref collisionData, attacker, victim, blowDir, swingDir))
        {
            return true;
        }

        hitParticleResultData.Reset();
        inOutMomentumRemaining = 0f;
        colReaction = MeleeCollisionReaction.Bounced;
        return false;
    }
}
