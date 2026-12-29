using AutoMapper;
using Crpg.Application.Captains.Models;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Application.Captains.Queries;

public record GetCaptainFormationsQuery : IMediatorRequest<IList<CaptainFormationViewModel>>
{
    public int UserId { get; init; }

    internal class Handler(ICrpgDbContext db, IMapper mapper) : IMediatorRequestHandler<GetCaptainFormationsQuery, IList<CaptainFormationViewModel>>
    {
        private readonly ICrpgDbContext _db = db;
        private readonly IMapper _mapper = mapper;

        public async ValueTask<Result<IList<CaptainFormationViewModel>>> Handle(GetCaptainFormationsQuery req, CancellationToken cancellationToken)
        {
            var formations = await _db.CaptainFormations
                .AsNoTracking()
                .Where(f => f.UserId == req.UserId)
                .OrderBy(f => f.Number)
                .ToArrayAsync(cancellationToken);
            return new(_mapper.Map<IList<CaptainFormationViewModel>>(formations));
        }
    }
}
