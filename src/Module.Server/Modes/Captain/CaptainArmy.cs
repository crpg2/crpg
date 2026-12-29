using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain;

/// <summary>What a captain leads during a round. It doesn't change if they edit their formations in the meantime.</summary>
internal class CaptainArmy
{
    public MissionPeer Captain { get; }
    public IReadOnlyList<CaptainArmyFormation> Formations { get; }

    public CaptainArmy(MissionPeer captain, IReadOnlyList<CaptainArmyFormation> formations)
    {
        Captain = captain;
        Formations = formations;
    }
}
