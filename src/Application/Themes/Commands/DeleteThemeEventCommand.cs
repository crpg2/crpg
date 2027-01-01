using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Themes.Commands;

public class DeleteThemeEventCommand : IMediatorRequest
{
    public int Id { get; init; }
    public int UserId { get; init; }

    internal class Handler(ICrpgDbContext db) : IMediatorRequestHandler<DeleteThemeEventCommand>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<DeleteThemeEventCommand>();

        public async ValueTask<Result> Handle(DeleteThemeEventCommand req, CancellationToken cancellationToken)
        {
            var themeEvent = await db.ThemeEvents.SingleOrDefaultAsync(t => t.Id == req.Id, cancellationToken);
            if (themeEvent == null)
            {
                // If someone tried to remove a theme event that does not exist, might as well just show a thumbs up instead of throwing errors everywhere.
                return new();
            }

            db.ThemeEvents.Remove(themeEvent);
            await db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' deleted theme event '{1}' ({2})", req.UserId, themeEvent.Id, themeEvent.Name);
            return new Result();
        }
    }
}
