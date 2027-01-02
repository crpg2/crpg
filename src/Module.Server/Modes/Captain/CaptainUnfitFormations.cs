using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Common;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Formations that keep a captain in spectator, by their position in the order bar, from 1. For a captain who made no formation, 0
/// stands for their character, that their bots copy.
/// </summary>
internal sealed class CaptainUnfitFormations
{
    public static readonly CaptainUnfitFormations None = new(Array.Empty<int>(), Array.Empty<int>());

    /// <summary>Those whose bots would have no usable weapon.</summary>
    public IReadOnlyList<int> Unarmed { get; }

    /// <summary>Those whose attribute and skill points aren't spent.</summary>
    public IReadOnlyList<int> Unspent { get; }

    public CaptainUnfitFormations(IReadOnlyList<int> unarmed, IReadOnlyList<int> unspent)
    {
        Unarmed = unarmed;
        Unspent = unspent;
    }

    public bool IsEmpty => Unarmed.Count == 0 && Unspent.Count == 0;

    /// <summary>A few points can be left: a build doesn't always use all of them.</summary>
    public static bool HasSpentPoints(CrpgCharacterCharacteristics characteristics, CrpgConstants constants)
    {
        return characteristics.Attributes.Points + characteristics.Skills.Points <= constants.CaptainMaxUnspentPoints;
    }

    public bool HasSameFormations(CaptainUnfitFormations other)
    {
        return Unarmed.SequenceEqual(other.Unarmed) && Unspent.SequenceEqual(other.Unspent);
    }

    public override string ToString() => $"unarmed: [{string.Join(", ", Unarmed)}], points not spent: [{string.Join(", ", Unspent)}]";
}
