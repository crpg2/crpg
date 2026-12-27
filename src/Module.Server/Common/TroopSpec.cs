using TaleWorlds.Core;

namespace Crpg.Module.Common;

/// <summary>What a bot is made of, no matter where it comes from (XML class, copy of a player...).</summary>
internal class TroopSpec
{
    public BasicCharacterObject Character { get; }
    public Equipment Equipment { get; }
    public IAgentOriginBase Origin { get; }

    public TroopSpec(BasicCharacterObject character, Equipment equipment, IAgentOriginBase origin)
    {
        Character = character;
        Equipment = equipment;
        Origin = origin;
    }
}
