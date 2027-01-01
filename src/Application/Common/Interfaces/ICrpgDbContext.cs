using Crpg.Domain.Entities.ActivityLogs;
using Crpg.Domain.Entities.Battles;
using Crpg.Domain.Entities.Captains;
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
using Crpg.Domain.Entities.Settings;
using Crpg.Domain.Entities.Settlements;
using Crpg.Domain.Entities.Terrains;
using Crpg.Domain.Entities.Themes;
using Crpg.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Crpg.Application.Common.Interfaces;

public interface ICrpgDbContext
{
    DbSet<User> Users { get; }
    DbSet<Character> Characters { get; }
    DbSet<Item> Items { get; }
    DbSet<UserItem> UserItems { get; }
    DbSet<UserItemPreset> UserItemPresets { get; }
    DbSet<UserItemPresetSlot> UserItemPresetSlots { get; }
    DbSet<CaptainPreset> CaptainPresets { get; }
    DbSet<CaptainPresetItem> CaptainPresetItems { get; }
    DbSet<CaptainFormation> CaptainFormations { get; }
    DbSet<PersonalItem> PersonalItems { get; }
    DbSet<EquippedItem> EquippedItems { get; }
    DbSet<CharacterLimitations> CharacterLimitations { get; }
    DbSet<Restriction> Restrictions { get; }
    DbSet<Clan> Clans { get; }
    DbSet<ClanMember> ClanMembers { get; }
    DbSet<ClanArmoryItem> ClanArmoryItems { get; }
    DbSet<ClanArmoryBorrowedItem> ClanArmoryBorrowedItems { get; }
    DbSet<ClanInvitation> ClanInvitations { get; }
    DbSet<Party> Parties { get; }
    DbSet<Settlement> Settlements { get; }
    DbSet<ItemStack> ItemStacks { get; }
    DbSet<PartyOrder> PartyOrders { get; }
    DbSet<PartyTransferOffer> PartyTransferOffers { get; }

    DbSet<Battle> Battles { get; }
    DbSet<BattleSideBriefing> BattleSideBriefings { get; }
    DbSet<BattleFighter> BattleFighters { get; }
    DbSet<BattleFighterApplication> BattleFighterApplications { get; }
    DbSet<BattleParticipant> BattleParticipants { get; }
    DbSet<BattleMercenaryApplication> BattleMercenaryApplications { get; }
    DbSet<MarketplaceListing> MarketplaceListings { get; }
    DbSet<MarketplaceListingAsset> MarketplaceListingAssets { get; }
    DbSet<ActivityLog> ActivityLogs { get; set; }
    DbSet<GameEvent> GameEvents { get; set; }
    DbSet<ActivityLogMetadata> ActivityLogMetadata { get; set; }
    DbSet<UserNotification> UserNotifications { get; set; }
    DbSet<Terrain> Terrains { get; }
    DbSet<UserNotificationMetadata> UserNotificationMetadata { get; set; }
    DbSet<Setting> Settings { get; set; }
    DbSet<QuestDefinition> QuestDefinitions { get; set; }
    DbSet<UserQuest> UserQuests { get; set; }
    DbSet<WeeklyQuestAssignment> WeeklyQuestAssignments { get; set; }
    DbSet<Theme> Themes { get; set; }
    DbSet<ThemeEvent> ThemeEvents { get; set; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
