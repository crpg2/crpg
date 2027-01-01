using Crpg.Domain.Entities.Users;

namespace Crpg.Domain.Entities.Captains;

/// <summary>
/// Formation that a <see cref="User"/> leads in captain mode. Formations without a preset are not stored.
/// </summary>
public class CaptainFormation
{
    public int UserId { get; set; }

    /// <summary>Position of the formation in the order bar, from 1.</summary>
    public int Number { get; set; }
    public int CaptainPresetId { get; set; }

    /// <summary>Percentage of the captain's bots that are in this formation.</summary>
    public int Share { get; set; }

    public User? User { get; set; }
    public CaptainPreset? CaptainPreset { get; set; }
}
