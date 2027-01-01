using System.Text.RegularExpressions;
using Crpg.Module.Api.Models.Captains;
using Crpg.Module.Api.Models.Users;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Tells which formation a bot was made for. Each formation of a captain has its own character in
/// <c>crpg_captain_characters.xml</c>, all identical, because the character of an agent is known by the clients and doesn't
/// change when the captain takes over the bot or moves it to another formation.
/// </summary>
internal static class CaptainBots
{
    private const string CharacterIdPrefix = "crpg_captain_bot_";
    private const int NameMaxLength = 24;
    private const string CutNameEnd = "...";

    /// <summary>What the website calls new presets, in each of its languages: <c>captain.preset.defaultName</c>.</summary>
    private static readonly Regex DefaultNameRegex = new(@"^(Preset|Шаблон|预设) \d+$");

    public static string GetClassDivisionId(int formationNumber) => $"crpg_captain_bot_division_{formationNumber}";

    /// <summary>Null if the agent is the captain's own character or a copy of it.</summary>
    public static CrpgCaptainFormation? GetFormation(CrpgUser captain, BasicCharacterObject? character)
    {
        int? number = GetFormationNumber(character);
        return number == null ? null : captain.CaptainFormations.FirstOrDefault(f => f.Number == number);
    }

    /// <summary>Position of the formation in the order bar, from 1. Null if the character isn't the one of a captain's bot.</summary>
    public static int? GetFormationNumber(BasicCharacterObject? character)
    {
        return character != null
               && character.StringId.StartsWith(CharacterIdPrefix, StringComparison.Ordinal)
               && int.TryParse(character.StringId.Substring(CharacterIdPrefix.Length), out int number)
            ? number
            : null;
    }

    /// <summary>
    /// What the bots made from a preset are called in the game. Empty if the player didn't rename the preset or if nothing readable
    /// is left, see <see cref="GetTroopName"/>. Players write these names, so the characters that the game interprets in its texts,
    /// the invisible ones and the emojis are removed.
    /// </summary>
    public static string GetName(string presetName)
    {
        string name = Regex.Replace(presetName, @"[{}<>\p{C}]", string.Empty).Trim();
        if (DefaultNameRegex.IsMatch(name) || !name.Any(char.IsLetterOrDigit))
        {
            return string.Empty;
        }

        return name.Length <= NameMaxLength
            ? name
            : name.Substring(0, NameMaxLength - CutNameEnd.Length).TrimEnd() + CutNameEnd;
    }

    public static TextObject GetTroopName(CaptainTroopType troopType)
    {
        return troopType switch
        {
            CaptainTroopType.Footman => new TextObject("{=adbzP18S}Footman"),
            CaptainTroopType.Shieldman => new TextObject("{=0eK6PfL2}Shieldman"),
            CaptainTroopType.TwoHander => new TextObject("{=eH6uqOaH}Two-hander"),
            CaptainTroopType.Halberdier => new TextObject("{=IJ3fxfNF}Halberdier"),
            CaptainTroopType.Spearman => new TextObject("{=6PT0g72o}Spearman"),
            CaptainTroopType.Pikeman => new TextObject("{=D9vj2lDw}Pikeman"),
            CaptainTroopType.Archer => new TextObject("{=bGK4BsSb}Archer"),
            CaptainTroopType.Crossbowman => new TextObject("{=GPiprvxO}Crossbowman"),
            CaptainTroopType.Gunner => new TextObject("{=xf1L88IR}Gunner"),
            CaptainTroopType.Skirmisher => new TextObject("{=V3O6uMIU}Skirmisher"),
            CaptainTroopType.Cavalry => new TextObject("{=pb1CwsV2}Cavalry"),
            _ => throw new ArgumentOutOfRangeException(nameof(troopType), troopType, null),
        };
    }
}
