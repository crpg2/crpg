using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Captains.Commands;

/// <summary>Deletes a preset and the <see cref="CaptainFormation"/>s that use it. The others share what these had.</summary>
public record DeleteCaptainPresetCommand : IMediatorRequest
{
    public int UserId { get; init; }
    public int CaptainPresetId { get; init; }

    internal class Handler(ICrpgDbContext db) : IMediatorRequestHandler<DeleteCaptainPresetCommand>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<DeleteCaptainPresetCommand>();

        private readonly ICrpgDbContext _db = db;

        public async ValueTask<Result> Handle(DeleteCaptainPresetCommand req, CancellationToken cancellationToken)
        {
            var preset = await _db.CaptainPresets
                .FirstOrDefaultAsync(p => p.Id == req.CaptainPresetId && p.UserId == req.UserId, cancellationToken);
            if (preset == null)
            {
                return new(CommonErrors.CaptainPresetNotFound(req.UserId, req.CaptainPresetId));
            }

            var formations = await _db.CaptainFormations
                .Where(f => f.UserId == req.UserId)
                .OrderBy(f => f.Number)
                .ToArrayAsync(cancellationToken);
            RestoreFullShare(formations, formations.Where(f => f.CaptainPresetId != preset.Id).ToArray());

            // Its formations are deleted with it.
            _db.CaptainPresets.Remove(preset);
            await _db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' deleted captain preset '{1}'", req.UserId, req.CaptainPresetId);
            return Result.NoErrors;
        }

        /// <summary>
        /// Makes the shares of the remaining formations add up to 100 again. Like on the website, shares that were even stay
        /// even. Otherwise they keep their proportions.
        /// </summary>
        private static void RestoreFullShare(CaptainFormation[] formations, CaptainFormation[] remainingFormations)
        {
            if (remainingFormations.Length == 0 || remainingFormations.Length == formations.Length)
            {
                return;
            }

            bool areEven = formations.Max(f => f.Share) - formations.Min(f => f.Share) <= 1
                           || remainingFormations.All(f => f.Share == 0);
            int[] weights = remainingFormations.Select(f => areEven ? 1 : f.Share).ToArray();
            int totalWeight = weights.Sum();
            for (int i = 0; i < weights.Length; i += 1)
            {
                remainingFormations[i].Share = UpdateCaptainFormationsCommand.FullShare * weights[i] / totalWeight;
            }

            // What was lost by rounding down goes to the shares that lost the most.
            int missingShare = UpdateCaptainFormationsCommand.FullShare - remainingFormations.Sum(f => f.Share);
            foreach (int i in Enumerable.Range(0, weights.Length).OrderByDescending(i => UpdateCaptainFormationsCommand.FullShare * weights[i] % totalWeight).Take(missingShare))
            {
                remainingFormations[i].Share += 1;
            }
        }
    }
}
