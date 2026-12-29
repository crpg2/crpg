using Crpg.Module.Common.HotConstants;

namespace Crpg.Module.Common.Chambers;

/// <summary>
/// Settings of the chambers. They can be changed in game with the chat commands <c>const</c>, <c>constl</c> and
/// <c>constr</c>, and go back to these values when the server restarts.
/// </summary>
/// <remarks>Times are in milliseconds before the hit, as the defender sees it.</remarks>
internal static class ChamberConstants
{
    // TODO: move to constants.json once the values are settled, moderators can change hot constants on any server.
    public static readonly HotConstant Enabled = HotConstant.Create(1, 1f, "Chamber: on (1) or off (0)");
    public static readonly HotConstant WindowStart = HotConstant.Create(2, 150f, "Chamber: latest start of the attack (ms before the hit)");
    public static readonly HotConstant WindowEnd = HotConstant.Create(3, 250f, "Chamber: earliest start of the attack (ms before the hit)");
    public static readonly HotConstant MaxPingCredit = HotConstant.Create(4, 100f, "Chamber: maximum ping compensated (ms)");
    public static readonly HotConstant FacingAngle = HotConstant.Create(5, 90f, "Chamber: maximum angle to the attacker, on each side (degrees)");
    public static readonly HotConstant AllowReleased = HotConstant.Create(6, 1f, "Chamber: count attacks already released (1) or only readied ones (0)");
    public static readonly HotConstant RequireReaction = HotConstant.Create(7, 0f, "Chamber: only count attacks started after the attacker released theirs (1)");
    public static readonly HotConstant AttackerStun = HotConstant.Create(8, 0.25f, "Chamber: stun added to the attacker (s)");
    public static readonly HotConstant ClashDistance = HotConstant.Create(9, 0.4f, "Chamber: distance between the body and the sparks (m)");
    public static readonly HotConstant LogToFile = HotConstant.Create(10, 1f, "Chamber: write the attempts to a file (1)");
    public static readonly HotConstant LogToChat = HotConstant.Create(11, 0f, "Chamber: tell the attempts to both players (1)");
}
