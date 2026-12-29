using AutoMapper;
using Crpg.Application.Captains.Models;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Application.Captains.Queries;

public record GetCaptainPresetsQuery : IMediatorRequest<IList<CaptainPresetViewModel>>
{
    public int UserId { get; init; }

    internal class Handler(ICrpgDbContext db, IMapper mapper) : IMediatorRequestHandler<GetCaptainPresetsQuery, IList<CaptainPresetViewModel>>
    {
        private readonly ICrpgDbContext _db = db;
        private readonly IMapper _mapper = mapper;

        public async ValueTask<Result<IList<CaptainPresetViewModel>>> Handle(GetCaptainPresetsQuery req, CancellationToken cancellationToken)
        {
            // Items that were traded or given back to the clan armory since are left out.
            var presets = await _db.CaptainPresets
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Items.Where(i =>
                        i.UserItem!.UserId == req.UserId || i.UserItem.ClanArmoryBorrowedItem!.BorrowerUserId == req.UserId))
                    .ThenInclude(i => i.UserItem!.Item)
                .Include(p => p.Items)
                    .ThenInclude(i => i.UserItem!.PersonalItem)
                .Where(p => p.UserId == req.UserId)
                .OrderBy(p => p.Id)
                .ToArrayAsync(cancellationToken);
            return new(_mapper.Map<IList<CaptainPresetViewModel>>(presets));
        }
    }
}
