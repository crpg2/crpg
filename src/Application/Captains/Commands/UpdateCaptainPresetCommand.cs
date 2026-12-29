using AutoMapper;
using Crpg.Application.Captains.Models;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Common.Services;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LoggerFactory = Crpg.Logging.LoggerFactory;

namespace Crpg.Application.Captains.Commands;

public record UpdateCaptainPresetCommand : IMediatorRequest<CaptainPresetViewModel>
{
    public int UserId { get; init; }
    public int CaptainPresetId { get; init; }
    public CaptainPresetUpdateViewModel Preset { get; init; } = new();

    public class Validator : AbstractValidator<UpdateCaptainPresetCommand>
    {
        public Validator()
        {
            RuleFor(c => c.Preset).SetValidator(new CaptainPresetUpdateViewModel.Validator());
        }
    }

    internal class Handler(ICrpgDbContext db, IMapper mapper, ICaptainPresetService captainPresetService)
        : IMediatorRequestHandler<UpdateCaptainPresetCommand, CaptainPresetViewModel>
    {
        private static readonly ILogger Logger = LoggerFactory.CreateLogger<UpdateCaptainPresetCommand>();

        private readonly ICrpgDbContext _db = db;
        private readonly IMapper _mapper = mapper;
        private readonly ICaptainPresetService _captainPresetService = captainPresetService;

        public async ValueTask<Result<CaptainPresetViewModel>> Handle(UpdateCaptainPresetCommand req, CancellationToken cancellationToken)
        {
            var preset = await _db.CaptainPresets
                .Include(p => p.Items)
                .FirstOrDefaultAsync(p => p.Id == req.CaptainPresetId && p.UserId == req.UserId, cancellationToken);
            if (preset == null)
            {
                return new(CommonErrors.CaptainPresetNotFound(req.UserId, req.CaptainPresetId));
            }

            Error? error = await _captainPresetService.UpdatePresetAsync(_db, preset, req.Preset, cancellationToken);
            if (error != null)
            {
                return new(error);
            }

            await _db.SaveChangesAsync(cancellationToken);

            Logger.LogInformation("User '{0}' updated captain preset '{1}'", req.UserId, preset.Id);
            return new(_mapper.Map<CaptainPresetViewModel>(preset));
        }
    }
}
