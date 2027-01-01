using System.Text.RegularExpressions;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Common.Services;
using Crpg.Application.Items.Models;
using Crpg.Application.Marketplace.Services;
using Crpg.Domain.Entities;
using Crpg.Domain.Entities.ActivityLogs;
using Crpg.Domain.Entities.Battles;
using Crpg.Domain.Entities.Characters;
using Crpg.Domain.Entities.Clans;
using Crpg.Domain.Entities.GameEvents;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Limitations;
using Crpg.Domain.Entities.Marketplace;
using Crpg.Domain.Entities.Notifications;
using Crpg.Domain.Entities.Parties;
using Crpg.Domain.Entities.Quests;
using Crpg.Domain.Entities.Restrictions;
using Crpg.Domain.Entities.Servers;
using Crpg.Domain.Entities.Settlements;
using Crpg.Domain.Entities.Terrains;
using Crpg.Domain.Entities.Users;
using Crpg.Sdk.Abstractions;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Crpg.Application.System.Commands;

public record SeedDataCommand : IMediatorRequest
{
    internal class Handler(ICrpgDbContext db, IItemsSource itemsSource, IApplicationEnvironment appEnv,
        ICharacterService characterService, IExperienceTable experienceTable, ICampaignMap campaignMap,
        ISettlementsSource settlementsSource, IActivityLogService activityLogService, IUserNotificationService userNotificationService, IItemService itemService, IMarketplaceService marketplaceService, IQuestsSource questsSource) : IMediatorRequestHandler<SeedDataCommand>
    {
        private static readonly Dictionary<SettlementType, int> CampaignSettlementDefaultTroops = new()
        {
            // TODO: to const
            [SettlementType.Village] = 1000,
            [SettlementType.Castle] = 4000,
            [SettlementType.Town] = 8000,
        };

        private readonly ICrpgDbContext _db = db;
        private readonly IItemsSource _itemsSource = itemsSource;
        private readonly IApplicationEnvironment _appEnv = appEnv;
        private readonly ICharacterService _characterService = characterService;
        private readonly IExperienceTable _experienceTable = experienceTable;
        private readonly IItemService _itemService = itemService;
        private readonly IMarketplaceService _marketplaceService = marketplaceService;

        private readonly IActivityLogService _activityLogService = activityLogService;
        private readonly IUserNotificationService _userNotificationService = userNotificationService;
        private readonly ICampaignMap _campaignMap = campaignMap;
        private readonly ISettlementsSource _settlementsSource = settlementsSource;
        private readonly IQuestsSource _questsSource = questsSource;

        public async ValueTask<Result> Handle(SeedDataCommand request, CancellationToken cancellationToken)
        {
            await CreateOrUpdateItems(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await CreateOrUpdateQuests(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await CreateOrUpdateSettlements(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            if (_appEnv.Environment == HostingEnvironment.Development)
            {
                await AddDevelopmentData(cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
            }

            return Result.NoErrors;
        }

        private async Task AddDevelopmentData(CancellationToken cancellationToken)
        {
            if (!await _db.Settings.AnyAsync())
            {
                _db.Settings.Add(new()
                {
                    Id = 1,
                    Discord = "https://discord.gg/c-rpg",
                    Steam = "https://steamcommunity.com/sharedfiles/filedetails/?id=2878356589",
                    Patreon = "https://www.patreon.com/crpg",
                    Github = "https://github.com/crpg2/crpg",
                    Reddit = "https://www.reddit.com/r/CRPG_Bannerlord",
                    ModDb = "https://www.moddb.com/mods/crpg",
                    HappyHours = "Eu|00:00|03:59|Europe/Paris,Na|20:00|22:00|America/Chicago",
                });
            }

            User takeo = new()
            {
                PlatformUserId = "76561197987525637",
                Name = "takeo",
                Gold = 30000,
                HeirloomPoints = 2,
                ExperienceMultiplier = 1.09f,
                Role = Role.Admin,
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/2c/2ce4694f06523a2ffad501f5dc30ec7a8008e90e_full.jpg"),
            };
            User namidaka = new()
            {
                PlatformUserId = "76561197979511363",
                Name = "Namidaka",
                Gold = 100000,
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/70/703178fb540263bd30d5b84562b1167985603273_full.jpg"),
            };
            User thradok = new()
            {
                PlatformUserId = "76561198011271387",
                Name = "Thradok Odai",
                Gold = 100000,
                Avatar = new Uri(
                    "https://avatars.cloudflare.steamstatic.com/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"),
            };
            User kinngrimm = new()
            {
                PlatformUserId = "76561197998594278",
                Name = "Kinngrimm",
                Gold = 100000,
                Avatar = new Uri(
                    "https://avatars.cloudflare.steamstatic.com/ed4f240198b8ad5ceebe4fad0160f13c1e0c3a1f_full.jpg"),
            };
            User orle = new()
            {
                PlatformUserId = "76561198016876889",
                Platform = Platform.Steam,
                Name = "orle",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.akamai.steamstatic.com/d51d5155b1a564421c0b3fd5fb7eed7c4474e73d_full.jpg"),
            };
            User orle2 = new()
            {
                PlatformUserId = "76561198966586741",
                Platform = Platform.Steam,
                Name = "orle2",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri("https://avatars.steamstatic.com/159c371d4784cdfc93bad16612778003a573a70b_full.jpg"),
            };
            User vick = new()
            {
                PlatformUserId = "76561197973076266",
                Platform = Platform.Steam,
                Name = "vick.",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.fastly.steamstatic.com/9f4bfcc04b22967cab0b3f3081772642e88cb915_full.jpg"),
            };
            User peeky = new()
            {
                PlatformUserId = "76561199217717055",
                Platform = Platform.Steam,
                Name = "Peeky",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.fastly.steamstatic.com/d2eb4aa487279f3a52a2edac0566fd506cfc597f_full.jpg"),
            };
            User droob = new()
            {
                PlatformUserId = "76561198023558734",
                Platform = Platform.Steam,
                Name = "droob",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.cloudflare.steamstatic.com/2456d3a9f13512fb57d7b02bcf3b1249d662ad16_full.jpg"),
            };
            User kadse = new()
            {
                PlatformUserId = "76561198017779751",
                Platform = Platform.Steam,
                Name = "Kadse",
                Role = Role.Moderator,
                Region = Region.Eu,
                Gold = 100000,
                HeirloomPoints = 2,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.akamai.steamstatic.com/8762690248c6809b0303cc803a1b2dacf3a12cd5_full.jpg"),
            };
            User ladoea = new()
            {
                PlatformUserId = "76561198041553690",
                Platform = Platform.Steam,
                Name = "ladoea",
                Role = Role.Moderator,
                Region = Region.Eu,
                Gold = 100000,
                HeirloomPoints = 2,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.cloudflare.steamstatic.com/d7f24cffe8b7ba1ccdf1ca0d5244883584beb179_full.jpg"),
            };
            User laHire = new()
            {
                PlatformUserId = "76561198012340299",
                Name = "LaHire",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/31/31f7c86313e48dd924c08844f1cb2dd76e542a46_full.jpg"),
                Region = Region.Eu,
            };
            User elmaryk = new()
            {
                PlatformUserId = "76561197972800560",
                Name = "Elmaryk",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/05/059f27b9bdf15392d8b0114d8d106bd430398cf2_full.jpg"),
                Region = Region.Eu,
            };
            User azuma = new()
            {
                PlatformUserId = "76561198081821029",
                Name = "Azuma",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/57/57eab4bf98145304377078d0a3d73dc05d540714_full.jpg"),
                Region = Region.Eu,
            };
            User zorguy = new()
            {
                PlatformUserId = "76561197989897581",
                Name = "Zorguy",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/e1/e12361889a18f7e834447bd96b9389943200f693_full.jpg"),
                Region = Region.Eu,
            };
            User neostralie = new()
            {
                PlatformUserId = "76561197992190847",
                Name = "Neostralie",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/50/50696c5fc162251193044d50e84956a60b9b9750_full.jpg"),
            };
            User ecko = new()
            {
                PlatformUserId = "76561198003849595",
                Name = "Ecko",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/b2/b22b63e50e6148d446735f9d10b53be3dbe8114a_full.jpg"),
            };
            User firebat = new()
            {
                PlatformUserId = "76561198034738782",
                Name = "Firebat",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/80/80cfe380953ec4b9c8c09c36b22278263c47f506_full.jpg"),
            };
            User sellka = new()
            {
                PlatformUserId = "76561197979977620",
                Name = "Sellka",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/bf/bf1a595dea0ac57cfedc0d3156f58c966abc5c63_full.jpg"),
            };
            User leanir = new()
            {
                PlatformUserId = "76561198018585047",
                Name = "Laenir",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/c1/c1eeba83d74ff6be9d9f42ca19fa15616a94dc2d_full.jpg"),
            };
            User opset = new()
            {
                PlatformUserId = "76561198009970770",
                Name = "Opset_the_Grey",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/36/36f6b77d3af6d18563101cea616590ba69b4ec81_full.jpg"),
            };
            User falcom = new()
            {
                PlatformUserId = "76561197963438590",
                Name = "[OdE]Falcom",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ff/ffbc4f2f33a16d764ce9aeb92495c05421738834_full.jpg"),
            };
            User brainfart = new()
            {
                PlatformUserId = "76561198007258336",
                Name = "Brainfart",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/06/06be92280c028dbf83951ccaa7857d1b46f50401_full.jpg"),
                Region = Region.Eu,
            };
            User kiwi = new()
            {
                PlatformUserId = "76561198050263436",
                Name = "Kiwi",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/b1/b1eeebf4b5eaf0d0fd255e7bfd88dddac53a79b7_full.jpg"),
                Region = Region.Eu,
            };
            User ikarooz = new()
            {
                PlatformUserId = "76561198013940874",
                Name = "Ikarooz",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/7f/7fd9de1adbc5a2d7d9f6f43905663051d1f3ad6b_full.jpg"),
                Region = Region.Eu,
            };
            User bryggan = new()
            {
                PlatformUserId = "76561198076068057",
                Name = "Bryggan",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/b7/b7b0ba5b51367b8e667bac7be347c4b194e46c42_full.jpg"),
                Region = Region.Eu,
            };
            User schumetzq = new()
            {
                PlatformUserId = "76561198050714825",
                Name = "Schumetzq",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/02/02fd365a5cd57ab2a09ada405546c7e1732e6e09_full.jpg"),
                Region = Region.Eu,
            };
            User victorhh888 = new()
            {
                PlatformUserId = "76561197968139412",
                Name = "victorhh888",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/90/90fb01f63a3b68a4a6f06208c84cc03250f4786e_full.jpg"),
            };
            User distance = new()
            {
                PlatformUserId = "76561198874880658",
                Name = "远方",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/d1/d18e1efd0df9440d21a820e3f37ebfc57a2b9ed4_full.jpg"),
            };
            User bakhrat = new()
            {
                PlatformUserId = "76561198051386592",
                Name = "bakhrat 22hz",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/f3/f3b2fbe95be2dfe6f3f2d5ceaca04d75a1a81966_full.jpg"),
            };
            User lancelot = new()
            {
                PlatformUserId = "76561198015772903",
                Name = "Lancelot",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/e9/e9cb98a2cd5facedca0982a52eb47f37142c3555_full.jpg"),
            };
            User buddha = new()
            {
                PlatformUserId = "76561198036356550",
                Name = "Buddha.dll",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/7f/7fab01b855c8e9704f0239fa716d182ad96e3ff8_full.jpg"),
            };
            User lerch = new()
            {
                PlatformUserId = "76561197988504032",
                Name = "Lerch_77",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/c0/c0d5345e5592f47aeee066e73f27d884496e75e1_full.jpg"),
            };
            User tjens = new()
            {
                PlatformUserId = "76561197997439945",
                Name = "Tjens",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ce/ce5524c76a12dff71e0c02b3220907597ded1aca_full.jpg"),
            };
            User knitler = new()
            {
                PlatformUserId = "76561198034120910",
                Name = "Knitler",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/a1/a1174ff1fdc31ff8078511e16a73d9caeee4675b_full.jpg"),
            };
            User magnuclean = new()
            {
                PlatformUserId = "76561198044343808",
                Name = "Magnuclean",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/8a/8a7486e99e489a7e1f7ad356ab2dd4892e4e908e_full.jpg"),
            };
            User baronCyborg = new()
            {
                Platform = Platform.EpicGames,
                PlatformUserId = "76561198026044780",
                Name = "Baron Cyborg",
                Region = Region.Eu,
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/58/5838cfcd99e280d82f63d92472d6d5aecebfb812_full.jpg"),
            };
            User manik = new()
            {
                Platform = Platform.Microsoft,
                PlatformUserId = "76561198068833541",
                Name = "Manik",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ed/edf5af17958c09a5bbcb12e352d8fa9560c22aac_full.jpg"),
            };
            User ajroselle = new()
            {
                PlatformUserId = "76561199043634047",
                Name = "ajroselle",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/fe/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"),
            };
            User skrael = new()
            {
                PlatformUserId = "76561197996473259",
                Name = "Skrael",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/95/950f9f3147d4c8530a5072825d01c34ee3f1afa1_full.jpg"),
            };
            User bedo = new()
            {
                PlatformUserId = "76561198068806579",
                Name = "bedo",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ce/ce19953febd356e443567298449acd7284050a83_full.jpg"),
            };
            User lambic = new()
            {
                PlatformUserId = "76561198065010536",
                Name = "Lambic",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/af/af03d6342998e9f6887ac12883279c78edec7272_full.jpg"),
            };
            User sanasar = new()
            {
                PlatformUserId = "76561198038834052",
                Name = "Sanasar",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/38/38b27ecb2cfd536bf553790e425ccd0a4ac9add7_full.jpg"),
            };
            User vlad007 = new()
            {
                PlatformUserId = "76561198007345621",
                Name = "Vlad007",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/fe/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"),
            };
            User canp0g = new()
            {
                PlatformUserId = "76561198099388699",
                Name = "CaNp0G",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/b2/b2dc0e2223189a9ba64377e3be43d0d99442432f_full.jpg"),
            };
            User shark = new()
            {
                PlatformUserId = "76561198035838802",
                Name = "Shark",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ed/edd897e10a88795339e102f3ff88730afd684dd9_full.jpg"),
            };
            User noobAmphetamine = new()
            {
                PlatformUserId = "76561198140492451",
                Name = "NoobamphetaminenoobAmphetamine",
                Region = Region.Eu,
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/fe/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"),
            };
            User mundete = new()
            {
                PlatformUserId = "76561198298979454",
                Name = "Mundete",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/99/994d037cb361b375cf7f34d510664dca959e27d2_full.jpg"),
            };
            User aroyFalconer = new()
            {
                PlatformUserId = "76561198055090640",
                Name = "aroyfalconer",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/fe/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"),
            };
            User insanitoid = new()
            {
                PlatformUserId = "76561198073114187",
                Name = "Insanitoid",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/23/23ca1018e64e454b05b558cbf9cc7d55d1e57fc5_full.jpg"),
            };
            User scarface = new()
            {
                PlatformUserId = "76561198279433049",
                Name = "Scarface",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/7b/7b237d0943aa81b7f0637e46baff7eff9afa48ae_full.jpg"),
            };
            User xDem = new()
            {
                PlatformUserId = "76561197998420060",
                Name = "XDem",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/a1/a15730cb6852a7b3b8109ff70a8ab506ed221ea1_full.jpg"),
            };
            User disorot = new()
            {
                PlatformUserId = "76561198117963151",
                Name = "Disorot",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/7b/7bab1c0d1a1716a7648afdfd987c44bfb58367a8_full.jpg"),
            };
            User ace = new()
            {
                PlatformUserId = "76561198069571271",
                Name = "Ace",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ac/ac7445b35f7e18eebe0d2a728aaad139b0dca3c5_full.jpg"),
            };
            User sagar = new()
            {
                PlatformUserId = "76561198049628859",
                Name = "Sagar",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/01/0190fa213e030bcffdde532705df318f348e8d30_full.jpg"),
            };
            User greenShadow = new()
            {
                PlatformUserId = "76561198239298650",
                Name = "GreenShadow",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/b7/b7f74b4cea3ce894e22890705466741276667e91_full.jpg"),
            };
            User hannibaru = new()
            {
                PlatformUserId = "76561198120421508",
                Name = "Hannibaru",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/af/af69a66c19d409449586fdd863a70ffca5a3924c_full.jpg"),
            };
            User drexx = new()
            {
                PlatformUserId = "76561198010855139",
                Name = "Drexx",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ee/ee56a301d3ec686b77c6d06c7517fbb57065b36b_full.jpg"),
            };
            User xarosh = new()
            {
                PlatformUserId = "76561198089566223",
                Name = "Xarosh",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/bc/bcc1c53ab76da0813e6456264ee6b588b30de7af_full.jpg"),
            };
            User tipsyToby = new()
            {
                PlatformUserId = "76561198084047374",
                Name = "TipsyToby1969",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/1c/1caacc14b003b71ddf09c56675c9462440dcb534_full.jpg"),
            };
            User localAlpha = new()
            {
                PlatformUserId = "76561198204128229",
                Name = "LocalAlpha",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/b5/b5b58ff641803804038c3cb3529904b14bc22b2c_full.jpg"),
            };
            User alex = new()
            {
                PlatformUserId = "76561198049945204",
                Name = "Alex",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/c3/c300efbbcfae57c59095547ad9362c81c9001f07_full.jpg"),
            };
            User kedrynFuel = new()
            {
                PlatformUserId = "76561198124895605",
                Name = "KedrynFuel",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/d9/d94b47877d0f0a0e50f66d80a1de34bfbf94a56f_full.jpg"),
            };
            User luqero = new()
            {
                PlatformUserId = "76561197990543288",
                Name = "LuQeRo",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/ad/adf81333c999516c251df9ca281553d487825f1c_full.jpg"),
            };
            User ilya = new()
            {
                PlatformUserId = "76561198116180462",
                Name = "ilya2106",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/f4/f4b04c6590153ebb1a43c9192627beb07bb613f3_full.jpg"),
            };
            User eztli = new()
            {
                PlatformUserId = "76561197995328883",
                Name = "Eztli",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/97/971a781269e5cd82b76d0cacc138f180bbfbb8d2_full.jpg"),
            };
            User telesto = new()
            {
                PlatformUserId = "76561198021932355",
                Name = "Telesto",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/fe/fef49e7fa7e1997310d705b2a6158ff8dc1cdfeb_full.jpg"),
            };
            User kypak = new()
            {
                PlatformUserId = "76561198133571210",
                Name = "Kypak",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/df/df6e263fe8cd9ec2d1a2a7d61da59d47f23a52cd_full.jpg"),
            };
            User devoidDragon = new()
            {
                PlatformUserId = "76561198018668459",
                Name = "DevoidDragon",
                Avatar = new Uri(
                    "https://steamcdn-a.akamaihd.net/steamcommunity/public/images/avatars/79/79a8119bd2a027755f93872d0d09b959909a0405_full.jpg"),
            };
            User krog = new()
            {
                PlatformUserId = "76561198070447937",
                Name = "krog",
                Gold = 40000,
                Avatar = new Uri(
                    "https://avatars.cloudflare.steamstatic.com/7668d01f842476a42dac041f85c9b336161bdbd0_full.jpg"),
            };
            User enfiol = new()
            {
                PlatformUserId = "76561198000330178",
                Platform = Platform.Steam,
                Name = "enfiol",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.akamai.steamstatic.com/d51d5155b1a564421c0b3fd5fb7eed7c4474e73d_full.jpg"),
            };
            User zorak = new()
            {
                PlatformUserId = "76561197992612019",
                Platform = Platform.Steam,
                Name = "Dr. Hax (Zorak)",
                Role = Role.Admin,
                Gold = 1000000,
                HeirloomPoints = 12,
                ExperienceMultiplier = 1.09f,
                Avatar = new Uri(
                    "https://avatars.fastly.steamstatic.com/a5e502265410b95711111316c47243dfb2993fbf_full.jpg"),
            };

            User[] newUsers =
            {
                takeo, orle, orle2, vick, peeky, droob, baronCyborg, magnuclean, knitler, tjens, lerch, buddha,
                lancelot, bakhrat, distance, victorhh888, schumetzq, bryggan, ikarooz, kiwi, brainfart, falcom,
                opset, leanir, sellka, firebat, ecko, neostralie, zorguy, azuma, elmaryk, namidaka, laHire, manik,
                ajroselle, skrael, bedo, lambic, sanasar, vlad007, canp0g, shark, noobAmphetamine, mundete,
                aroyFalconer, insanitoid, scarface, xDem, disorot, ace, sagar, greenShadow, hannibaru, drexx,
                xarosh, tipsyToby, localAlpha, alex, kedrynFuel, luqero, ilya, eztli, telesto, kypak, devoidDragon,
                krog, thradok, kinngrimm, kadse, ladoea, enfiol, zorak,
            };

            var existingUsers = await _db.Users.ToDictionaryAsync(u => (u.Platform, u.PlatformUserId));
            foreach (var newUser in newUsers)
            {
                if (existingUsers.TryGetValue((newUser.Platform, newUser.PlatformUserId), out var existingUser))
                {
                    _db.Entry(existingUser).State = EntityState.Detached;

                    newUser.Id = existingUser.Id;
                    newUser.Version = existingUser.Version;
                    _db.Users.Update(newUser);
                }
                else
                {
                    _db.Users.Add(newUser);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            UserItem takeoItem1 = new() { User = takeo, ItemId = "crpg_thamaskene_steel_spatha_v1_h3" };
            UserItem takeoItem2 = new() { User = takeo, ItemId = "crpg_winds_fury_v1_h2" };
            UserItem takeoItem3 = new() { User = takeo, ItemId = "crpg_wolf_shoulder_v2_h3" };
            UserItem orleItem1 = new() { User = orle, ItemId = "crpg_armet_h1", PersonalItem = new() };
            UserItem orleItem2 = new() { User = orle, ItemId = "crpg_decorated_scimitar_with_wide_grip_v1_h0", };
            UserItem orleItem3 = new() { User = orle, ItemId = "crpg_thamaskene_steel_spatha_v1_h2" };
            UserItem orleItem4 = new() { User = orle, ItemId = "crpg_decorated_short_spatha_v1_h1" };
            UserItem orleItem5 = new() { User = orle, ItemId = "crpg_scalpel_v1_h0" };
            UserItem orleItem6 = new() { User = orle, ItemId = "crpg_wolf_shoulder_v2_h3" };
            UserItem orleItem7 = new() { User = orle, ItemId = "crpg_battania_fur_boots_v2_h3" };
            UserItem orleItem8 = new() { User = orle, ItemId = "crpg_nordic_leather_cap_v2_h3" };
            UserItem orleItem9 = new() { User = orle, ItemId = "crpg_eastern_wrapped_armguards_v2_h3" };
            UserItem orleItem10 = new() { User = orle, ItemId = "crpg_blacksmith_hammer_v4_h0" };
            UserItem orleItem11 = new() { User = orle, ItemId = "crpg_scythe_v2_h3" };
            UserItem orleItem12 = new() { User = orle, ItemId = "crpg_rondel_v3_h3" };
            UserItem orleItem13 = new() { User = orle, ItemId = "crpg_crossbow_j_v4_h3" };
            UserItem orleItem14 = new() { User = orle, ItemId = "crpg_helping_hand_v4_h2" };
            UserItem orleItem15 = new() { User = orle, ItemId = "crpg_bolt_c_v4_h0" };
            UserItem orleItem16 = new() { User = orle, ItemId = "crpg_wooden_sword_v3_h3" };
            UserItem orleItem17 = new() { User = orle, ItemId = "crpg_basic_imperial_leather_armor_v2_h3" };
            UserItem orleItem18 = new() { User = orle, ItemId = "crpg_wooden_twohander_v3_h0", IsBroken = true };
            UserItem orleItem19 = new() { User = orle, ItemId = "crpg_decorated_scimitar_with_wide_grip_v1_h1" };
            UserItem orleItem20 = new() { User = orle, ItemId = "crpg_14_decor_paltedboots_noble1_v1_h0" };
            UserItem orle2Item1 = new() { User = orle2, ItemId = "crpg_cts_saxon_sword_h2" };
            UserItem orle2Item2 = new() { User = orle2, ItemId = "crpg_ar_horse_armor_c_v3_h3" };
            UserItem orle2Item3 = new() { User = orle2, ItemId = "crpg_mount1_maneuverable_14_v3_h0" };
            UserItem elmarykItem1 = new() { User = elmaryk, ItemId = "crpg_longsword_v3_h3" };
            UserItem elmarykItem2 = new() { User = elmaryk, ItemId = "crpg_avalanche_v2_h2" };
            UserItem laHireItem1 = new() { User = laHire, ItemId = "crpg_iron_cavalry_sword_v1_h1" };
            UserItem laHirekItem2 = new() { User = laHire, ItemId = "crpg_simple_saber_v1_h2" };
            UserItem laHirekItem3 = new() { User = laHire, ItemId = "crpg_steel_round_shield_v4_h0" };
            UserItem vickItem1 = new() { User = vick, ItemId = "crpg_armet_h1" };
            UserItem vickItem2 = new() { User = vick, ItemId = "crpg_decorated_scimitar_with_wide_grip_v1_h0", };
            UserItem vickItem3 = new() { User = vick, ItemId = "crpg_thamaskene_steel_spatha_v1_h2" };
            UserItem vickItem4 = new() { User = vick, ItemId = "crpg_decorated_short_spatha_v1_h1" };
            UserItem vickItem5 = new() { User = vick, ItemId = "crpg_scalpel_v1_h0" };
            UserItem vickItem6 = new() { User = vick, ItemId = "crpg_wolf_shoulder_v2_h3" };
            UserItem vickItem7 = new() { User = vick, ItemId = "crpg_battania_fur_boots_v2_h3" };
            UserItem vickItem8 = new() { User = vick, ItemId = "crpg_nordic_leather_cap_v2_h3" };
            UserItem vickItem9 = new() { User = vick, ItemId = "crpg_eastern_wrapped_armguards_v2_h3" };
            UserItem vickItem10 = new() { User = vick, ItemId = "crpg_blacksmith_hammer_v4_h0" };

            // One of each kind.
            string[] namidakaItemIds =
            [
                "crpg_longdagger_v3_h0", "crpg_short_arming_sword_v1_h0", "crpg_shepherd_axe_v4_h0", "crpg_fullered_western_mace_v3_h0",
                "crpg_war_razor_v2_h0", "crpg_bardiche_v2_h0", "crpg_heavy_blacksmith_hammer_v4_h0",
                "crpg_narrow_long_headed_spear_v2_h0", "crpg_druzhinnik_lance_v2_h0", "crpg_long_hafted_spiked_mace_v4_h0", "crpg_fine_pike_v2_h0",
                "crpg_wide_heater_shield_v5_h0", "crpg_aciv_cts_roman_republic_square_h0",
                "crpg_common_long_bow_v2_h0", "crpg_range_arrows_v2_h0",
                "crpg_crossbow_k_v4_h0", "crpg_bolt_b_v4_h0",
                "crpg_wheellock_v2_h0", "crpg_cla_musket_ammo_h0",
                "crpg_woodland_javelin_v5_h0", "crpg_raider_throwing_axe_v4_h0", "crpg_broad_bladed_throwing_knives_v4_h0", "crpg_throwing_stone_v4_h0",
                "crpg_ba_openhelm2_h0", "crpg_scale_shoulder_armor_v2_h0", "crpg_ranger_mail_v3_h0", "crpg_plated_strip_gauntlets_v2_h0", "crpg_mail_chausses_v2_h0",
                "crpg_mount1_charger_11_v3_h0", "crpg_ar_horse_armor_f_v3_h0",
            ];

            UserItem[] newUserItems =
            [
                takeoItem1, takeoItem2, takeoItem3, orleItem1, orleItem2, orleItem3, orleItem4, orleItem5, orleItem6, orleItem7, orleItem8, orleItem9, orleItem10, orleItem11, orleItem12, orleItem13, orleItem14, orleItem15, orleItem16, orleItem17, orleItem18, orleItem19, orleItem20, orle2Item1, orle2Item2, orle2Item3,
                vickItem1, vickItem2, vickItem3, vickItem4, vickItem5, vickItem6, vickItem7, vickItem8, vickItem9, vickItem10, elmarykItem1, elmarykItem2, laHireItem1, laHirekItem2, laHirekItem3,
                takeoItem1, takeoItem2, orleItem1, orleItem2, orleItem3, orleItem4, orleItem5, orleItem6, orleItem7,
                orleItem8, orleItem9, orleItem10, orleItem11, orleItem12, orleItem13, orleItem14, orleItem15,
                orleItem16, orleItem17, orleItem18, orleItem19,
                vickItem1, vickItem2, vickItem3, vickItem4, vickItem5, vickItem6, vickItem7, vickItem8, vickItem9,
                vickItem10, elmarykItem1, elmarykItem2, laHireItem1, laHirekItem2, laHirekItem3,
                .. namidakaItemIds.Select(id => new UserItem { User = namidaka, ItemId = id }),
            ];

            var existingUserItems = (await _db.UserItems.ToArrayAsync(cancellationToken)).Select(ui => (ui.UserId, ui.ItemId)).ToHashSet();
            foreach (var newUserItem in newUserItems)
            {
                if (!existingUserItems.Contains((newUserItem.User!.Id, newUserItem.ItemId)))
                {
                    _db.UserItems.Add(newUserItem);
                }
            }

            UserItemPreset orlePreset1 = new()
            {
                User = orle,
                Name = "Preset 1",
                Slots =
                [
                    new() { Item = orleItem1.Item, Slot = ItemSlot.Head },
                    new() { Item = orleItem17.Item, Slot = ItemSlot.Body },
                    new() { Item = orleItem2.Item, Slot = ItemSlot.Weapon0 },
                    new() { Item = laHirekItem3.Item, Slot = ItemSlot.Weapon1 },
                    new() { Item = takeoItem2.Item, Slot = ItemSlot.Weapon2 },
                    new() { Item = elmarykItem1.Item, Slot = ItemSlot.Weapon3 },
                ],
            };

            UserItemPreset[] userItemPresets =
            [
                orlePreset1,
            ];

            var existingUserItemPresets = await _db.UserItemPresets.ToDictionaryAsync(pi => pi.Id, cancellationToken);
            foreach (var newUserItemPreset in userItemPresets)
            {
                if (!existingUserItemPresets.ContainsKey(newUserItemPreset.Id))
                {
                    _db.UserItemPresets.Add(newUserItemPreset);
                }
            }

            MarketplaceListing orleMarketplaceListing1 = new()
            {
                Seller = orle,
                Assets = [
                    new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orleItem17, Gold = 100_000 },
                    new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, HeirloomPoints = 3 },
                ],
                GoldFee = 5000,
                CreatedAt = DateTime.UtcNow.AddDays(-1).AddHours(-2),
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orleMarketplaceListing2 = new()
            {
                Seller = orle,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orleItem19, HeirloomPoints = 1 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, Gold = 100_000 },
                ],
                GoldFee = 5000,
                CreatedAt = DateTime.UtcNow.AddDays(-6).AddHours(-23).AddMinutes(-59),
                ExpiresAt = DateTime.UtcNow.AddMinutes(1),
            };

            MarketplaceListing orleMarketplaceListing3 = new()
            {
                Seller = orle,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orleItem17, HeirloomPoints = 1 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, ItemId = orle2Item1.ItemId },
                ],
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orleMarketplaceListing4 = new()
            {
                Seller = orle,
                Assets = [
                    new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orleItem17 },
                    new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, HeirloomPoints = 2, Gold = 100_000 },
                ],
                GoldFee = 5000,
                CreatedAt = DateTime.UtcNow.AddDays(-1).AddHours(-2),
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orle2MarketplaceListing1 = new()
            {
                Seller = orle2,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orle2Item1, HeirloomPoints = 1 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, ItemId = "crpg_basic_imperial_leather_armor_v2_h3", Gold = 20_000 },
                ],
                GoldFee = 1000,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orle2MarketplaceListing2 = new()
            {
                Seller = orle2,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orle2Item2 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, ItemId = "crpg_steel_round_shield_v4_h3" },
                ],
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orle2MarketplaceListing3 = new()
            {
                Seller = orle2,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = orle2Item3, Gold = 10_000 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, ItemId = "crpg_steel_round_shield_v4_h0" },
                ],
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orle2MarketplaceListing4 = new()
            {
                Seller = orle2,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, Gold = 300_000 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested,  HeirloomPoints = 1 },
                ],
                GoldFee = 5000,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing orle2MarketplaceListing5 = new()
            {
                Seller = orle2,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, HeirloomPoints = 1 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, Gold = 300_000 },
                ],
                GoldFee = 5000,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(6),
            };

            MarketplaceListing takeoMarketplaceListing5 = new()
            {
                Seller = takeo,
                Assets = [
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Offered, UserItem = takeoItem3 },
                   new MarketplaceListingAsset { Side = MarketplaceListingAssetSide.Requested, Gold = 300_000 },
                ],
                GoldFee = 5000,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            };

            MarketplaceListing[] marketplaceListings = [
              orleMarketplaceListing1, orleMarketplaceListing2, orleMarketplaceListing3, orleMarketplaceListing4, orle2MarketplaceListing1, orle2MarketplaceListing3, orle2MarketplaceListing4,
              orle2MarketplaceListing5, takeoMarketplaceListing5,
            ];

            var existingMarketplaceListings = await _db.MarketplaceListings.ToDictionaryAsync(pi => pi.Id, cancellationToken);
            foreach (var newMarketplaceListing in marketplaceListings)
            {
                if (!existingMarketplaceListings.ContainsKey(newMarketplaceListing.Id))
                {
                    _db.MarketplaceListings.Add(newMarketplaceListing);
                }
            }

            Restriction takeoRestriction0 = new()
            {
                RestrictedUser = takeo,
                RestrictedByUser = orle,
                Duration = TimeSpan.FromDays(5),
                Type = RestrictionType.Join,
                Reason = "Reason0",
                CreatedAt = DateTime.UtcNow,
            };
            Restriction takeoRestriction1 = new()
            {
                RestrictedUser = takeo,
                RestrictedByUser = orle,
                Duration = TimeSpan.FromDays(5),
                Type = RestrictionType.Join,
                Reason = "Reason1",
                CreatedAt = DateTime.UtcNow,
            };
            Restriction baronCyborgRestriction0 = new()
            {
                RestrictedUser = baronCyborg,
                RestrictedByUser = orle,
                Duration = TimeSpan.FromDays(10),
                Type = RestrictionType.Join,
                Reason = "Reason2",
                CreatedAt = DateTime.UtcNow,
            };
            Restriction orleRestriction0 = new()
            {
                RestrictedUser = orle,
                RestrictedByUser = takeo,
                Duration = TimeSpan.Zero,
                Type = RestrictionType.Join,
                Reason = "INTERNAL REASON: Reason3",
                PublicReason = "PUBLIC REASON: Reason31",
                CreatedAt = DateTime.UtcNow.AddDays(-1),
            };
            Restriction orleRestriction1 = new()
            {
                RestrictedUser = orle,
                RestrictedByUser = takeo,
                Duration = TimeSpan.FromDays(10),
                Type = RestrictionType.Join,
                Reason =
                    "INTERNAL REASON: Lorem ipsum dolor sit amet consectetur adipisicing elit. Placeat deserunt temporibus consectetur perferendis illo cupiditate, dignissimos fugiat commodi, quibusdam necessitatibus mollitia neque, quam voluptatibus rem quas. Libero sapiente ullam aliquid.",
                PublicReason =
                    "PUBLIC REASON: Lorem ipsum dolor sit amet consectetur adipisicing elit. Placeat deserunt temporibus consectetur perferendis illo cupiditate",
                CreatedAt = DateTime.UtcNow,
            };

            Restriction[] newRestrictions =
            {
                takeoRestriction0, takeoRestriction1, baronCyborgRestriction0, orleRestriction0, orleRestriction1,
            };

            _db.Restrictions.RemoveRange(await _db.Restrictions.ToArrayAsync());
            _db.Restrictions.AddRange(newRestrictions);

            Character takeoCharacter0 = new()
            {
                User = takeo,
                Name = takeo.Name,
                Generation = 2,
                Level = 23,
                Experience = _experienceTable.GetExperienceForLevel(23),
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 1,
                            Deaths = 30,
                            Assists = 10,
                            PlayTime = new TimeSpan(10, 7, 5, 20),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 2990, Deviation = 350, Volatility = 0.06f, CompetitiveValue = 2990,
                            },
                        }
                    },
                },
            };
            Character takeoCharacter1 = new()
            {
                User = takeo,
                Name = "totoalala",
                Generation = 0,
                Level = 12,
                Experience = _experienceTable.GetExperienceForLevel(12),
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 2,
                            Deaths = 3,
                            Assists = 6,
                            PlayTime = new TimeSpan(365, 0, 0, 2),
                            GameMode = GameMode.CRPGBattle,
                        }
                    },
                },
            };
            Character takeoCharacter2 = new()
            {
                User = takeo,
                Name = "Retire me",
                Generation = 0,
                Level = 31,
                Experience = _experienceTable.GetExperienceForLevel(31) + 100,
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 2,
                            Deaths = 3,
                            Assists = 6,
                            PlayTime = new TimeSpan(3, 7, 0, 29),
                            GameMode = GameMode.CRPGBattle,
                        }
                    },
                },
            };
            Character namidakaCharacter0 = new()
            {
                User = namidaka,
                Name = "namichar",
                Level = 30,
                Experience = _experienceTable.GetExperienceForLevel(30),
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 1,
                            Deaths = 30,
                            Assists = 10,
                            PlayTime = new TimeSpan(10, 7, 5, 20),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 2400, Deviation = 350, Volatility = 0.06f, CompetitiveValue = 2400,
                            },
                        }
                    },
                },
            };

            Character peekyCharacter0 = new()
            {
                User = peeky,
                Name = "Peeky Soldier",
                Level = 33,
                Generation = 3,
                Experience =
                    _experienceTable.GetExperienceForLevel(33) + (_experienceTable.GetExperienceForLevel(34) -
                                                                  _experienceTable.GetExperienceForLevel(33)) / 2,
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 13,
                            Deaths = 7,
                            Assists = 6,
                            PlayTime = new TimeSpan(365, 0, 0, 20),
                            GameMode = GameMode.CRPGConquest,
                            Rating = new()
                            {
                                Value = 1250, Deviation = 100, Volatility = 100, CompetitiveValue = 1250,
                            },
                        }
                    },
                },
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };

            Character orleCharacter0 = new()
            {
                User = orle,
                Name = "Orle Soldier",
                Level = 33,
                Generation = 3,
                Experience =
                    _experienceTable.GetExperienceForLevel(33) + (_experienceTable.GetExperienceForLevel(34) -
                                                                  _experienceTable.GetExperienceForLevel(33)) / 2,
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 2,
                            Deaths = 3,
                            Assists = 6,
                            PlayTime = new TimeSpan(365, 0, 0, 20),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 1900, Deviation = 100, Volatility = 100, CompetitiveValue = 117.874374f,
                            },
                        }
                    },
                    {
                        new CharacterStatistics
                        {
                            Kills = 2,
                            Deaths = 3,
                            Assists = 6,
                            PlayTime = new TimeSpan(365, 0, 0, 20),
                            GameMode = GameMode.CRPGBattle,
                            Rating = new()
                            {
                                Value = 1590.2802f,
                                Deviation = 48.17802f,
                                Volatility = 0.052170727f,
                                CompetitiveValue = 1415.6268f,
                            },
                        }
                    },
                },
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };

            Character orleCharacter1 = new()
            {
                User = orle,
                Name = "Orle Peasant",
                Level = 25,
                Experience = _experienceTable.GetExperienceForLevel(25) + (_experienceTable.GetExperienceForLevel(26) -
                                                                           _experienceTable.GetExperienceForLevel(25)) /
                    2,
            };
            Character orleCharacter2 = new()
            {
                User = orle,
                Name = "Orle Farmer",
                Level = 25,
                Experience = _experienceTable.GetExperienceForLevel(25) + (_experienceTable.GetExperienceForLevel(26) -
                                                                           _experienceTable.GetExperienceForLevel(25)) /
                    2,
            };
            Character orle2Character0 = new()
            {
                User = orle2,
                Name = "Orle2 Peasant",
                Level = 25,
                Experience = _experienceTable.GetExperienceForLevel(25) + (_experienceTable.GetExperienceForLevel(26) -
                                                                           _experienceTable.GetExperienceForLevel(25)) /
                    2,
            };
            Character vickCharacter0 = new()
            {
                User = vick,
                Name = "vick Soldier",
                Level = 33,
                Generation = 3,
                Experience =
                    _experienceTable.GetExperienceForLevel(33) + (_experienceTable.GetExperienceForLevel(34) -
                                                                  _experienceTable.GetExperienceForLevel(33)) / 2,
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 2,
                            Deaths = 3,
                            Assists = 6,
                            PlayTime = new TimeSpan(365, 0, 0, 20),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 1900, Deviation = 100, Volatility = 100, CompetitiveValue = 1900,
                            },
                        }
                    },
                },
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };
            Character vickCharacter1 = new()
            {
                User = vick,
                Name = "vick Peasant",
                Level = 25,
                Experience = _experienceTable.GetExperienceForLevel(25) + (_experienceTable.GetExperienceForLevel(26) -
                                                                           _experienceTable.GetExperienceForLevel(25)) /
                    2,
            };
            Character droobCharacter0 = new()
            {
                User = droob,
                Name = "Droob Soldier",
                Level = 38,
                Generation = 3,
                Experience = _experienceTable.GetExperienceForLevel(38),
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 1,
                            Deaths = 30,
                            Assists = 10,
                            PlayTime = new TimeSpan(10, 7, 5, 20),
                            GameMode = GameMode.CRPGBattle,
                            Rating = new()
                            {
                                Value = 1500, Deviation = 350, Volatility = 0.06f, CompetitiveValue = 600,
                            },
                        }
                    },
                    {
                        new CharacterStatistics
                        {
                            Kills = 10,
                            Deaths = 0,
                            Assists = 10,
                            PlayTime = new TimeSpan(100, 3, 50, 15),
                            GameMode = GameMode.CRPGConquest,
                            Rating = new()
                            {
                                Value = 1200, Deviation = 100, Volatility = 100, CompetitiveValue = 1200,
                            },
                        }
                    },
                    {
                        new CharacterStatistics
                        {
                            Kills = 133,
                            Deaths = 7,
                            Assists = 0,
                            PlayTime = new TimeSpan(100, 3, 50, 15),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 5000, Deviation = 5, Volatility = 0.05f, CompetitiveValue = 5000,
                            },
                        }
                    },
                },
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };
            Character kadseCharacter0 = new()
            {
                User = kadse,
                Name = "Wario Kadse",
                Level = 33,
                Generation = 3,
                Experience =
                    _experienceTable.GetExperienceForLevel(33) + (_experienceTable.GetExperienceForLevel(34) -
                                                                  _experienceTable.GetExperienceForLevel(33)) / 2,
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 1,
                            Deaths = 30,
                            Assists = 10,
                            PlayTime = new TimeSpan(10, 7, 5, 20),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 50, Deviation = 350, Volatility = 0.06f, CompetitiveValue = 50,
                            },
                        }
                    },
                },
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };
            Character ladoeaCharacter0 = new()
            {
                User = ladoea,
                Name = "ladoea woz ere",
                Level = 33,
                Generation = 3,
                Experience =
                    _experienceTable.GetExperienceForLevel(33) + (_experienceTable.GetExperienceForLevel(34) -
                                                                  _experienceTable.GetExperienceForLevel(33)) / 2,
                Statistics = new List<CharacterStatistics>
                {
                    {
                        new CharacterStatistics
                        {
                            Kills = 1,
                            Deaths = 30,
                            Assists = 10,
                            PlayTime = new TimeSpan(10, 7, 5, 20),
                            GameMode = GameMode.CRPGDuel,
                            Rating = new()
                            {
                                Value = 50, Deviation = 350, Volatility = 0.06f, CompetitiveValue = 50,
                            },
                        }
                    },
                },
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };
            Character zorakCharacter = new()
            {
                User = zorak,
                Name = "Zorak",
                Level = 33,
                Generation = 1,
                Experience = _experienceTable.GetExperienceForLevel(33),
                Characteristics = new CharacterCharacteristics
                {
                    Attributes = new CharacterAttributes { Points = 100 },
                    Skills = new CharacterSkills { Points = 100 },
                },
            };
            Character falcomCharacter0 = new() { User = falcom, Name = falcom.Name, };
            Character victorhh888Character0 = new() { User = victorhh888, Name = victorhh888.Name, };
            Character sellkaCharacter0 = new() { User = sellka, Name = sellka.Name, };
            Character krogCharacter0 = new() { User = krog, Name = krog.Name, };
            Character noobAmphetamineCharacter0 = new() { User = noobAmphetamine, Name = noobAmphetamine.Name, };
            Character baronCyborgCharacter0 = new() { User = baronCyborg, Name = baronCyborg.Name, };
            Character[] newCharacters =
            {
                takeoCharacter0, takeoCharacter1, takeoCharacter2, namidakaCharacter0, peekyCharacter0,
                orleCharacter0, orleCharacter1, orleCharacter2, orle2Character0, droobCharacter0, vickCharacter0,
                vickCharacter1, falcomCharacter0, victorhh888Character0, sellkaCharacter0, krogCharacter0,
                kadseCharacter0, noobAmphetamineCharacter0, baronCyborgCharacter0, ladoeaCharacter0, zorakCharacter,
            };

            var existingCharacters = await _db.Characters.ToDictionaryAsync(c => c.Name);
            foreach (var newCharacter in newCharacters)
            {
                _characterService.ResetCharacterCharacteristics(newCharacter, respecialization: true);

                if (existingCharacters.TryGetValue(newCharacter.Name, out var existingCharacter))
                {
                    _db.Entry(existingCharacter).State = EntityState.Detached;

                    newCharacter.Id = existingCharacter.Id;
                    newCharacter.Version = existingCharacter.Version;
                    _db.Characters.Update(newCharacter);
                }
                else
                {
                    _db.Characters.Add(newCharacter);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            // Ready to join a server, which needs an active character with a weapon.
            namidaka.ActiveCharacterId = namidakaCharacter0.Id;
            if (!await _db.EquippedItems.AnyAsync(ei => ei.CharacterId == namidakaCharacter0.Id, cancellationToken))
            {
                Dictionary<string, ItemSlot> namidakaEquipment = new()
                {
                    ["crpg_ba_openhelm2_h0"] = ItemSlot.Head,
                    ["crpg_scale_shoulder_armor_v2_h0"] = ItemSlot.Shoulder,
                    ["crpg_ranger_mail_v3_h0"] = ItemSlot.Body,
                    ["crpg_plated_strip_gauntlets_v2_h0"] = ItemSlot.Hand,
                    ["crpg_mail_chausses_v2_h0"] = ItemSlot.Leg,
                    ["crpg_short_arming_sword_v1_h0"] = ItemSlot.Weapon0,
                    ["crpg_wide_heater_shield_v5_h0"] = ItemSlot.Weapon1,
                };
                var namidakaItems = await _db.UserItems.Where(ui => ui.UserId == namidaka.Id).ToArrayAsync(cancellationToken);
                _db.EquippedItems.AddRange(namidakaEquipment.Select(e => new EquippedItem
                {
                    CharacterId = namidakaCharacter0.Id,
                    Slot = e.Value,
                    UserItemId = namidakaItems.First(ui => ui.ItemId == e.Key).Id,
                }));
            }

            CharacterLimitations takeoCharacter0Limitations = new()
            {
                Character = takeoCharacter0,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-1).AddMinutes(21),
            };
            CharacterLimitations takeoCharacter1Limitations = new()
            {
                Character = takeoCharacter1,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-2),
            };
            CharacterLimitations takeoCharacter2Limitations = new()
            {
                Character = takeoCharacter2,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-8),
            };
            CharacterLimitations orleCharacter0Limitations = new()
            {
                Character = orleCharacter0,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-8),
            };
            CharacterLimitations orleCharacter1Limitations = new()
            {
                Character = orleCharacter1,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-1).AddMinutes(-30),
            };
            CharacterLimitations orleCharacter2Limitations = new()
            {
                Character = orleCharacter2,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-1).AddMinutes(-30),
            };
            CharacterLimitations kadseCharacter0Limitations = new()
            {
                Character = kadseCharacter0,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-8),
            };
            CharacterLimitations droobCharacter0Limitations = new()
            {
                Character = droobCharacter0,
                LastRespecializeAt = DateTime.UtcNow.AddDays(-8),
            };
            CharacterLimitations[] newCharactersLimitations =
            {
                takeoCharacter0Limitations, takeoCharacter1Limitations, takeoCharacter2Limitations,
                orleCharacter0Limitations, orleCharacter1Limitations, orleCharacter2Limitations,
                kadseCharacter0Limitations, droobCharacter0Limitations,
            };

            var existingCharactersLimitations = await _db.CharacterLimitations.ToDictionaryAsync(l => l.CharacterId);
            foreach (var newCharacterLimitations in newCharactersLimitations)
            {
                if (existingCharactersLimitations.TryGetValue(newCharacterLimitations.Character!.Id,
                        out var existingCharacterLimitations))
                {
                    _db.Entry(existingCharacterLimitations).State = EntityState.Detached;
                    newCharacterLimitations.CharacterId = existingCharacterLimitations.CharacterId;
                    _db.CharacterLimitations.Update(newCharacterLimitations);
                }
                else
                {
                    _db.CharacterLimitations.Add(newCharacterLimitations);
                }
            }

            Clan pecores = new()
            {
                Tag = "PEC",
                PrimaryColor = 4278190318,
                SecondaryColor = 4294957414,
                Name = "Pecores",
                BannerKey = string.Empty,
                Region = Region.Eu,
                Languages = { Languages.Fr, Languages.En, },
            };

            Clan droobClan = new()
            {
                Tag = "TFL",
                PrimaryColor = 4278190318,
                SecondaryColor = 4294957414,
                Name = "The Fancy Lads",
                BannerKey = string.Empty,
                Region = Region.Eu,
                Languages = { Languages.En },
            };

            ClanMember droobMember = new() { User = droob, Clan = droobClan, Role = ClanMemberRole.Leader, };

            ClanMember takeoMember = new() { User = takeo, Clan = pecores, Role = ClanMemberRole.Officer, };
            ClanMember vickMember = new() { User = vick, Clan = pecores, Role = ClanMemberRole.Officer, };
            ClanMember orleMember = new() { User = orle, Clan = pecores, Role = ClanMemberRole.Leader, };
            ClanMember orle2Member = new() { User = orle2, Clan = droobClan, Role = ClanMemberRole.Officer, };

            ClanMember elmarykMember = new() { User = elmaryk, Clan = pecores, Role = ClanMemberRole.Officer, };
            ClanMember laHireMember = new() { User = laHire, Clan = pecores, Role = ClanMemberRole.Member };

            ClanArmoryItem takeoClanArmoryItem1 = new() { UserItem = takeoItem1, Lender = takeoMember };
            ClanArmoryItem takeoClanArmoryItem2 = new() { UserItem = takeoItem2, Lender = takeoMember };
            ClanArmoryItem orleClanArmoryItem1 = new() { UserItem = orleItem1, Lender = orleMember };
            ClanArmoryItem orleClanArmoryItem2 = new() { UserItem = orleItem2, Lender = orleMember };
            ClanArmoryItem orleClanArmoryItem3 = new() { UserItem = orleItem3, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem4 = new() { UserItem = orleItem4, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem5 = new() { UserItem = orleItem5, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem6 = new() { UserItem = orleItem6, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem7 = new() { UserItem = orleItem7, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem8 = new() { UserItem = orleItem8, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem9 = new() { UserItem = orleItem9, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem10 = new() { UserItem = orleItem10, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem11 = new() { UserItem = orleItem11, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem12 = new() { UserItem = orleItem12, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem13 = new() { UserItem = orleItem13, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem14 = new() { UserItem = orleItem14, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem15 = new() { UserItem = orleItem15, Lender = orleMember, };
            ClanArmoryItem orleClanArmoryItem16 = new() { UserItem = orleItem16, Lender = orleMember, };
            ClanArmoryItem elmarykClanArmoryItem1 = new() { UserItem = elmarykItem1, Lender = elmarykMember };
            ClanArmoryItem elmarykClanArmoryItem2 = new() { UserItem = elmarykItem2, Lender = elmarykMember };
            ClanArmoryItem laHireClanArmoryItem1 = new() { UserItem = laHireItem1, Lender = laHireMember };
            ClanArmoryItem laHireClanArmoryItem2 = new() { UserItem = laHirekItem2, Lender = laHireMember, };
            ClanArmoryItem laHireClanArmoryItem3 = new() { UserItem = laHirekItem3, Lender = laHireMember, };

            ClanArmoryItem[] newClanArmoryItems =
            {
                takeoClanArmoryItem1, takeoClanArmoryItem2, orleClanArmoryItem2, orleClanArmoryItem3,
                orleClanArmoryItem4, orleClanArmoryItem5, orleClanArmoryItem6, orleClanArmoryItem7,
                orleClanArmoryItem8, orleClanArmoryItem9, orleClanArmoryItem10, orleClanArmoryItem11,
                orleClanArmoryItem12, orleClanArmoryItem13, orleClanArmoryItem14, orleClanArmoryItem15,
                orleClanArmoryItem16, elmarykClanArmoryItem1, elmarykClanArmoryItem2, laHireClanArmoryItem1,
                laHireClanArmoryItem2, laHireClanArmoryItem3,
            };

            foreach (var newClanArmoryItem in newClanArmoryItems)
            {
                if (!pecores.ArmoryItems.Contains(newClanArmoryItem))
                {
                    pecores.ArmoryItems.Add(newClanArmoryItem);
                }
            }

            ClanArmoryBorrowedItem orleBorrowedItem1 =
                new() { UserItem = laHireClanArmoryItem2.UserItem, Borrower = orleMember };
            ClanArmoryBorrowedItem orleBorrowedItem2 =
                new() { UserItem = laHireClanArmoryItem3.UserItem, Borrower = orleMember };
            ClanArmoryBorrowedItem elmarykBorrowedItem1 =
                new() { UserItem = orleClanArmoryItem2.UserItem, Borrower = elmarykMember };
            ClanArmoryBorrowedItem elmarykBorrowedItem2 =
                new() { UserItem = takeoClanArmoryItem1.UserItem, Borrower = elmarykMember };
            ClanArmoryBorrowedItem laHireBorrowedItem1 =
                new() { UserItem = takeoClanArmoryItem2.UserItem, Borrower = laHireMember };
            ClanArmoryBorrowedItem laHireBorrowedItem2 =
                new() { UserItem = orleClanArmoryItem15.UserItem, Borrower = laHireMember };

            ClanArmoryBorrowedItem[] newClanArmoryBorrowedItems =
            {
                orleBorrowedItem1, orleBorrowedItem2, elmarykBorrowedItem1, elmarykBorrowedItem2,
                laHireBorrowedItem1, laHireBorrowedItem2,
            };

            foreach (var newClanArmoryBorrowedItem in newClanArmoryBorrowedItems)
            {
                if (!pecores.ArmoryBorrowedItems.Contains(newClanArmoryBorrowedItem))
                {
                    pecores.ArmoryBorrowedItems.Add(newClanArmoryBorrowedItem);
                }
            }

            Clan ats = new()
            {
                Tag = "ATS",
                PrimaryColor = 4281348144,
                SecondaryColor = 4281348144,
                Name = "Among The Shadows",
                BannerKey = string.Empty,
                Region = Region.Na,
            };
            Clan legio = new()
            {
                Tag = "LEG",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "Legio",
                BannerKey = string.Empty,
                Region = Region.Eu,
                Languages = { Languages.Es, Languages.En, },
            };
            Clan theGrey = new()
            {
                Tag = "GREY",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "The Grey",
                BannerKey = string.Empty,
                Region = Region.Eu,
                Languages = { Languages.Pl, Languages.En, },
            };
            Clan ode = new()
            {
                Tag = "OdE",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "Ordre de l'étoile",
                BannerKey = string.Empty,
                Region = Region.Eu,
            };
            Clan virginDefenders = new()
            {
                Tag = "VD",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "Virgin Defenders",
                BannerKey = string.Empty,
                Region = Region.Eu,
            };
            Clan randomClan = new()
            {
                Tag = "RC",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "Random Clan",
                BannerKey = string.Empty,
                Region = Region.As,
            };
            Clan abcClan = new()
            {
                Tag = "ABC",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "ABC",
                BannerKey = string.Empty,
                Region = Region.As,
            };
            Clan defClan = new()
            {
                Tag = "DEF",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "DEF",
                BannerKey = string.Empty,
                Region = Region.Na,
            };
            Clan ghiClan = new()
            {
                Tag = "GHI",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "GHI",
                BannerKey = string.Empty,
                Region = Region.Oc,
            };
            Clan jklClan = new()
            {
                Tag = "JKL",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "JKL",
                BannerKey = string.Empty,
                Region = Region.Oc,
            };
            Clan mnoClan = new()
            {
                Tag = "MNO",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "MNO",
                BannerKey = string.Empty,
                Region = Region.Eu,
            };
            Clan pqrClan = new()
            {
                Tag = "PQR",
                PrimaryColor = 1234567,
                SecondaryColor = 890,
                Name = "Plan QR",
                BannerKey = string.Empty,
                Region = Region.Eu,
            };
            Clan[] newClans =
            {
                pecores, ats, legio, theGrey, ode, virginDefenders, randomClan, abcClan, defClan, ghiClan, jklClan,
                mnoClan, pqrClan, droobClan,
            };

            var existingClans = await _db.Clans.ToDictionaryAsync(c => c.Name);
            foreach (var newClan in newClans)
            {
                if (!existingClans.ContainsKey(newClan.Name))
                {
                    _db.Clans.Add(newClan);
                }
            }

            ClanMember neostralieMember = new() { User = neostralie, Clan = pecores, Role = ClanMemberRole.Officer };
            ClanMember azumaMember = new() { User = azuma, Clan = pecores, Role = ClanMemberRole.Member };
            ClanMember zorguyMember = new() { User = zorguy, Clan = pecores, Role = ClanMemberRole.Member };
            ClanMember eckoMember = new() { User = ecko, Clan = ats, Role = ClanMemberRole.Leader };
            ClanMember firebatMember = new() { User = firebat, Clan = ats, Role = ClanMemberRole.Officer };
            ClanMember sellkaMember = new() { User = sellka, Clan = ats, Role = ClanMemberRole.Member };
            ClanMember leanirMember = new() { User = leanir, Clan = legio, Role = ClanMemberRole.Leader, };
            ClanMember opsetMember = new() { User = opset, Clan = theGrey, Role = ClanMemberRole.Leader, };
            ClanMember falcomMember = new() { User = falcom, Clan = ode, Role = ClanMemberRole.Leader, };
            ClanMember brainfartMember =
                new() { User = brainfart, Clan = virginDefenders, Role = ClanMemberRole.Leader };
            ClanMember kiwiMember = new() { User = kiwi, Clan = virginDefenders, Role = ClanMemberRole.Officer };
            ClanMember ikaroozMember = new() { User = ikarooz, Clan = virginDefenders, Role = ClanMemberRole.Member };
            ClanMember brygganMember = new() { User = bryggan, Clan = virginDefenders, Role = ClanMemberRole.Member };
            ClanMember schumetzqMember =
                new() { User = schumetzq, Clan = virginDefenders, Role = ClanMemberRole.Member };
            ClanMember victorhh888Member =
                new() { User = victorhh888, Clan = randomClan, Role = ClanMemberRole.Leader };
            ClanMember distanceMember = new() { User = distance, Clan = randomClan, Role = ClanMemberRole.Officer };
            ClanMember bakhratMember = new() { User = bakhrat, Clan = randomClan, Role = ClanMemberRole.Member };
            ClanMember lancelotMember = new() { User = lancelot, Clan = abcClan, Role = ClanMemberRole.Leader };
            ClanMember buddhaMember = new() { User = buddha, Clan = abcClan, Role = ClanMemberRole.Member };
            ClanMember lerchMember = new() { User = lerch, Clan = defClan, Role = ClanMemberRole.Leader };
            ClanMember tjensMember = new() { User = tjens, Clan = ghiClan, Role = ClanMemberRole.Leader };
            ClanMember knitlerMember = new() { User = knitler, Clan = jklClan, Role = ClanMemberRole.Leader };
            ClanMember magnucleanMember = new() { User = magnuclean, Clan = mnoClan, Role = ClanMemberRole.Leader };
            ClanMember baronCyborgMember = new() { User = baronCyborg, Clan = pqrClan, Role = ClanMemberRole.Leader, };
            ClanMember noobAmphetamineMember =
                new() { User = noobAmphetamine, Clan = pecores, Role = ClanMemberRole.Member };

            ClanMember[] newClanMembers =
            {
                takeoMember, orleMember, orle2Member, vickMember, elmarykMember, neostralieMember, laHireMember,
                azumaMember, zorguyMember, eckoMember, firebatMember, sellkaMember, leanirMember, opsetMember,
                falcomMember, brainfartMember, kiwiMember, ikaroozMember, brygganMember, schumetzqMember,
                victorhh888Member, distanceMember, bakhratMember, lancelotMember, buddhaMember, lerchMember,
                tjensMember, knitlerMember, magnucleanMember, baronCyborgMember, noobAmphetamineMember, droobMember,
            };
            var existingClanMembers = await _db.ClanMembers.ToDictionaryAsync(cm => cm.UserId);
            foreach (var newClanMember in newClanMembers)
            {
                if (!existingClanMembers.ContainsKey(newClanMember.User!.Id))
                {
                    _db.ClanMembers.Add(newClanMember);
                }
            }

            ClanInvitation schumetzqRequestForPecores = new()
            {
                Clan = pecores,
                Invitee = schumetzq,
                Inviter = schumetzq,
                Type = ClanInvitationType.Request,
                Status = ClanInvitationStatus.Pending,
            };
            ClanInvitation victorhh888MemberRequestForPecores = new()
            {
                Clan = pecores,
                Invitee = victorhh888,
                Inviter = victorhh888,
                Type = ClanInvitationType.Request,
                Status = ClanInvitationStatus.Pending,
            };
            ClanInvitation neostralieOfferToBrygganForPecores = new()
            {
                Clan = pecores,
                Inviter = neostralie,
                Invitee = bryggan,
                Type = ClanInvitationType.Offer,
                Status = ClanInvitationStatus.Pending,
            };

            var activityLogUserRewarded =
                _activityLogService.CreateUserRewardedLog(orle.Id, namidaka.Id, 120000, 3, orleItem1.ItemId);
            activityLogUserRewarded.CreatedAt = DateTime.UtcNow.AddDays(-1);

            ActivityLog[] commonActivityLogs =
            [
                _activityLogService.CreateUserCreatedLog(orle.Id),
                _activityLogService.CreateUserDeletedLog(orle.Id),
                _activityLogService.CreateUserRenamedLog(orle.Id, "Salt", "Duke Salt of Savoy"),
                activityLogUserRewarded, _activityLogService.CreateItemBoughtLog(orle.Id, orleItem1.ItemId, 12000),
                _activityLogService.CreateItemSoldLog(orle.Id, orleItem1.ItemId, 12000),
                _activityLogService.CreateItemBrokeLog(orle.Id, orleItem1.ItemId),
                _activityLogService.CreateItemUpgradedLog(orle.Id, orleItem1.ItemId, 2),
                _activityLogService.CreateItemReturnedLog(orle.Id, "crpg_item_1", 1, 1900),
                _activityLogService.CreateCharacterCreatedLog(orle.Id, orleCharacter0.Id),
                _activityLogService.CreateCharacterDeletedLog(orle.Id, orleCharacter0.Id, 13, 36),
                _activityLogService.CreateCharacterRespecializedLog(orle.Id, orleCharacter0.Id, 120000),
                _activityLogService.CreateCharacterRetiredLog(orle.Id, orleCharacter0.Id, 34),
                _activityLogService.CreateCharacterRewardedLog(orle.Id, takeo.Id, 5, 1000000),
            ];

            ActivityLog[] gameServerActivityLogs =
            [
                new() { Type = ActivityLogType.ServerJoined, User = orle },
                new() { Type = ActivityLogType.ChatMessageSent, User = orle, Metadata = { new("message", "Fluttershy is best"), new("instance", "crpg01a"), } },
                new() { Type = ActivityLogType.ChatMessageSent, User = orle, Metadata = { new("message", "No, Rarity the best"), new("instance", "crpg01a"), }, },
                new() { Type = ActivityLogType.ChatMessageSent, User = takeo, CreatedAt = DateTime.UtcNow.AddMinutes(-3), Metadata = { new("message", "Do you get it?"), new("instance", "crpg01a"), }, },
                new() { Type = ActivityLogType.TeamHit, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(+3), Metadata = { new("targetUserId", takeo.Id.ToString()), new("damage", "123"), new("instance", "crpg01a"), }, },
                new() { Type = ActivityLogType.TeamHit, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(+6), Metadata = { new("targetUserId", namidaka.Id.ToString()), new("damage", "333"), new("instance", "crpg01a"), }, },
                new() { Type = ActivityLogType.TeamHitReported, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(+6), Metadata = { new("targetUserId", namidaka.Id.ToString()), new("reportedHits", "333"), new("decayedHits", "111"), new("unreportedHits", "222"), new("onReporterHits", "11"), new("damage", "123"), new("weaponName", "crpg_item_1"), }, },
                new() { Type = ActivityLogType.TeamHitReportedUserKicked, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(+6), Metadata = { new("reportedHits", "333"), new("decayedHits", "111"), new("unreportedHits", "222"), }, },
            ];

            ActivityLog[] characterEarnedActivityLogs =
            [
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-1), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGBattle"), new("experience", "122000"), new("gold", "1244") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-12), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGBattle"), new("experience", "7000"), new("gold", "989") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-15), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGBattle"), new("experience", "32000"), new("gold", "-900") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-25), Metadata = { new("characterId", orleCharacter1.Id.ToString()), new("gameMode", "CRPGDTV"), new("experience", "32000"), new("gold", "1989") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-35), Metadata = { new("characterId", orleCharacter1.Id.ToString()), new("gameMode", "CRPGDTV"), new("experience", "322000"), new("gold", "989") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-11), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGBattle"), new("experience", "1400"), new("gold", "1244") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-23), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGBattle"), new("experience", "200"), new("gold", "-12") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-17), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGBattle"), new("experience", "993310"), new("gold", "133") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-111), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGDTV"), new("experience", "122234"), new("gold", "-1222") } },
                new() { Type = ActivityLogType.CharacterEarned, User = orle, CreatedAt = DateTime.UtcNow.AddMinutes(-112), Metadata = { new("characterId", orleCharacter0.Id.ToString()), new("gameMode", "CRPGDTV"), new("experience", "3111"), new("gold", "-122") } },
            ];

            ActivityLog[] clanActivityLogs =
            [
                _activityLogService.CreateClanApplicationCreatedLog(takeo.Id, 1),
                _activityLogService.CreateClanApplicationCreatedLog(namidaka.Id, 1),
                _activityLogService.CreateClanApplicationCreatedLog(orle.Id, 1),
                _activityLogService.CreateClanApplicationAcceptedLog(orle.Id, 1),
                _activityLogService.CreateClanApplicationDeclinedLog(orle.Id, 1),
                _activityLogService.CreateClanMemberRoleChangeLog(orle.Id, 1, takeo.Id, ClanMemberRole.Officer, ClanMemberRole.Leader),
                _activityLogService.CreateClanMemberLeavedLog(orle.Id, 1),
                _activityLogService.CreateClanMemberKickedLog(orle.Id, 1, takeo.Id),
                _activityLogService.CreateClanCreatedLog(orle.Id, 1),
                _activityLogService.CreateClanDeletedLog(orle.Id, 1),
                _activityLogService.CreateAddItemToClanArmoryLog(takeo.Id, pecores.Id, takeoItem1.Id),
                _activityLogService.CreateRemoveItemFromClanArmoryLog(takeo.Id, pecores.Id, takeoItem1.Id),
                _activityLogService.CreateReturnItemToClanArmoryLog(takeo.Id, pecores.Id, orleItem1.Id),
                _activityLogService.CreateBorrowItemFromClanArmoryLog(takeo.Id, pecores.Id, orleItem1.Id),
            ];

            ActivityLog[] marketplaceActivityLogs =
            [
                _activityLogService.CreateMarketplaceListingCreatedLog(userId: orle.Id, listingId: 121, listingFee: 350, goldFee: 5_000,
                    offer: new() { Gold = 100_000, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item3.Item }),

                _activityLogService.CreateMarketplaceListingCancelledLog(userId: orle.Id, listingId: 125, goldFee: 5_000,
                    offer: new() { Gold = 100_000, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item3.Item }),

                _activityLogService.CreateMarketplaceListingAcceptedLog(buyerId: orle.Id, sellerId: orle2.Id, listingId: 123, goldFee: 10_000,
                    offer: new() { Gold = 0, HeirloomPoints = 1, Item = orle2Item1.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orleItem17.Item }),
                _activityLogService.CreateMarketplaceListingAcceptedLog(buyerId: orle2.Id, sellerId: orle.Id, listingId: 124, goldFee: 5_000,
                    offer: new() { Gold = 100_000, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item3.Item }),

                _activityLogService.CreateMarketplaceListingInvalidatedLog(userId: orle.Id, listingId: 121, goldFee: 5_000,
                    offer: new() { Gold = 100_000, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item3.Item }),

                _activityLogService.CreateMarketplaceListingExpiredLog(userId: orle.Id, listingId: 121, goldFee: 5_000,
                    offer: new() { Gold = 100_000, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item3.Item }),
            ];

            _db.ActivityLogs.RemoveRange(await _db.ActivityLogs.ToArrayAsync(cancellationToken));
            _db.ActivityLogs.AddRange(commonActivityLogs
                    .Concat(gameServerActivityLogs)
                    .Concat(characterEarnedActivityLogs)
                    .Concat(clanActivityLogs)
                    .Concat(marketplaceActivityLogs));

            UserNotification[] orleNotifications =
            [
                _userNotificationService.CreateMarketplaceListingAcceptedToSellerNotification(
                    userId: orle.Id, buyerId: orle2.Id, listingId: 123, goldFee: 10_000,
                    offer: new() { Gold = 0, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item1.Item }),
                _userNotificationService.CreateMarketplaceListingExpiredNotification(
                    userId: orle.Id, listingId: 123, goldFee: 10_000,
                    offer: new() { Gold = 0, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item1.Item }),
                _userNotificationService.CreateMarketplaceListingInvalidatedNotification(
                    userId: orle.Id, listingId: 125, goldFee: 10_000,
                    offer: new() { Gold = 0, HeirloomPoints = 1, Item = orleItem17.Item },
                    request: new() { Gold = 0, HeirloomPoints = 0, Item = orle2Item1.Item }),
                _userNotificationService.CreateUserRewardedToUserNotification(orle.Id, 100, 1, orleItem1.ItemId),
                _userNotificationService.CreateCharacterRewardedToUserNotification(orle.Id, orleCharacter0.Id, 122211),
                _userNotificationService.CreateItemReturnedToUserNotification(orle.Id, orleItem1.ItemId, 2, 1222),
                _userNotificationService.CreateClanApplicationCreatedToOfficersNotification(orle.Id, pecores.Id, takeo.Id),
                _userNotificationService.CreateClanApplicationCreatedToUserNotification(orle.Id, pecores.Id),
                _userNotificationService.CreateClanApplicationAcceptedToUserNotification(orle.Id, pecores.Id),
                _userNotificationService.CreateClanApplicationDeclinedToUserNotification(orle.Id, pecores.Id),
                _userNotificationService.CreateClanMemberRoleChangedToUserNotification(orle.Id, pecores.Id, takeo.Id, ClanMemberRole.Officer, ClanMemberRole.Leader),
                _userNotificationService.CreateClanMemberLeavedToLeaderNotification(orle.Id, pecores.Id, takeo.Id),
                _userNotificationService.CreateClanMemberKickedToExMemberNotification(orle.Id, pecores.Id),
                _userNotificationService.CreateClanArmoryBorrowItemToLenderNotification(orle.Id, pecores.Id, orleItem1.ItemId, takeo.Id),
                _userNotificationService.CreateClanArmoryRemoveItemToBorrowerNotification(orle.Id, pecores.Id, takeoItem1.ItemId, takeo.Id),
            ];

            _db.UserNotifications.RemoveRange(await _db.UserNotifications.ToArrayAsync(cancellationToken));
            _db.UserNotifications.AddRange(orleNotifications);

            var questDefinitions = await _db.QuestDefinitions.ToArrayAsync(cancellationToken);
            _db.UserQuests.RemoveRange(await _db.UserQuests.Where(uq => uq.UserId == orle.Id).ToArrayAsync(cancellationToken));
            var dailyQuests = questDefinitions.Where(q => q.Type == QuestType.Daily).ToArray();
            var weeklyQuests = questDefinitions.Where(q => q.Type == QuestType.Weekly).ToArray();

            List<UserQuest> orleQuests = [];
            for (int i = 0; i < dailyQuests.Length; i++)
            {
                orleQuests.Add(new UserQuest
                {
                    User = orle,
                    QuestDefinition = dailyQuests[i],
                    IsRewardClaimed = i == 2,
                    ExpiresAt = i == 1 ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddDays(1),
                });
            }

            for (int i = 0; i < weeklyQuests.Length; i++)
            {
                orleQuests.Add(new UserQuest
                {
                    User = orle,
                    QuestDefinition = weeklyQuests[i],
                    IsRewardClaimed = i == 2,
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                });
            }

            _db.UserQuests.AddRange(orleQuests);

            GameEvent[] orleGameEvents =
            [
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "OneHandedAxe",
                        [GameEventField.ItemId] = "crpg_one_handed_axe_v2_h0",
                        [GameEventField.HitType] = "Cut",
                        [GameEventField.BodyPart] = "Chest",
                        [GameEventField.Damage] = "60",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-1),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "OneHandedAxe",
                        [GameEventField.ItemId] = "crpg_one_handed_axe_v2_h0",
                        [GameEventField.HitType] = "Cut",
                        [GameEventField.BodyPart] = "Head",
                        [GameEventField.Damage] = "70",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-2),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "OneHandedSword",
                        [GameEventField.ItemId] = "crpg_decorated_scimitar_with_wide_grip_v1_h0",
                        [GameEventField.HitType] = "Cut",
                        [GameEventField.BodyPart] = "Chest",
                        [GameEventField.Damage] = "45",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-3),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "OneHandedSword",
                        [GameEventField.ItemId] = "crpg_thamaskene_steel_spatha_v1_h2",
                        [GameEventField.HitType] = "Cut",
                        [GameEventField.BodyPart] = "Legs",
                        [GameEventField.Damage] = "35",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-4),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "TwoHandedSword",
                        [GameEventField.ItemId] = "crpg_scythe_v2_h3",
                        [GameEventField.HitType] = "Cut",
                        [GameEventField.BodyPart] = "Chest",
                        [GameEventField.Damage] = "85",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-5),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "OneHandedPolearm",
                        [GameEventField.ItemId] = "crpg_short_spear_v1_h0",
                        [GameEventField.HitType] = "Thrust",
                        [GameEventField.BodyPart] = "Chest",
                        [GameEventField.Damage] = "95",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-6),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "Bow",
                        [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0",
                        [GameEventField.HitType] = "Ranged",
                        [GameEventField.BodyPart] = "Head",
                        [GameEventField.Damage] = "80",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-7),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Hit,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "Bow",
                        [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0",
                        [GameEventField.HitType] = "Ranged",
                        [GameEventField.BodyPart] = "Legs",
                        [GameEventField.Damage] = "65",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-8),
                },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-1) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-1).AddMinutes(-20) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-2) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Crossbow", [GameEventField.ItemId] = "crpg_light_crossbow_v1_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-2).AddMinutes(-30) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Crossbow", [GameEventField.ItemId] = "crpg_light_crossbow_v1_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-3) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-3).AddMinutes(-20) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-4) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Crossbow", [GameEventField.ItemId] = "crpg_light_crossbow_v1_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-4).AddMinutes(-40) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-5) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-5).AddMinutes(-30) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Crossbow", [GameEventField.ItemId] = "crpg_light_crossbow_v1_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-6) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-6).AddMinutes(-20) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-7) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Crossbow", [GameEventField.ItemId] = "crpg_light_crossbow_v1_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-7).AddMinutes(-40) },
                new GameEvent { User = orle, Type = GameEventType.Kill, EventData = new Dictionary<GameEventField, string> { [GameEventField.WeaponClass] = "Bow", [GameEventField.ItemId] = "crpg_hunting_bow_v2_h0", [GameEventField.HitType] = "Ranged", [GameEventField.BodyPart] = "Head" }, CreatedAt = DateTime.UtcNow.AddHours(-8) },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Block,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "SmallShield",
                        [GameEventField.ItemId] = "crpg_small_round_shield_v1_h0",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-1).AddMinutes(-10),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Block,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "SmallShield",
                        [GameEventField.ItemId] = "crpg_small_round_shield_v1_h0",
                        [GameEventField.HitType] = "Ranged",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-2).AddMinutes(-10),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Block,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "LargeShield",
                        [GameEventField.ItemId] = "crpg_large_round_shield_v1_h0",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-3).AddMinutes(-10),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Block,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "LargeShield",
                        [GameEventField.ItemId] = "crpg_large_round_shield_v1_h0",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-4).AddMinutes(-10),
                },
                new GameEvent
                {
                    User = orle,
                    Type = GameEventType.Block,
                    EventData = new Dictionary<GameEventField, string>
                    {
                        [GameEventField.WeaponClass] = "OneHandedSword",
                        [GameEventField.ItemId] = "crpg_rondel_v3_h3",
                    },
                    CreatedAt = DateTime.UtcNow.AddHours(-5).AddMinutes(-10),
                },
            ];
            _db.GameEvents.RemoveRange(await _db.GameEvents.Where(e => e.UserId == orle.Id).ToArrayAsync(cancellationToken));
            _db.GameEvents.AddRange(orleGameEvents);

            ClanInvitation[] newClanInvitations = [schumetzqRequestForPecores, victorhh888MemberRequestForPecores, neostralieOfferToBrygganForPecores];

            var existingClanInvitations = await _db.ClanInvitations.ToDictionaryAsync(i => (i.InviteeId, i.InviterId), cancellationToken);
            foreach (var newClanInvitation in newClanInvitations)
            {
                if (!existingClanInvitations.ContainsKey((newClanInvitation.Invitee!.Id,
                        newClanInvitation.Inviter!.Id)))
                {
                    _db.ClanInvitations.Add(newClanInvitation);
                }
            }

            Task<Settlement> GetSettlementByName(string name) =>
                _db.Settlements.FirstAsync(s => s.Name == name && s.Region == Region.Eu);

            var epicrotea = await GetSettlementByName("Epicrotea");
            var mecalovea = await GetSettlementByName("Mecalovea");
            var marathea = await GetSettlementByName("Marathea");
            var stathymos = await GetSettlementByName("Stathymos");
            var gersegosCastle = await GetSettlementByName("Gersegos Castle");
            var dyopalis = await GetSettlementByName("Dyopalis");
            var rhesosCastle = await GetSettlementByName("Rhesos Castle");
            var potamis = await GetSettlementByName("Potamis");
            var carphenion = await GetSettlementByName("Carphenion");
            var ataconiaCastle = await GetSettlementByName("Ataconia Castle");
            var ataconia = await GetSettlementByName("Ataconia");
            var elipa = await GetSettlementByName("Elipa");
            var rhotae = await GetSettlementByName("Rhotae");
            var hertogeaCastle = await GetSettlementByName("Hertogea Castle");
            var hertogea = await GetSettlementByName("Hertogea");
            var nideon = await GetSettlementByName("Nideon");
            var leblenion = await GetSettlementByName("Leblenion");
            var rhemtoil = await GetSettlementByName("Rhemtoil");

            Party orleParty = new()
            {
                User = orle,
                Troops = 1200,
                Gold = 100_000,
                // Position = new Point(118.664627, -110.482864),
                Position = new Point(120.421875, -108.28125),
                // Status = PartyStatus.Idle,
                Status = PartyStatus.IdleInSettlement,
                CurrentSettlement = rhotae,
                Items =
                [
                    new() { Count = 113, ItemId = "crpg_wolf_shoulder_v2_h0" },
                    new() { Count = 111, ItemId = "crpg_scalpel_v1_h0" },
                    new() { Count = 112, ItemId = "crpg_decorated_short_spatha_v1_h0" },
                    new() { Count = 15, ItemId = "crpg_mount1_maneuverable_14_v3_h0" },
                ],
            };
            Party orle2Party = new()
            {
                User = orle2,
                Troops = 100,
                Gold = 5_000,
                Position = new Point(120.113023, -110.418929),
                // Status = PartyStatus.InBattle,
                Status = PartyStatus.Idle,
                Items =
                [
                    new() { Count = 12, ItemId = "crpg_simple_saber_v1_h0" },
                    new() { Count = 2, ItemId = "crpg_eastern_wrapped_armguards_v2_h0" },
                    new() { Count = 1112, ItemId = "crpg_wolf_shoulder_v2_h0" },
                ],
            };
            Party droobParty = new()
            {
                User = droob,
                Troops = 500,
                Position = new Point(121.173023, -111.498929),
                // Status = PartyStatus.InBattle,
                Status = PartyStatus.Idle,
                Items =
                [
                    new() { Count = 212, ItemId = "crpg_armet_h0" },
                ],
            };
            Party namidakaParty = new()
            {
                User = namidaka,
                Troops = 11,
                Position = new Point(135, -99),
                Status = PartyStatus.Idle,
            };
            Party brainfartParty = new()
            {
                User = brainfart,
                Troops = 1000,
                Position = new Point(122.173023, -112.498929),
                Status = PartyStatus.Idle,
            };
            Party kiwiParty = new()
            {
                User = kiwi,
                Troops = 1,
                Position = new Point(142, -90),
                Status = PartyStatus.Idle,
            };
            Party ikaroozParty = new()
            {
                User = ikarooz,
                Troops = 20,
                Position = new Point(130, -102),
                Status = PartyStatus.Idle,
            };
            Party laHireParty = new()
            {
                User = laHire,
                Troops = 20,
                Position = new Point(135, -97),
                Status = PartyStatus.Idle,
            };
            Party brygganParty = new()
            {
                User = bryggan,
                Troops = 1,
                Position = new Point(131, -102),
                Status = PartyStatus.Idle,
            };
            Party elmarykParty = new()
            {
                User = elmaryk,
                Troops = 6,
                Position = new Point(108, -98),
                Status = PartyStatus.Idle,
            };
            Party schumetzqParty = new()
            {
                User = schumetzq,
                Troops = 7,
                Position = new Point(119, -105),
                Status = PartyStatus.Idle,
            };
            Party azumaParty = new()
            {
                User = azuma,
                Troops = 121,
                Position = new Point(106, -112),
                Status = PartyStatus.Idle,
            };
            Party zorguyParty = new()
            {
                User = zorguy,
                Troops = 98,
                Position = new Point(114, -114),
                Status = PartyStatus.Idle,
            };
            Party eckoParty = new()
            {
                User = ecko,
                Troops = 55,
                Position = new Point(117, -112),
                Status = PartyStatus.Idle,
            };
            Party firebatParty = new()
            {
                User = firebat,
                Troops = 29,
                Position = new Point(105, -111),
                Status = PartyStatus.Idle,
            };
            Party laenirParty = new()
            {
                User = leanir,
                Troops = 1,
                Position = new Point(103, -102),
                Status = PartyStatus.Idle,
            };
            Party opsetParty = new()
            {
                User = opset,
                Troops = 1,
                Position = new Point(113, -112),
                Status = PartyStatus.Idle,
            };
            Party falcomParty = new()
            {
                User = falcom,
                Troops = 4,
                Position = epicrotea.Position,
                Status = PartyStatus.IdleInSettlement,
                CurrentSettlement = epicrotea,
            };
            Party victorhh888Party = new()
            {
                User = victorhh888,
                Troops = 9,
                Position = epicrotea.Position,
                Status = PartyStatus.RecruitingInSettlement,
            };
            Party sellkaParty = new()
            {
                User = sellka,
                Troops = 3,
                Position = dyopalis.Position,
                Status = PartyStatus.RecruitingInSettlement,
                CurrentSettlement = dyopalis,
            };
            Party distanceParty = new()
            {
                User = distance,
                Troops = 1,
                Position = rhotae.Position,
                Status = PartyStatus.RecruitingInSettlement,
                CurrentSettlement = rhotae,
            };
            Party bakhratParty = new()
            {
                User = bakhrat,
                Troops = 120,
                Position = rhotae.Position,
                Status = PartyStatus.RecruitingInSettlement,
                CurrentSettlement = rhotae,
            };
            Party lancelotParty = new()
            {
                User = lancelot,
                Troops = 243,
                Position = rhotae.Position,
                Status = PartyStatus.Idle,
                CurrentSettlement = rhotae,
            };
            Party buddhaParty = new()
            {
                User = buddha,
                Troops = 49,
                Position = nideon.Position,
                Status = PartyStatus.IdleInSettlement,
                CurrentSettlement = rhotae,
            };
            Party lerchParty = new()
            {
                User = lerch,
                Troops = 10,
                Position = new Point(107, -102),
                Status = PartyStatus.Idle,
                CurrentSettlement = rhotae,
            };
            Party tjensParty = new()
            {
                User = tjens,
                Troops = 500,
                Position = new Point(112, -93),
                Status = PartyStatus.Idle,
                CurrentSettlement = rhotae,
            };
            Party knitlerParty = new()
            {
                User = knitler,
                Troops = 3,
                Position = new Point(124, -102),
                Status = PartyStatus.Idle,
                CurrentSettlement = rhotae,
            };
            Party magnucleanParty = new()
            {
                User = magnuclean,
                Troops = 100,
                Position = new Point(120, -88),
                Status = PartyStatus.Idle,
                CurrentSettlement = rhemtoil,
            };
            Party baronCyborgParty = new()
            {
                User = baronCyborg,
                Troops = 9,
                Position = new Point(120, -88),
                Status = PartyStatus.Idle,
                CurrentSettlement = mecalovea,
            };
            Party scarfaceParty = new()
            {
                User = scarface,
                Troops = 25,
                Position = new Point(119, -105),
                Status = PartyStatus.Idle,
                CurrentSettlement = hertogeaCastle,
            };
            Party neostralieParty = new()
            {
                User = neostralie,
                Troops = 1,
                Position = new Point(128, -97),
                Status = PartyStatus.Idle,
                CurrentSettlement = potamis,
            };
            Party manikParty = new()
            {
                User = manik,
                Troops = 1,
                Position = new Point(129, -102),
                Status = PartyStatus.Idle,
            };
            Party ajroselleParty = new()
            {
                User = ajroselle,
                Troops = 1,
                Position = new Point(130, -107),
                Status = PartyStatus.Idle,
            };
            Party skraelParty = new()
            {
                User = skrael,
                Troops = 1,
                Position = new Point(126, -93),
                Status = PartyStatus.Idle,
            };
            Party bedoParty = new()
            {
                User = bedo,
                Troops = 300,
                Position = new Point(114, -101),
                Status = PartyStatus.Idle,
            };
            Party lambicParty = new()
            {
                User = lambic,
                Troops = 87,
                Position = new Point(113, -98),
                Status = PartyStatus.Idle,
            };
            Party sanasarParty = new()
            {
                User = sanasar,
                Troops = 21,
                Position = new Point(119, -101),
                Status = PartyStatus.Idle,
            };
            Party vlad007Party = new()
            {
                User = vlad007,
                Troops = 21,
                Position = new Point(119, -101),
                Status = PartyStatus.Idle,
            };
            Party canp0GParty = new()
            {
                User = canp0g,
                Troops = 1,
                Position = rhesosCastle.Position,
                Status = PartyStatus.Idle,
            };
            Party sharkParty = new()
            {
                User = shark,
                Troops = 1,
                Position = new Point(105, -107),
                Status = PartyStatus.Idle,
            };
            Party noobAmphetamineParty = new()
            {
                User = noobAmphetamine,
                Troops = 1,
                Position = new Point(107, -100),
                Status = PartyStatus.Idle,
            };
            Party mundeteParty = new()
            {
                User = mundete,
                Troops = 1,
                Position = new Point(112, -99),
                Status = PartyStatus.Idle,
            };
            Party aroyFalconerParty = new()
            {
                User = aroyFalconer,
                Troops = 1,
                Position = new Point(123, -88),
                Status = PartyStatus.Idle,
            };
            Party insanitoidParty = new()
            {
                User = insanitoid,
                Troops = 1,
                Position = new Point(135, -98),
                Status = PartyStatus.Idle,
            };

            // Users with no party: telesto, kypak, devoidDragon.

            Party[] newParties =
            [
                orleParty, orle2Party, droobParty,
                brainfartParty,
                // brainfartParty, kiwiParty, ikaroozParty, laHireParty, brygganParty, elmarykParty, schumetzqParty,
                // azumaParty, zorguyParty, eckoParty, firebatParty, laenirParty, opsetParty, falcomParty,
                // victorhh888Party, sellkaParty, distanceParty, bakhratParty, lancelotParty, buddhaParty, lerchParty,
                // tjensParty, knitlerParty, magnucleanParty, baronCyborgParty, scarfaceParty, neostralieParty,
                // manikParty, ajroselleParty, skraelParty, bedoParty, lambicParty, sanasarParty, vlad007Party,
                // canp0GParty, sharkParty, noobAmphetamineParty, mundeteParty, aroyFalconerParty, insanitoidParty,
                // namidakaParty, xDemParty, disorotParty, aceParty, sagarParty, greenShadowParty, hannibaruParty,
                // drexxParty, xaroshParty, tipsyTobyParty, localAlphaParty, eztliParty, droobParty, alexParty, luqeroParty, ilyaParty, kedrynFuelParty
            ];

            var existingParties = (await _db.Parties.ToArrayAsync(cancellationToken: cancellationToken))
                .Select(u => u.Id)
                .ToHashSet();
            foreach (var newParty in newParties)
            {
                if (!existingParties.Contains(newParty.User!.Id))
                {
                    _db.Parties.Add(newParty);
                }
            }

            // TODO: FIXME: ...
            rhotae.Owner = orleParty;
            rhotae.OwnerId = orleParty.Id;

            epicrotea.Owner = orle2Party;
            epicrotea.OwnerId = orle2Party.Id;

            List<ItemStack> rhotaeItems =
            [
                new() { ItemId = "crpg_decorated_scimitar_with_wide_grip_v1_h0", Count = 10 },
                new() { ItemId = "crpg_thamaskene_steel_spatha_v1_h2", Count = 110 },
                new() { Count = 13, ItemId = "crpg_wolf_shoulder_v2_h0" },
            ];

            rhotae.Items = rhotaeItems;

            _db.Settlements.Update(epicrotea);

            Battle battle1 = new()
            {
                Phase = BattlePhase.Hiring,
                Region = Region.Eu,
                Position = new Point(148.7421873, -113.3123),
                Fighters =
                {
                    new BattleFighter
                    {
                        Party = orle2Party, Side = BattleSide.Attacker, Commander = true, ParticipantSlots = 1,
                    },
                    new BattleFighter
                    {
                        Party = baronCyborgParty, Side = BattleSide.Attacker, ParticipantSlots = 1,
                    },
                    new BattleFighter
                    {
                        Party = sellkaParty, Side = BattleSide.Defender, Commander = true, ParticipantSlots = 50,
                    },
                },
                MercenaryApplications =
                {
                    new BattleMercenaryApplication
                    {
                        Character = orleCharacter0,
                        Side = BattleSide.Attacker,
                        Status = BattleMercenaryApplicationStatus.Pending,
                        Note = "Lorem ipsum dolor sit amet consectetur.",
                        Wage = 1500,
                    },
                    new BattleMercenaryApplication
                    {
                        Character = orleCharacter0,
                        Side = BattleSide.Defender,
                        Status = BattleMercenaryApplicationStatus.Pending,
                    },
                    new BattleMercenaryApplication
                    {
                        Character = takeoCharacter0,
                        Side = BattleSide.Attacker,
                        Status = BattleMercenaryApplicationStatus.Pending,
                    },
                    new BattleMercenaryApplication
                    {
                        Character = droobCharacter0,
                        Side = BattleSide.Attacker,
                        Status = BattleMercenaryApplicationStatus.Accepted,
                    },
                },
                Participants =
                {
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker, Character = orle2Character0, Type = BattleParticipantType.Party,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker,
                        Character = baronCyborgCharacter0,
                        Type = BattleParticipantType.Party,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender, Character = sellkaCharacter0, Type = BattleParticipantType.Party,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker,
                        Character = kadseCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = peekyCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = namidakaCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = krogCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                },
                SideBriefings =
                {
                    new BattleSideBriefing
                    {
                        Side = BattleSide.Attacker,
                        Note =
                            "Lorem ipsum dolor sit amet consectetur adipisicing elit. Placeat deserunt temporibus consectetur perferendis illo cupiditate. Lorem ipsum dolor sit amet consectetur adipisicing elit. Placeat deserunt temporibus consectetur perferendis illo cupiditate. Lorem ipsum dolor sit amet consectetur adipisicing elit. Placeat deserunt temporibus consectetur perferendis illo cupiditate",
                    },
                },
            };

            Battle battle2 = new()
            {
                Phase = BattlePhase.Hiring,
                Region = Region.Eu,
                Position = new Point(135.115, -95.1328125),
                Fighters =
                {
                    new BattleFighter { Party = orleParty, Side = BattleSide.Attacker, Commander = true },
                    new BattleFighter { Party = orle2Party, Side = BattleSide.Defender, Commander = true },
                },
                Participants =
                {
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker, Character = orleCharacter0, Type = BattleParticipantType.Party,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender, Character = orle2Character0, Type = BattleParticipantType.Party,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker,
                        Character = kadseCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = peekyCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = namidakaCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = krogCharacter0,
                        Type = BattleParticipantType.Mercenary,
                    },
                },
                MercenaryApplications =
                {
                    new BattleMercenaryApplication
                    {
                        Character = droobCharacter0,
                        Side = BattleSide.Attacker,
                        Status = BattleMercenaryApplicationStatus.Pending,
                        Wage = 11111,
                        Note = "Some",
                    },
                },
            };

            Battle siege1 = new()
            {
                Phase = BattlePhase.Hiring,
                Region = Region.Eu,
                Position = epicrotea.Position,
                Fighters =
                {
                    new BattleFighter { Party = baronCyborgParty, Side = BattleSide.Attacker, Commander = true },
                    new BattleFighter { Party = orle2Party, Side = BattleSide.Defender, Commander = true },
                    new BattleFighter { Settlement = epicrotea, Side = BattleSide.Defender },
                },
                Participants =
                {
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker,
                        Character = baronCyborgCharacter0,
                        Type = BattleParticipantType.Party,
                    },
                    new BattleParticipant
                    {
                        Side = BattleSide.Defender,
                        Character = orle2Character0,
                        Type = BattleParticipantType.Party,
                    },
                },
                MercenaryApplications =
                {
                    new BattleMercenaryApplication
                    {
                        Character = orleCharacter0,
                        Side = BattleSide.Defender,
                        Status = BattleMercenaryApplicationStatus.Pending,
                    },
                },
                SideBriefings =
                {
                    new BattleSideBriefing
                    {
                        Side = BattleSide.Defender,
                        Note = "Lorem ipsum dolor sit amet consectetur adipisicing elit. ",
                    },
                },
            };

            Battle siege2 = new()
            {
                Phase = BattlePhase.Hiring,
                Region = Region.Eu,
                Position = hertogea.Position,
                Fighters =
                {
                    new BattleFighter { Party = baronCyborgParty, Side = BattleSide.Attacker, Commander = true },
                    new BattleFighter { Settlement = hertogea, Side = BattleSide.Defender, Commander = true },
                },
                Participants =
                {
                    new BattleParticipant
                    {
                        Side = BattleSide.Attacker,
                        Character = baronCyborgCharacter0,
                        Type = BattleParticipantType.Party,
                    },
                },
            };

            Battle testBattle = new()
            {
                Phase = BattlePhase.Preparation,
                Region = Region.Eu,
                Position = droobParty.Position,
                Fighters =
                {
                    new BattleFighter
                    {
                        Party = orle2Party, Side = BattleSide.Attacker, Commander = true, ParticipantSlots = 50,
                    },
                    new BattleFighter
                    {
                        Party = droobParty, Side = BattleSide.Defender, Commander = true, ParticipantSlots = 50,
                    },
                },
                FighterApplications =
                {
                    // new BattleFighterApplication { Party = orleParty, Side = BattleSide.Attacker, Status = BattleFighterApplicationStatus.Pending },
                },
            };

            // orle2Party.CurrentBattle = testBattle;
            // droobParty.CurrentBattle = testBattle;
            // orleParty.Position = testBattle.Position;
            // orleParty.TargetedBattle = testBattle;

            Battle[] newBattles =
            [
                // battle1, battle2,
                //
                // siege1,
                // siege2,
                // testBattle,
            ];

            _db.Battles.RemoveRange(await _db.Battles.ToArrayAsync());
            _db.Battles.AddRange(newBattles);

            Terrain[] terrains =
            [
                new()
                {
                    Type = TerrainType.ThickForest,
                    Boundary = new Polygon(new LinearRing([
                        new(118.930359, -112.983176), new(119.891274, -114.631516), new(122.164935, -113.670824),
                        new(121.188394, -112.264609), new(118.930359, -112.983176),
                    ])),
                },
                new()
                {
                    Type = TerrainType.SparseForest,
                    Boundary = new Polygon(new LinearRing([
                        new(118.875666, -111.452317), new(118.930359, -112.983176), new(121.188394, -112.264609),
                        new(120.430507, -110.87434), new(118.875666, -111.452317),
                    ])),
                },
            ];

            _db.Terrains.RemoveRange(await _db.Terrains.ToArrayAsync(cancellationToken));
            _db.Terrains.AddRange(terrains);
        }

        private async Task CreateOrUpdateItems(CancellationToken cancellationToken)
        {
            var itemsById = (await _itemsSource.LoadItems()).ToDictionary(i => i.Id);
            var dbItemsById = await _db.Items
                .Include(i => i.Themes)
                .AsSplitQuery()
                .ToDictionaryAsync(i => i.Id, cancellationToken);

            var themesByReworkedItemFamily = dbItemsById.Values
                .Where(i => !itemsById.ContainsKey(i.Id))
                .ToLookup(i => GetBaseIdWithoutVersion(i.BaseId), i => i.Themes);

            foreach (ItemCreation item in itemsById.Values)
            {
                Item itemToCreate = ItemCreationToItem(item);
                if (!dbItemsById.ContainsKey(item.Id))
                {
                    var previousThemes = themesByReworkedItemFamily[GetBaseIdWithoutVersion(item.BaseId)].SelectMany(t => t);
                    itemToCreate.Themes = previousThemes.Distinct().ToList();
                }

                CreateOrUpdateItem(dbItemsById, itemToCreate);
            }

            // Remove items that were deleted from the item source
            foreach (Item dbItem in dbItemsById.Values)
            {
                if (itemsById.ContainsKey(dbItem.Id))
                {
                    continue;
                }

                await _itemService.RefundUserItemsByItemAsync(_db, _activityLogService, _userNotificationService, dbItem.Id, cancellationToken);
                await _marketplaceService.InvalidateListingsByItemIdAsync(_db, _activityLogService, _userNotificationService, dbItem.Id, cancellationToken);

                var itemsToDelete = dbItemsById.Values.Where(i => i.Id == dbItem.Id).ToArray();
                foreach (var i in itemsToDelete)
                {
                    _db.Entry(i).State = EntityState.Deleted;
                }
            }
        }

        /// <summary>Reworking an item gives it a new version suffix (e.g. crpg_voulge_v2 becomes crpg_voulge_v3).</summary>
        private static string GetBaseIdWithoutVersion(string baseId) => Regex.Replace(baseId, @"_v\d+$", string.Empty);

        private void CreateOrUpdateItem(Dictionary<string, Item> dbItemsByMbId, Item item)
        {
            if (dbItemsByMbId.TryGetValue(item.Id, out Item? dbItem))
            {
                item.Enabled = dbItem.Enabled; // Items seed should not overwrite the enabled flag.

                var dbItemEntry = _db.Entry(dbItem);
                dbItemEntry.CurrentValues.SetValues(item);
                // Explicitly modify owned entities because it seems like SetValues is not working for them.
                dbItem.Armor = item.Armor;
                dbItem.Mount = item.Mount;
                dbItem.PrimaryWeapon = item.PrimaryWeapon;
                dbItem.SecondaryWeapon = item.SecondaryWeapon;
                dbItem.TertiaryWeapon = item.TertiaryWeapon;
            }
            else
            {
                // auto disable item
                if (item.Id.StartsWith("crpg_disabled_"))
                {
                    item.Enabled = false;
                }

                // for testing filter by 'isNew' (shop page)
                if (_appEnv.Environment == HostingEnvironment.Development)
                {
                    if (item.Name == "Wooden Twohander")
                    {
                        item.CreatedAt = DateTime.UtcNow.AddDays(-15);
                    }
                }

                _db.Items.Add(item);
            }
        }

        private Item ItemCreationToItem(ItemCreation item)
        {
            Item res = new()
            {
                Id = item.Id,
                BaseId = item.BaseId,
                Name = item.Name,
                Culture = item.Culture,
                Type = item.Type,
                Price = item.Price,
                Weight = item.Weight,
                Tier = item.Tier,
                Rank = item.Rank,
                Requirement = item.Requirement,
                Flags = item.Flags,
                Enabled = true,
            };

            if (item.Armor != null)
            {
                res.Armor = new ItemArmorComponent
                {
                    HeadArmor = item.Armor!.HeadArmor,
                    BodyArmor = item.Armor!.BodyArmor,
                    ArmArmor = item.Armor!.ArmArmor,
                    LegArmor = item.Armor!.LegArmor,
                    MaterialType = item.Armor.MaterialType,
                    FamilyType = item.Armor.FamilyType,
                };
            }

            if (item.Mount != null)
            {
                res.Mount = new ItemMountComponent
                {
                    BodyLength = item.Mount!.BodyLength,
                    ChargeDamage = item.Mount.ChargeDamage,
                    Maneuver = item.Mount.Maneuver,
                    Speed = item.Mount.Speed,
                    HitPoints = item.Mount.HitPoints,
                    FamilyType = item.Mount.FamilyType,
                };
            }

            if (item.Weapons.Count > 0)
            {
                res.PrimaryWeapon = IteamWeaponComponentFromViewModel(item.Weapons[0]);
            }

            if (item.Weapons.Count > 1)
            {
                res.SecondaryWeapon = IteamWeaponComponentFromViewModel(item.Weapons[1]);
            }

            if (item.Weapons.Count > 2)
            {
                res.TertiaryWeapon = IteamWeaponComponentFromViewModel(item.Weapons[2]);
            }

            return res;
        }

        private ItemWeaponComponent IteamWeaponComponentFromViewModel(ItemWeaponComponentViewModel weaponComponent)
        {
            return new()
            {
                Class = weaponComponent.Class,
                ItemUsage = weaponComponent.ItemUsage,
                Accuracy = weaponComponent.Accuracy,
                MissileSpeed = weaponComponent.MissileSpeed,
                StackAmount = weaponComponent.StackAmount,
                Length = weaponComponent.Length,
                Balance = weaponComponent.Balance,
                Handling = weaponComponent.Handling,
                BodyArmor = weaponComponent.BodyArmor,
                Flags = weaponComponent.Flags,
                ThrustDamage = weaponComponent.ThrustDamage,
                ThrustDamageType = weaponComponent.ThrustDamageType,
                ThrustSpeed = weaponComponent.ThrustSpeed,
                SwingDamage = weaponComponent.SwingDamage,
                SwingDamageType = weaponComponent.SwingDamageType,
                SwingSpeed = weaponComponent.SwingSpeed,
            };
        }

        private async Task CreateOrUpdateQuests(CancellationToken cancellationToken)
        {
            var questsById = (await _questsSource.LoadQuests()).ToDictionary(i => i.Id);
            var dbQuestsById = await _db.QuestDefinitions.ToDictionaryAsync(i => i.Id, cancellationToken);

            foreach (QuestDefinition questDefinition in questsById.Values)
            {
                CreateOrUpdateQuest(dbQuestsById, questDefinition);
            }

            // Remove items that were deleted from the item source
            foreach (QuestDefinition dbQuestDefinition in dbQuestsById.Values)
            {
                if (questsById.ContainsKey(dbQuestDefinition.Id))
                {
                    continue;
                }

                var itemsToDelete = dbQuestsById.Values.Where(i => i.Id == dbQuestDefinition.Id).ToArray();
                foreach (var i in itemsToDelete)
                {
                    _db.Entry(i).State = EntityState.Deleted;
                }
            }
        }

        private void CreateOrUpdateQuest(Dictionary<int, QuestDefinition> dbQuestsById, QuestDefinition questDefinition)
        {
            if (dbQuestsById.TryGetValue(questDefinition.Id, out QuestDefinition? dbQuestDefinition))
            {
                var dbQuestEntry = _db.Entry(dbQuestDefinition);
                dbQuestEntry.CurrentValues.SetValues(questDefinition);
            }
            else
            {
                _db.QuestDefinitions.Add(questDefinition);
            }
        }

        private async Task CreateOrUpdateSettlements(CancellationToken cancellationToken)
        {
            var settlementsByName = (await _settlementsSource.LoadCampaignSettlements())
                .ToDictionary(i => i.Name);
            var dbSettlementsByNameRegion = await _db.Settlements
                .ToDictionaryAsync(di => (di.Name, di.Region), cancellationToken);

            foreach (var settlementCreation in settlementsByName.Values)
            {
                foreach (var region in GetRegions())
                {
                    // TODO: if AS and OC share the same map the settlements should be shared equally.
                    if (region == Region.Oc)
                    {
                        continue;
                    }

                    Settlement settlement = new()
                    {
                        Name = settlementCreation.Name,
                        Type = settlementCreation.Type,
                        Culture = settlementCreation.Culture,
                        Region = region,
                        Position =
                            _campaignMap.TranslatePositionForRegion(settlementCreation.Position, Region.Eu, region),
                        Scene = settlementCreation.Scene,
                        Troops = CampaignSettlementDefaultTroops[settlementCreation.Type],
                        Owner = settlementCreation.Owner,
                    };

                    // TODO: hack FIXME: only in dev START
                    // if (_appEnv.Environment == HostingEnvironment.Development)
                    // {
                    //     if (settlement.Name == "Rhotae")
                    //     {
                    //         SettlementItem testitem1 = new() { ItemId = "crpg_14_decor_paltedboots_noble1_v1_h0", Count = 10 };
                    //         var rhotaeItems = new List<SettlementItem>
                    //     {
                    //         testitem1,
                    //     };
                    //         settlement.OwnerId = 2;
                    //         settlement.Items = rhotaeItems;
                    //     }

                    // if (settlement.Name == "Thersenion")
                    //     {
                    //         settlement.OwnerId = 2;
                    //     }

                    // // TODO: hack FIXME: only in dev END
                    // }

                    if (dbSettlementsByNameRegion.TryGetValue((settlement.Name, settlement.Region),
                            out Settlement? dbSettlement))
                    {
                        _db.Entry(dbSettlement).State = EntityState.Detached;

                        settlement.Id = dbSettlement.Id;
                        _db.Settlements.Update(settlement);
                    }
                    else
                    {
                        _db.Settlements.Add(settlement);
                    }
                }
            }

            foreach (var dbSettlement in dbSettlementsByNameRegion.Values)
            {
                if (!settlementsByName.ContainsKey(dbSettlement.Name))
                {
                    _db.Settlements.Remove(dbSettlement);
                }
            }
        }

        private IEnumerable<Region> GetRegions() => Enum.GetValues(typeof(Region)).Cast<Region>();
    }
}
