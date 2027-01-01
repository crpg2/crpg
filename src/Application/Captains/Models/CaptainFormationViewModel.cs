using Crpg.Application.Common.Mappings;
using Crpg.Domain.Entities.Captains;

namespace Crpg.Application.Captains.Models;

public record CaptainFormationViewModel : IMapFrom<CaptainFormation>
{
    /// <summary>Position of the formation in the order bar, from 1.</summary>
    public int Number { get; init; }
    public int CaptainPresetId { get; init; }

    /// <summary>Percentage of the captain's bots that are in this formation.</summary>
    public int Share { get; init; }
}
