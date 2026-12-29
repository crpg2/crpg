using AutoMapper;
using Crpg.Application.Captains.Models;
using Crpg.Application.Common;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Common.Services;
using Crpg.Domain.Entities.Captains;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Captains.Commands;

public record CreateCaptainPresetCommand : IMediatorRequest<CaptainPresetViewModel>
{
    public int UserId { get; init; }
    public CaptainPresetUpdateViewModel Preset { get; init; } = new();

    public class Validator : AbstractValidator<CreateCaptainPresetCommand>
    {
        public Validator()
        {
            RuleFor(c => c.Preset).SetValidator(new CaptainPresetUpdateViewModel.Validator());
        }
    }

    internal class Handler(ICrpgDbContext db, IMapper mapper, ICaptainPresetService captainPresetService, Constants constants)
        : IMediatorRequestHandler<CreateCaptainPresetCommand, CaptainPresetViewModel>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<CreateCaptainPresetCommand>();

        private readonly ICrpgDbContext _db = db;
        private readonly IMapper _mapper = mapper;
        private readonly ICaptainPresetService _captainPresetService = captainPresetService;
        private readonly Constants _constants = constants;

        public async ValueTask<Result<CaptainPresetViewModel>> Handle(CreateCaptainPresetCommand req, CancellationToken cancellationToken)
        {
            int presetsCount = await _db.CaptainPresets.CountAsync(p => p.UserId == req.UserId, cancellationToken);
            if (presetsCount >= _constants.CaptainMaxPresets)
            {
                return new(CommonErrors.CaptainPresetLimitReached(req.UserId, _constants.CaptainMaxPresets));
            }

            CaptainPreset preset = new() { UserId = req.UserId };
            Error? error = await _captainPresetService.UpdatePresetAsync(_db, preset, req.Preset, cancellationToken);
            if (error != null)
            {
                return new(error);
            }

            _db.CaptainPresets.Add(preset);
            await _db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' created captain preset '{1}'", req.UserId, preset.Id);
            return new(_mapper.Map<CaptainPresetViewModel>(preset));
        }
    }
}
