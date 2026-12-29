using Crpg.Module.Api.Models.Captains;
using Crpg.Module.Api.Models.Users;
using TaleWorlds.Core;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Tells which formation a bot was made for. Each formation of a captain has its own character in
/// <c>crpg_captain_characters.xml</c>, all identical, because the character of an agent is known by the clients and doesn't
/// change when the captain takes over the bot or moves it to another formation.
/// </summary>
internal static class CaptainBots
{
    private const string CharacterIdPrefix = "crpg_captain_bot_";

    public static string GetClassDivisionId(int formationNumber) => $"crpg_captain_bot_division_{formationNumber}";

    /// <summary>Null if the agent is the captain's own character or a copy of it.</summary>
    public static CrpgCaptainFormation? GetFormation(CrpgUser captain, BasicCharacterObject? character)
    {
        return captain.CaptainFormations.Count != 0
               && character != null
               && character.StringId.StartsWith(CharacterIdPrefix, StringComparison.Ordinal)
               && int.TryParse(character.StringId.Substring(CharacterIdPrefix.Length), out int number)
            ? captain.CaptainFormations.FirstOrDefault(f => f.Number == number)
            : null;
    }
}
