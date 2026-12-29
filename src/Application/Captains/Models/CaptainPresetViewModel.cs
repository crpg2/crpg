using AutoMapper;
using Crpg.Application.Characters.Models;
using Crpg.Application.Common.Mappings;
using Crpg.Application.Items.Models;
using Crpg.Domain.Entities.Captains;

namespace Crpg.Application.Captains.Models;

public record CaptainPresetViewModel : IMapFrom<CaptainPreset>
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public CharacterCharacteristicsViewModel Characteristics { get; init; } = new();
    public IList<EquippedItemViewModel> Items { get; init; } = Array.Empty<EquippedItemViewModel>();

    public void Mapping(Profile profile)
    {
        profile.CreateMap<CaptainPreset, CaptainPresetViewModel>();
        profile.CreateMap<CaptainPresetItem, EquippedItemViewModel>();
    }
}
