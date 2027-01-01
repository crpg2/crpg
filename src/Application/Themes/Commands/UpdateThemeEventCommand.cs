using System.Text.Json.Serialization;
using AutoMapper;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Themes.Models;
using Crpg.Domain.Entities.Themes;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Themes.Commands;

public record UpdateThemeEventCommand : IMediatorRequest<ThemeEventViewModel>
{
    public int Id { get; init; }
    public string Name { get; set; } = default!;
    public float GoldMultiplier { get; set; } = 1.0f;
    public float ExpMultiplier { get; set; } = 1.0f;
    public DateTimeOffset ActiveFromUtc { get; set; }
    public DateTimeOffset? ActiveUntilUtc { get; set; }
    public List<ThemeEquipmentSlot> RequiredEquipmentSlotsMatchingTheme { get; set; } = new();

    /// <summary>
    /// Minimum number of themed items the player must equip. When null, it defaults to the number of required slots.
    /// </summary>
    public int? MinimumThemedItemsEquipped { get; set; }
    public int ThemeId { get; set; }
    [JsonIgnore]
    public int UserId { get; init; }

    public class Validator : AbstractValidator<UpdateThemeEventCommand>
    {
        public Validator()
        {
            RuleFor(t => t.Name)
                .NotEmpty().WithMessage("Theme event name is required.")
                .MaximumLength(100).WithMessage("Theme event name cannot exceed 100 characters.");

            RuleFor(t => t.GoldMultiplier).InclusiveBetween(1, ThemeEvent.MaxMultiplier);
            RuleFor(t => t.ExpMultiplier).InclusiveBetween(1, ThemeEvent.MaxMultiplier);

            RuleFor(t => t.ActiveFromUtc)
                .NotEmpty()
                .Must(dt => dt.Offset == TimeSpan.Zero)
                .WithMessage("ActiveFromUTC must be UTC.");

            RuleFor(t => t.ActiveUntilUtc)
                .Must(dt => dt == null || dt.Value.Offset == TimeSpan.Zero)
                .WithMessage("ActiveUntilUTC must be UTC.")
                .Must((cmd, until) => until == null || until > cmd.ActiveFromUtc)
                .WithMessage("ActiveUntilUtc must be after ActiveFromUtc.");

            RuleFor(t => t.MinimumThemedItemsEquipped)
                .Must((cmd, minimum) => (minimum ?? cmd.RequiredEquipmentSlotsMatchingTheme.Count) >= 1)
                .WithMessage("The event must require at least one themed item.")
                .LessThanOrEqualTo(ThemeEvent.MaxThemedItems);

            RuleFor(t => t.RequiredEquipmentSlotsMatchingTheme)
                .Must(slots => slots.Count(slot => slot == ThemeEquipmentSlot.Weapon) <= ThemeEvent.MaxThemedWeapons)
                .WithMessage($"The event can't require more than {ThemeEvent.MaxThemedWeapons} themed weapons.");
        }
    }

    internal class Handler(ICrpgDbContext db, IMapper mapper) : IMediatorRequestHandler<UpdateThemeEventCommand, ThemeEventViewModel>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<UpdateThemeEventCommand>();

        public async ValueTask<Result<ThemeEventViewModel>> Handle(UpdateThemeEventCommand req, CancellationToken cancellationToken)
        {
            var themeEvent = await db.ThemeEvents
                .Include(e => e.EventTheme)
                .SingleOrDefaultAsync(t => t.Id == req.Id, cancellationToken);

            if (themeEvent == null)
            {
                return new(CommonErrors.ThemeEventNotFound(req.Id));
            }

            if (themeEvent.EventTheme.Id != req.ThemeId)
            {
                var theme = await db.Themes.FindAsync(req.ThemeId, cancellationToken);
                if (theme == null)
                {
                    return new(CommonErrors.ThemeNotFound(req.ThemeId));
                }

                themeEvent.EventTheme = theme;
            }

            themeEvent.Name = req.Name;
            themeEvent.GoldMultiplier = req.GoldMultiplier;
            themeEvent.ExpMultiplier = req.ExpMultiplier;
            themeEvent.ActiveFromUtc = req.ActiveFromUtc;
            themeEvent.ActiveUntilUtc = req.ActiveUntilUtc;
            themeEvent.RequiredEquipmentSlotsMatchingTheme = req.RequiredEquipmentSlotsMatchingTheme;
            themeEvent.MinimumThemedItemsEquipped = req.MinimumThemedItemsEquipped ?? req.RequiredEquipmentSlotsMatchingTheme.Count;

            await db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' updated theme event '{1}' ({2})", req.UserId, themeEvent.Id, themeEvent.Name);
            return new(mapper.Map<ThemeEventViewModel>(themeEvent));
        }
    }
}
