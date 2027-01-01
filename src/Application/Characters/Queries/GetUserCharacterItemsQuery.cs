using AutoMapper;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Items.Models;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Application.Characters.Queries;

public record GetUserCharacterItemsQuery : IMediatorRequest<IList<EquippedItemViewModel>>
{
    public int CharacterId { get; init; }
    public int UserId { get; init; }

    internal class Handler : IMediatorRequestHandler<GetUserCharacterItemsQuery, IList<EquippedItemViewModel>>
    {
        private readonly ICrpgDbContext _db;
        private readonly IMapper _mapper;

        public Handler(ICrpgDbContext db, IMapper mapper)
        {
            _db = db;
            _mapper = mapper;
        }

        public async ValueTask<Result<IList<EquippedItemViewModel>>> Handle(GetUserCharacterItemsQuery req, CancellationToken cancellationToken)
        {
            var character = await _db.Characters
                .AsNoTracking()
                .AsSplitQuery()
                .Include(c => c.EquippedItems)
                    .ThenInclude(ei => ei.UserItem!.Item)
                        .ThenInclude(i => i!.Themes)
                .Include(c => c.EquippedItems)
                    .ThenInclude(ei => ei.UserItem!.PersonalItem)
                .FirstOrDefaultAsync(c => c.Id == req.CharacterId && c.UserId == req.UserId, cancellationToken);

            return character == null
                ? new(CommonErrors.CharacterNotFound(req.CharacterId, req.UserId))
                : new(_mapper.Map<IList<EquippedItemViewModel>>(character.EquippedItems));
        }
    }
}
