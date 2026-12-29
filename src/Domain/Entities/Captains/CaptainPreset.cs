using Crpg.Domain.Common;
using Crpg.Domain.Entities.Characters;
using Crpg.Domain.Entities.Users;

namespace Crpg.Domain.Entities.Captains;

/// <summary>
/// Kind of bot that a <see cref="User"/> can put in the formations they lead in captain mode.
/// </summary>
public class CaptainPreset : AuditableEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public CharacterCharacteristics Characteristics { get; set; } = new();

    public User? User { get; set; }
    public IList<CaptainPresetItem> Items { get; set; } = [];
}
