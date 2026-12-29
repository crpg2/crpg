using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Domain.Entities.Captains;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Captains.Commands;

/// <summary>Deletes a preset and the <see cref="CaptainFormation"/>s that use it.</summary>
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

            // The formations are deleted by the database.
            _db.CaptainPresets.Remove(preset);
            await _db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' deleted captain preset '{1}'", req.UserId, req.CaptainPresetId);
            return Result.NoErrors;
        }
    }
}
