using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Helpers;

internal static class AgentExtensions
{
    /// <summary>
    /// The player to hold responsible for what the agent does. Unlike <see cref="Agent.MissionPeer"/>, it's null when the AI
    /// moves the agent of a player, which happens while a captain commands from above. The victim of a hit is still the player.
    /// </summary>
    public static MissionPeer? GetResponsiblePlayer(this Agent agent) => agent.IsAIControlled ? null : agent.MissionPeer;

    /// <summary>The one the agent holds, otherwise the first one they carry. Null if they have none.</summary>
    public static (EquipmentIndex slot, WeaponComponentData weapon)? GetRangedWeapon(this Agent agent)
    {
        EquipmentIndex wieldedSlot = agent.GetPrimaryWieldedItemIndex();
        if (wieldedSlot != EquipmentIndex.None && agent.Equipment[wieldedSlot].CurrentUsageItem is { IsRangedWeapon: true } wieldedWeapon)
        {
            return (wieldedSlot, wieldedWeapon);
        }

        for (EquipmentIndex i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i += 1)
        {
            int usageIndex = agent.Equipment[i].IsEmpty ? -1 : agent.Equipment[i].GetRangedUsageIndex();
            if (usageIndex >= 0)
            {
                return (i, agent.Equipment[i].GetWeaponComponentDataForUsage(usageIndex));
            }
        }

        return null;
    }
}
