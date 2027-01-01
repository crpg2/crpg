using Crpg.Application.Characters.Models;
using Crpg.Application.Items.Models;
using FluentValidation;

namespace Crpg.Application.Captains.Models;

public record CaptainPresetUpdateViewModel
{
    public string Name { get; init; } = string.Empty;
    public CharacterCharacteristicsViewModel Characteristics { get; init; } = new();

    /// <summary>All the items of the preset. The slots that are missing or null are emptied.</summary>
    public IList<EquippedItemIdViewModel> Items { get; init; } = Array.Empty<EquippedItemIdViewModel>();

    public class Validator : AbstractValidator<CaptainPresetUpdateViewModel>
    {
        private const int NameMaxLength = 50;

        public Validator()
        {
            RuleFor(p => p.Name).NotEmpty().MaximumLength(NameMaxLength);
            RuleFor(p => p.Items)
                .Must(items => items.Select(i => i.Slot).Distinct().Count() == items.Count)
                .WithMessage("Several items are in the same slot");
            RuleForEach(p => p.Items).ChildRules(item => item.RuleFor(i => i.Slot).IsInEnum());
        }
    }
}
