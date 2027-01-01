using Crpg.Application.Common.Exceptions;
using Crpg.Application.Common.Interfaces;
using Crpg.Domain.Common;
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
using Crpg.Sdk.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Persistence;

public class CrpgDbContext : DbContext, ICrpgDbContext
{
    private readonly IDateTime? _dateTime;

    public CrpgDbContext(DbContextOptions<CrpgDbContext> options)
        : base(options)
    {
    }

    public CrpgDbContext(
        DbContextOptions<CrpgDbContext> options,
        IDateTime dateTime)
        : base(options)
    {
        _dateTime = dateTime;
    }

    public DbSet<User> Users { get; set; } = default!;
    public DbSet<Character> Characters { get; set; } = default!;
    public DbSet<Item> Items { get; set; } = default!;
    public DbSet<UserItem> UserItems { get; set; } = default!;
    public DbSet<UserItemPreset> UserItemPresets { get; set; } = default!;
    public DbSet<UserItemPresetSlot> UserItemPresetSlots { get; set; } = default!;
    public DbSet<CaptainPreset> CaptainPresets { get; set; } = default!;
    public DbSet<CaptainPresetItem> CaptainPresetItems { get; set; } = default!;
    public DbSet<CaptainFormation> CaptainFormations { get; set; } = default!;
    public DbSet<PersonalItem> PersonalItems { get; set; } = default!;
    public DbSet<EquippedItem> EquippedItems { get; set; } = default!;
    public DbSet<CharacterLimitations> CharacterLimitations { get; set; } = default!;
    public DbSet<Restriction> Restrictions { get; set; } = default!;
    public DbSet<Clan> Clans { get; set; } = default!;
    public DbSet<ClanMember> ClanMembers { get; set; } = default!;
    public DbSet<ClanArmoryItem> ClanArmoryItems { get; set; } = default!;
    public DbSet<ClanArmoryBorrowedItem> ClanArmoryBorrowedItems { get; set; } = default!;
    public DbSet<ClanInvitation> ClanInvitations { get; set; } = default!;
    public DbSet<Party> Parties { get; set; } = default!;
    public DbSet<Settlement> Settlements { get; set; } = default!;
    public DbSet<ItemStack> ItemStacks { get; set; } = default!;
    public DbSet<PartyOrder> PartyOrders { get; set; } = default!;
    public DbSet<PartyTransferOffer> PartyTransferOffers { get; set; } = default!;

    public DbSet<Battle> Battles { get; set; } = default!;
    public DbSet<BattleSideBriefing> BattleSideBriefings { get; set; } = default!;
    public DbSet<BattleFighter> BattleFighters { get; set; } = default!;
    public DbSet<BattleFighterApplication> BattleFighterApplications { get; set; } = default!;
    public DbSet<BattleParticipant> BattleParticipants { get; set; } = default!;
    public DbSet<BattleMercenaryApplication> BattleMercenaryApplications { get; set; } = default!;
    public DbSet<MarketplaceListing> MarketplaceListings { get; set; } = default!;
    public DbSet<MarketplaceListingAsset> MarketplaceListingAssets { get; set; } = default!;
    public DbSet<ActivityLog> ActivityLogs { get; set; } = default!;
    public DbSet<GameEvent> GameEvents { get; set; } = default!;
    public DbSet<ActivityLogMetadata> ActivityLogMetadata { get; set; } = default!;
    public DbSet<UserNotification> UserNotifications { get; set; } = default!;
    public DbSet<UserNotificationMetadata> UserNotificationMetadata { get; set; } = default!;
    public DbSet<Terrain> Terrains { get; set; } = default!;
    public DbSet<Setting> Settings { get; set; } = default!;
    public DbSet<QuestDefinition> QuestDefinitions { get; set; } = default!;
    public DbSet<UserQuest> UserQuests { get; set; } = default!;
    public DbSet<WeeklyQuestAssignment> WeeklyQuestAssignments { get; set; } = default!;
    public DbSet<Theme> Themes { get; set; } = default!;
    public DbSet<ThemeEvent> ThemeEvents { get; set; } = default!;

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                // don't override the value if it was already set. Useful for tests
                if (entry.Entity.UpdatedAt == default)
                {
                    entry.Entity.UpdatedAt = _dateTime!.UtcNow;
                }

                if (entry.Entity.CreatedAt == default)
                {
                    entry.Entity.CreatedAt = _dateTime!.UtcNow;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                // don't override the value if it was already set. Useful for tests
                if (!entry.Property(e => e.UpdatedAt).IsModified)
                {
                    entry.Entity.UpdatedAt = _dateTime!.UtcNow;
                }
            }
        }

        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException e)
        {
            throw new ConflictException(e);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrpgDbContext).Assembly);
        // Ensure that the PostGIS extension is installed.
        modelBuilder.HasPostgresExtension("postgis");
    }
}
