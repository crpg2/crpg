using System.Reflection;
using Crpg.Application.Common.Behaviors;
using Crpg.Application.Common.Files;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Services;
using Crpg.Application.Marketplace.Services;
using Crpg.Application.Parties.Services;
using Crpg.Application.Quests.Services;
using Crpg.Sdk.Abstractions;
using FluentValidation;
using MaxMind.GeoIP2;
using Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crpg.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services,
        IConfiguration configuration, IApplicationEnvironment appEnv)
    {
        var constants = new FileConstantsSource().LoadConstants();
        ExperienceTable experienceTable = new(constants);
        BattleScheduler campaignBattleScheduler = new();

        services.AddAutoMapper(_ => { }, Assembly.GetExecutingAssembly())
            .AddMediator(o =>
            {
                o.ServiceLifetime = ServiceLifetime.Scoped;
                o.Assemblies = [typeof(DependencyInjection).Assembly];
            })
            .AddTransient(typeof(IPipelineBehavior<,>), typeof(RequestInstrumentationBehavior<,>))
            .AddTransient(typeof(IPipelineBehavior<,>), typeof(RequestValidationBehavior<,>))
            .AddSingleton<IExperienceTable>(experienceTable)
            .AddSingleton<ICaptainPresetService, CaptainPresetService>()
            .AddSingleton<ICharacterService, CharacterService>()
            .AddSingleton<IUserService, UserService>()
            .AddSingleton<ICompetitiveRatingModel, CompetitiveRatingModel>()
            .AddSingleton<IItemService, ItemService>()
            .AddSingleton<IClanService, ClanService>()
            .AddSingleton<IGameModeService, GameModeService>()
            .AddSingleton<IActivityLogService, ActivityLogService>()
            .AddSingleton<IUserNotificationService, UserNotificationService>()
            .AddSingleton<IMetadataService, MetadataService>()
            .AddSingleton<IGameServerStatsService, DatadogGameServerStatsService>()
            .AddSingleton<IPatchNotesService, GithubPatchNotesService>()
            .AddSingleton<IGeoIpService>(CreateGeoIpService())
            .AddSingleton<ICampaignMap, CampaignMap>()
            .AddSingleton<ICampaignSpeedModel, CampaignSpeedModel>()
            .AddSingleton<ICampaignRouting, CampaignRouting>()
            .AddSingleton<IBattleService, BattleService>()
            .AddSingleton<IBattleScheduler>(campaignBattleScheduler)
            .AddSingleton<ICharacterClassResolver, CharacterClassResolver>()
            .AddSingleton<IBattleParticipantDistributionModel, BattleParticipantUniformDistributionModel>()
            .AddSingleton(constants)
            .AddSingleton<IItemsSource, FileItemsSource>()
            .AddSingleton<IQuestsSource, FileQuestsSource>()
            .AddSingleton<ISettlementsSource, FileSettlementsSource>()
            .AddScoped<IPartyTransferOfferValidationService, PartyTransferOfferValidationService>()
            .AddSingleton<IMarketplaceService, MarketplaceService>()
            .AddScoped<IQuestAssignmentService, QuestAssignmentService>()
            .AddScoped<IQuestEvaluationService, QuestEvaluationService>()
            .AddValidatorsFromAssemblyContaining(typeof(DependencyInjection));

        return services;
    }

    private static IGeoIpService CreateGeoIpService()
    {
        const string geoIpDatabasePath = "/usr/share/geoip/GeoLite2-Country.mmdb";
        if (!File.Exists(geoIpDatabasePath))
        {
            return new StubGeoIpService();
        }

        DatabaseReader geoIpDatabase = new(geoIpDatabasePath);
        return new MaxMindGeoIpService(geoIpDatabase);
    }
}
