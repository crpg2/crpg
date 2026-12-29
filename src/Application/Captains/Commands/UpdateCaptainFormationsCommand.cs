using System.Text.Json.Serialization;
using AutoMapper;
using Crpg.Application.Captains.Models;
using Crpg.Application.Common;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Captains.Commands;

/// <summary>Replaces all the formations of a captain.</summary>
public record UpdateCaptainFormationsCommand : IMediatorRequest<IList<CaptainFormationViewModel>>
{
    /// <summary>What the shares of the formations of a captain add up to.</summary>
    internal const int FullShare = 100;

    [JsonIgnore]
    public int UserId { get; init; }
    public IList<CaptainFormationViewModel> Formations { get; init; } = Array.Empty<CaptainFormationViewModel>();

    public class Validator : AbstractValidator<UpdateCaptainFormationsCommand>
    {
        public Validator(Constants constants)
        {
            RuleForEach(c => c.Formations).ChildRules(formation =>
            {
                formation.RuleFor(f => f.Number).InclusiveBetween(1, constants.CaptainMaxFormations);
                formation.RuleFor(f => f.Share).InclusiveBetween(0, FullShare);
            });
            RuleFor(c => c.Formations)
                .Must(formations => formations.Select(f => f.Number).Distinct().Count() == formations.Count)
                .WithMessage("Several formations have the same number");
            RuleFor(c => c.Formations)
                .Must(formations => formations.Count == 0 || formations.Sum(f => (long)f.Share) == FullShare)
                .WithMessage($"The shares of the formations must add up to {FullShare}");
        }
    }

    internal class Handler(ICrpgDbContext db, IMapper mapper)
        : IMediatorRequestHandler<UpdateCaptainFormationsCommand, IList<CaptainFormationViewModel>>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<UpdateCaptainFormationsCommand>();

        private readonly ICrpgDbContext _db = db;
        private readonly IMapper _mapper = mapper;

        public async ValueTask<Result<IList<CaptainFormationViewModel>>> Handle(UpdateCaptainFormationsCommand req,
            CancellationToken cancellationToken)
        {
            int[] presetIds = req.Formations.Select(f => f.CaptainPresetId).Distinct().ToArray();
            int[] ownedPresetIds = await _db.CaptainPresets
                .Where(p => p.UserId == req.UserId && presetIds.Contains(p.Id))
                .Select(p => p.Id)
                .ToArrayAsync(cancellationToken);
            foreach (int presetId in presetIds.Except(ownedPresetIds))
            {
                return new(CommonErrors.CaptainPresetNotFound(req.UserId, presetId));
            }

            var formationsByNumber = await _db.CaptainFormations
                .Where(f => f.UserId == req.UserId)
                .ToDictionaryAsync(f => f.Number, cancellationToken);
            foreach (CaptainFormationViewModel newFormation in req.Formations)
            {
                if (!formationsByNumber.Remove(newFormation.Number, out CaptainFormation? formation))
                {
                    formation = new CaptainFormation { UserId = req.UserId, Number = newFormation.Number };
                    _db.CaptainFormations.Add(formation);
                }

                formation.CaptainPresetId = newFormation.CaptainPresetId;
                formation.Share = newFormation.Share;
            }

            _db.CaptainFormations.RemoveRange(formationsByNumber.Values);
            await _db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' updated their captain formations", req.UserId);

            var formations = await _db.CaptainFormations
                .Where(f => f.UserId == req.UserId)
                .OrderBy(f => f.Number)
                .ToArrayAsync(cancellationToken);
            return new(_mapper.Map<IList<CaptainFormationViewModel>>(formations));
        }
    }
}
