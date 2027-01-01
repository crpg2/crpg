using AutoMapper;
using Crpg.Application.Characters.Models;
using Crpg.Application.Common;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Common.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Characters.Commands;

public record UpdateCharacterCharacteristicsCommand : IMediatorRequest<CharacterCharacteristicsViewModel>
{
    public int UserId { get; init; }
    public int CharacterId { get; init; }
    public CharacterCharacteristicsViewModel Characteristics { get; init; } = new();

    internal class Handler(ICrpgDbContext db, IMapper mapper, ICharacterClassResolver characterClassResolver, Constants constants) : IMediatorRequestHandler<UpdateCharacterCharacteristicsCommand, CharacterCharacteristicsViewModel>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<RetireCharacterCommand>();

        private readonly ICrpgDbContext _db = db;
        private readonly IMapper _mapper = mapper;
        private readonly ICharacterClassResolver _characterClassResolver = characterClassResolver;
        private readonly Constants _constants = constants;

        public async ValueTask<Result<CharacterCharacteristicsViewModel>> Handle(UpdateCharacterCharacteristicsCommand req,
            CancellationToken cancellationToken)
        {
            var character = await _db.Characters.FirstOrDefaultAsync(c =>
                c.UserId == req.UserId && c.Id == req.CharacterId, cancellationToken);
            if (character == null)
            {
                return new(CommonErrors.CharacterNotFound(req.CharacterId, req.UserId));
            }

            Error? error = CharacteristicPointsSpender.Spend(character.Characteristics, req.Characteristics, _constants);
            if (error != null)
            {
                return new(error);
            }

            character.Class = _characterClassResolver.ResolveCharacterClass(character.Characteristics);

            await _db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' update characteristics of character '{1}'", req.UserId, req.CharacterId);

            return new(_mapper.Map<CharacterCharacteristicsViewModel>(character.Characteristics));
        }
    }
}
