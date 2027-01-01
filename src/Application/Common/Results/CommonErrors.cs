using Crpg.Domain.Entities.Battles;
using Crpg.Domain.Entities.Clans;
using Crpg.Domain.Entities.Items;
using Crpg.Domain.Entities.Parties;
using Crpg.Domain.Entities.Users;

namespace Crpg.Application.Common.Results;

internal static class CommonErrors
{
    public static Error ApplicationClosed(int applicationId) => new(ErrorType.NotFound, ErrorCode.ApplicationClosed)
    {
        Title = "Application is closed",
        Detail = $"Application with id '{applicationId}' is closed",
    };

    public static Error ApplicationNotFound(int applicationId) => new(ErrorType.Validation, ErrorCode.ApplicationNotFound)
    {
        Title = "Application was not found",
        Detail = $"Application with id '{applicationId}' was not found",
    };

    public static Error ApplicationAlreadyExist(int applicationId) => new(ErrorType.Validation, ErrorCode.ApplicationAlreadyExist)
    {
        Title = "Application already exist",
        Detail = $"Application with id '{applicationId}' already exist",
    };

    public static Error BattleMercenaryAlreadyExist(BattleSide side, BattleSide existSide) => new(ErrorType.Validation, ErrorCode.BattleMercenaryAlreadyExist)
    {
        Title = "You are already applied for the other side",
        Detail = $"You want to apply up for side '{side}', but you are already applied for side '{existSide}'",
    };

    public static Error BattleInvalidPhase(int battleId, BattlePhase phase) => new(ErrorType.Validation, ErrorCode.BattleInvalidPhase)
    {
        Title = "Cannot perform action during this battle phase",
        Detail = $"Cannot perform action when battle with id '{battleId}' is in phase '{phase}'",
    };

    public static Error BattleNotFound(int battleId) => new(ErrorType.NotFound, ErrorCode.BattleNotFound)
    {
        Title = "Battle was not found",
        Detail = $"Battle with id '{battleId}' was not found",
    };

    public static Error BattleTooFar(int battleId) => new(ErrorType.Validation, ErrorCode.BattleTooFar)
    {
        Title = "Battle is too far",
        Detail = $"Battle with id '{battleId}' is too far to perform the requested action",
    };

    public static Error BattleParticipantSlotsExceeded(int battleId, BattleSide side, int totalSlots) => new(ErrorType.Validation, ErrorCode.BattleParticipantSlotsExceeded)
    {
        Title = "The number of participants in the battle has been exceeded",
        Detail = $"The number of participants in the battle with id '{battleId}' for side '{side}' has been exceeded. Limit '{totalSlots}'",
    };

    public static Error CaptainPresetLimitReached(int userId, int limit) => new(ErrorType.Validation, ErrorCode.CaptainPresetLimitReached)
    {
        Title = "Captain preset limit was reached",
        Detail = $"User with id '{userId}' can't have more than {limit} captain presets",
    };

    public static Error CaptainPresetNotFound(int userId, int captainPresetId) => new(ErrorType.NotFound, ErrorCode.CaptainPresetNotFound)
    {
        Title = "Captain preset was not found",
        Detail = $"Captain preset with id '{captainPresetId}' was not found for user '{userId}'",
    };

    public static Error CharacterForTournament(int characterId) => new(ErrorType.Validation, ErrorCode.CharacterForTournament)
    {
        Title = "Character is for tournament",
        Detail = $"Cannot perform this action on character with id '{characterId}' as it's only a character for tournaments",
    };

    public static Error CharacterForTournamentNotFound() => new(ErrorType.Validation, ErrorCode.CharacterForTournamentNotFound)
    {
        Title = "Character for tournament was not found",
        Detail = "The user has not set any character for tournament",
    };

    public static Error CharacterGenerationRequirement(int characterId, int userId, int req) => new(ErrorType.NotFound, ErrorCode.CharacterGenerationRequirement)
    {
        Title = "Character generation requirement not met",
        Detail = $"Character with id '{characterId}' for user with id '{userId}' should be of generation {req} to perform this action",
    };

    public static Error CharacterLevelRequirementNotMet(int requiredLevel, int actualLevel) => new(ErrorType.Validation, ErrorCode.CharacterLevelRequirementNotMet)
    {
        Title = "Unmet level requirement",
        Detail = $"Level {requiredLevel} is required but the character is {actualLevel}",
    };

    public static Error CharacterNotFound(int characterId, int userId) => new(ErrorType.NotFound, ErrorCode.CharacterNotFound)
    {
        Title = "Character was not found",
        Detail = $"Character with id '{characterId}' for user with id '{userId}' was not found",
    };

    public static Error CharacterRecentlyCreated(int userId) => new(ErrorType.Forbidden, ErrorCode.CharacterRecentlyCreated)
    {
        Title = "A character was already recently created",
        Detail = $"User {userId} created another character recently and can't create a new one after some time",
    };

    public static Error CharacteristicDecreased() => new(ErrorType.Validation, ErrorCode.CharacteristicDecreased)
    {
        Title = "A characteristic was decreased when it is not allowed",
    };

    public static Error ClanInvitationClosed(int clanInvitationId, ClanInvitationStatus status) => new(ErrorType.NotFound, ErrorCode.ClanInvitationClosed)
    {
        Title = "Clan invitation was closed",
        Detail = $"Clan invitation with id '{clanInvitationId}' has status '{status}'",
    };

    public static Error ClanInvitationNotFound(int clanInvitationId) => new(ErrorType.NotFound, ErrorCode.ClanInvitationNotFound)
    {
        Title = "Clan invitation was not found",
        Detail = $"Clan invitation with id '{clanInvitationId}' was not found",
    };

    public static Error ClanMemberRoleNotMet(int userId, ClanMemberRole expectedRole, ClanMemberRole actualRole) =>
        new(ErrorType.Forbidden, ErrorCode.ClanMemberRoleNotMet)
        {
            Title = "Unmet clan member role restriction",
            Detail = $"Role '{expectedRole}' was expected but member with id '{userId}' is '{actualRole}'",
        };

    public static Error ClanNameAlreadyUsed(string clanName) => new(ErrorType.Validation, ErrorCode.ClanNameAlreadyUsed)
    {
        Title = "Clan name is already used",
        Detail = $"Clan name '{clanName}' is already used",
    };

    public static Error ClanNeedLeader(int clanId) => new(ErrorType.Validation, ErrorCode.ClanNeedLeader)
    {
        Title = "A clan needs a leader",
        Detail = $"Clan with id '{clanId}' needs a leader",
    };

    public static Error ClanNotFound(int clanId) => new(ErrorType.NotFound, ErrorCode.ClanNotFound)
    {
        Title = "Clan was not found",
        Detail = $"Clan with id '{clanId}' was not found",
    };

    public static Error ClanLeaderNotFound(int clanId) => new(ErrorType.NotFound, ErrorCode.ClanLeaderFound)
    {
        Title = "Clan leader was not found",
        Detail = $"Clan leader with clanId '{clanId}' was not found",
    };

    public static Error ClanTagAlreadyUsed(string clanTag) => new(ErrorType.Validation, ErrorCode.ClanTagAlreadyUsed)
    {
        Title = "Clan tag is already used",
        Detail = $"Clan tag '{clanTag}' is already used",
    };

    public static Error FighterNotACommander(int fighterId, int battleId) => new(ErrorType.Validation, ErrorCode.FighterNotACommander)
    {
        Title = "Fighter is not a commander in the battle",
        Detail = $"Fighter with id '{fighterId} is not a commander of the battle with id '{battleId}'",
    };

    public static Error FighterNotFound(int fighterId, int battleId) => new(ErrorType.NotFound, ErrorCode.FighterNotFound)
    {
        Title = "Fighter was not found in the battle",
        Detail = $"Fighter with id '{fighterId} was not found in the battle with id '{battleId}'",
    };

    public static Error BattleParticipantNotFound(int battleParticipantId, int battleId) => new(ErrorType.NotFound, ErrorCode.BattleParticipantNotFound)
    {
        Title = "Battle participant was not found",
        Detail = $"Battle participant with id '{battleParticipantId}' was not found in the battle with id '{battleId}'",
    };

    public static Error PartyFighter(int partyId, int battleId) => new(ErrorType.Validation, ErrorCode.PartyFighter)
    {
        Title = "Party is a fighter in this battle",
        Detail = $"Cannot performed the requested action because the party with id '{partyId}' is a fighter in" +
                 $" the battle with id '{battleId}'",
    };

    public static Error PartyInBattle(int partyId) => new(ErrorType.Validation, ErrorCode.PartyInBattle)
    {
        Title = "Party is in a battle",
        Detail = $"Cannot performed the requested action while party with id '{partyId}' is in a battle",
    };

    public static Error PartyNotAFighter(int partyId, int battleId) => new(ErrorType.Validation, ErrorCode.PartyNotAFighter)
    {
        Title = "Party is not a fighter in the battle",
        Detail = $"Party with id '{partyId} is not a fighter of the battle with id '{battleId}'",
    };

    public static Error PartyNotEnoughTroops(int partyId) => new(ErrorType.Validation, ErrorCode.PartyNotEnoughTroops)
    {
        Title = "Party doesn't have enough troops",
        Detail = $"Party with id '{partyId} doesn't have enough troops",
    };

    public static Error PartyNotFound(int partyId) => new(ErrorType.NotFound, ErrorCode.PartyNotFound)
    {
        Title = "Party was not found",
        Detail = $"Party with id '{partyId}' was not found",
    };

    public static Error PartyNotInASettlement(int partyId) => new(ErrorType.Validation, ErrorCode.PartyNotInASettlement)
    {
        Title = "Party is not in a settlement",
        Detail = $"Party with id '{partyId}' is not in a settlement",
    };

    public static Error PartyNotInSight(int partyId) => new(ErrorType.Validation, ErrorCode.PartyNotInSight)
    {
        Title = "Party is not in sight",
        Detail = $"Party with id '{partyId}' is too far to be in sight",
    };

    public static Error PartyNotSettlementOwner(int partyId, int settlementId) => new(ErrorType.Forbidden, ErrorCode.PartyNotSettlementOwner)
    {
        Title = "Party is not the settlement owner",
        Detail = $"Party with id '{partyId}' is not of the owner of settlement with id '{settlementId}",
    };

    public static Error PartiesNotOnTheSameSide(int partyId1, int partyId2, int battleId) =>
        new(ErrorType.Validation, ErrorCode.PartiesNotOnTheSameSide)
        {
            Title = "Parties are not on the same side of the battle",
            Detail = $"Parties with ids '{partyId1}' and '{partyId2}' are not in the side in the battle with id '{battleId}'",
        };

    public static Error PendingBattleFighterApplicationNotExist(int partyId, int battleId, BattleSide side) =>
        new(ErrorType.Validation, ErrorCode.PendingBattleFighterApplicationNotExist)
        {
            Title = "Party has no pending application to fight for the side",
            Detail = $"Party with id '{partyId}' has no pending application to battle '{battleId}' for the side '{side}'",
        };

    public static Error ItemAlreadyOwned(string itemId) => new(ErrorType.Validation, ErrorCode.ItemAlreadyOwned)
    {
        Title = "Item is already owned",
        Detail = $"Item with id '{itemId}' is already owned by the user",
    };

    public static Error ItemBadSlot(string itemId, ItemSlot slot) => new(ErrorType.Validation, ErrorCode.ItemBadSlot)
    {
        Title = "Item cannot be put in that slot",
        Detail = $"Item with id '{itemId}' cannot be put in the slot '{slot}'",
    };

    public static Error ItemBroken(string itemId) => new(ErrorType.Validation, ErrorCode.ItemBroken)
    {
        Title = "Item is broken",
        Detail = $"Item with id '{itemId}' is broken so the action cannot be performed",
    };

    public static Error ItemDisabled(string itemId) => new(ErrorType.Validation, ErrorCode.ItemDisabled)
    {
        Title = "Item is disabled",
        Detail = $"Item with id '{itemId}' is disabled so the action cannot be performed",
    };

    public static Error ItemNotUpgradable(string itemId) => new(ErrorType.Validation, ErrorCode.ItemNotUpgradable)
    {
        Title = "Item is not upgradable",
        Detail = $"Item with id '{itemId}' is not upgradable",
    };

    public static Error InvalidItemUpgradeRank(int rank, int minRank, int maxRank) => new(ErrorType.Validation, ErrorCode.InvalidItemUpgradeRank)
    {
        Title = "Invalid item upgrade rank",
        Detail = $"Item upgrade rank must be between {minRank} and {maxRank}, but was {rank}",
    };

    public static Error UserItemInMarketplace(int userItemId) => new(ErrorType.Validation, ErrorCode.UserItemInMarketplace)
    {
        Title = "User item is in marketplace",
        Detail = $"User item with id '{userItemId}' is currently listed on the marketplace",
    };

    public static Error ItemNotBuyable(string itemId) => new(ErrorType.Validation, ErrorCode.ItemNotBuyable)
    {
        Title = "Item is not buyable",
        Detail = $"Item with id '{itemId}' is not buyable",
    };

    public static Error ItemNotFound(string itemId) => new(ErrorType.NotFound, ErrorCode.ItemNotFound)
    {
        Title = "Item was not found",
        Detail = $"Item with id '{itemId}' was not found",
    };

    public static Error ItemNotOwned(string itemId) => new(ErrorType.NotFound, ErrorCode.ItemNotOwned)
    {
        Title = "Item is not owned",
        Detail = $"Item with id '{itemId}' is not owned by the user",
    };

    public static Error PartyNotEnoughItems(string itemId, int required, int available) => new(ErrorType.Validation, ErrorCode.PartyNotEnoughItems)
    {
        Title = "Party doesn't have enough items",
        Detail = $"Item '{itemId}' requires {required} but party has only {available}",
    };

    public static Error SettlementNotEnoughItems(string itemId, int required, int available) => new(ErrorType.Validation, ErrorCode.SettlementNotEnoughItems)
    {
        Title = "Settlement doesn't have enough items",
        Detail = $"Item '{itemId}' requires {required} but settlement has only {available}",
    };

    public static Error ItemNotReforgeable(string itemId) => new(ErrorType.Validation, ErrorCode.ItemNotReforgeable)
    {
        Title = "Item is not reforgeable",
        Detail = $"Item with id '{itemId}' is not reforgeable",
    };

    public static Error ItemNotSellable(string itemId) => new(ErrorType.Validation, ErrorCode.ItemNotSellable)
    {
        Title = "Item is not sellable",
        Detail = $"Item with id '{itemId}' is not sellable",
    };

    public static Error NotEnoughAttributePoints(long requiredPoints, int actualPoints) => new(ErrorType.Validation, ErrorCode.NotEnoughAttributePoints)
    {
        Title = "Not enough attribute points",
        Detail = $"{requiredPoints} attribute points are required but only {actualPoints} are available",
    };

    public static Error NotEnoughGold(int requiredGold, int actualGold) => new(ErrorType.Validation, ErrorCode.NotEnoughGold)
    {
        Title = "Not enough gold",
        Detail = $"{requiredGold} gold is required but only {actualGold} is available",
    };

    public static Error NotEnoughHeirloomPoints(int requiredPoints, int actualPoints) => new(ErrorType.Validation, ErrorCode.NotEnoughHeirloomPoints)
    {
        Title = "Not enough heirloom points",
        Detail = $"{requiredPoints} points are required but only {actualPoints} are available",
    };

    public static Error NotEnoughSkillPoints(long requiredPoints, int actualPoints) => new(ErrorType.Validation, ErrorCode.NotEnoughSkillPoints)
    {
        Title = "Not enough skill points",
        Detail = $"{requiredPoints} skill points are required but only {actualPoints} are available",
    };

    public static Error NotEnoughWeaponProficiencyPoints(long requiredPoints, int actualPoints) => new(ErrorType.Validation, ErrorCode.NotEnoughWeaponProficiencyPoints)
    {
        Title = "Not enough weapon proficiency points",
        Detail = $"{requiredPoints} weapon proficiency points are required but only {actualPoints} are available",
    };

    public static Error SettlementNotFound(int settlementId) => new(ErrorType.NotFound, ErrorCode.SettlementNotFound)
    {
        Title = "Settlement was not found",
        Detail = $"Settlement with id '{settlementId}' was not found",
    };

    public static Error SettlementNotEnoughTroops(int settlementId) => new(ErrorType.Validation, ErrorCode.SettlementNotEnoughTroops)
    {
        Title = "Settlement doesn't have enough troops",
        Detail = $"Settlement with id '{settlementId}' doesn't have enough troops",
    };

    public static Error SettlementTooFar(int settlementId) => new(ErrorType.Validation, ErrorCode.SettlementTooFar)
    {
        Title = "Settlement is too far",
        Detail = $"Settlement with id '{settlementId}' is too far to perform the requested action",
    };

    public static Error SkillRequirementNotMet() => new(ErrorType.Validation, ErrorCode.SkillRequirementNotMet)
    {
        Title = "Unmet skill requirement",
    };

    public static Error UserAlreadyInAClan(int userId) => new(ErrorType.Validation, ErrorCode.UserAlreadyInAClan)
    {
        Title = "User is already in a clan",
        Detail = $"User with id '{userId}' is already in a clan",
    };

    public static Error UserAlreadyInTheClan(int userId, int clanId) => new(ErrorType.Validation, ErrorCode.UserAlreadyInTheClan)
    {
        Title = "User is already in the clan",
        Detail = $"User with id '{userId}' is already in the clan with id '{clanId}'",
    };

    public static Error UserAlreadyRegisteredToCampaign(int userId) => new(ErrorType.Validation, ErrorCode.UserAlreadyRegisteredToCampaign)
    {
        Title = "User has already registered to the campaign",
        Detail = $"User with id '{userId}' has already registered to the campaign",
    };

    public static Error UserItemIsNotBroken(int userItemId) =>
        new(ErrorType.Validation, ErrorCode.UserItemIsNotBroken)
        {
            Title = "User item is not broken",
            Detail = $"User item with id '{userItemId}' cannot be repaired as it is not broken",
        };

    public static Error UserItemMaxRankReached(int userItemId, int maxRank) =>
        new(ErrorType.Validation, ErrorCode.UserItemMaxRankReached)
        {
            Title = "User item has reached its max rank",
            Detail = $"User item with id '{userItemId}' has reached its max rank ({maxRank})",
        };

    public static Error UserItemNotFound(int userItemId) => new(ErrorType.NotFound, ErrorCode.UserItemNotFound)
    {
        Title = "User item was not found",
        Detail = $"User item with id '{userItemId}' was not found",
    };

    public static Error UserItemPresetBadSlots() => new(ErrorType.Validation, ErrorCode.UserItemPresetBadSlots)
    {
        Title = "Invalid item preset slots",
        Detail = "The item preset must contain each item slot exactly once",
    };

    public static Error UserItemPresetNotFound(int userId, int userItemPresetId) => new(ErrorType.NotFound, ErrorCode.UserItemPresetNotFound)
    {
        Title = "User item preset was not found",
        Detail = $"User item preset with id '{userItemPresetId}' was not found for user '{userId}'",
    };

    public static Error UserItemInUse(int userItemId) => new(ErrorType.Conflict, ErrorCode.ItemNotOwned)
    {
        Title = "User item is in use.",
        Detail = $"User item with id '{userItemId}' is in use",
    };

    public static Error UserNotAClanMember(int userId, int clanId) => new(ErrorType.Forbidden, ErrorCode.UserNotAClanMember)
    {
        Title = "User is not a member of the clan",
        Detail = $"User with id '{userId}' is not a member of the clan with id '{clanId}'",
    };

    public static Error UserNotFound(int userId) => new(ErrorType.NotFound, ErrorCode.UserNotFound)
    {
        Title = "User was not found",
        Detail = $"User with id '{userId}' was not found",
    };

    public static Error UserNotFound(Platform platform, string platformUserId) => new(ErrorType.NotFound, ErrorCode.UserNotFound)
    {
        Title = "User was not found",
        Detail = $"User with '{platformUserId}' on platform '{platform}' was not found",
    };

    public static Error UserNotInAClan(int userId) => new(ErrorType.Forbidden, ErrorCode.UserNotInAClan)
    {
        Title = "User is not in a clan",
        Detail = $"User with id '{userId}' is not in a clan",
    };

    public static Error PersonalItemAlreadyExist(int userId, string itemId) => new(ErrorType.Validation, ErrorCode.PersonalItemAlreadyExist)
    {
        Title = "Personal item already exist",
        Detail = $"User with id '{userId}' is already the owner of a personal item '{itemId}'",
    };

    public static Error SettingsNotFound(int settingId) => new(ErrorType.Validation, ErrorCode.SettingNotFound)
    {
        Title = "Setting was not found",
        Detail = $"Settings with id '{settingId}' was not found",
    };

    public static Error UserNotificationNotFound(int userId, int userNotificationId) => new(ErrorType.NotFound, ErrorCode.UserNotificationNotFound)
    {
        Title = "User notification was not found",
        Detail = $"User notification with id '{userNotificationId}' was not found",
    };

    public static Error TerrainNotFound(int terrainId) => new(ErrorType.NotFound, ErrorCode.TerrainNotFound)
    {
        Title = "Terrain was not found",
        Detail = $"Terrain with id '{terrainId}' was not found",
    };

    public static Error TransferOfferNotFound(int transferOfferId) => new(ErrorType.NotFound, ErrorCode.TransferOfferNotFound)
    {
        Title = "Transfer offer was not found",
        Detail = $"Transfer offer with id '{transferOfferId}' was not found",
    };

    public static Error TransferOfferNotAllowed(int partyId, int transferOfferId) => new(ErrorType.Forbidden, ErrorCode.TransferOfferNotAllowed)
    {
        Title = "Party cannot respond to this offer",
        Detail = $"This transfer offer is not for party with id '{partyId}'",
    };

    public static Error TransferOfferInvalidStatus(int transferOfferId, PartyTransferOfferStatus status) => new(ErrorType.Validation, ErrorCode.TransferOfferInvalidStatus)
    {
        Title = "Invalid transfer offer status",
        Detail = $"Can only respond to offers with status 'Pending', current status is '{status}'",
    };

    public static Error TransferOfferMissingItems() => new(ErrorType.Validation, ErrorCode.TransferOfferMissingItems)
    {
        Title = "Offered items are required",
        Detail = "When accepting an offer, you must specify what you offer in return",
    };

    public static Error TransferOfferInvalidAmount(string message) => new(ErrorType.Validation, ErrorCode.TransferOfferInvalidAmount)
    {
        Title = "Invalid transfer offer amount",
        Detail = message,
    };

    public static Error TransferOfferInvalidItem(string itemId) => new(ErrorType.Validation, ErrorCode.TransferOfferInvalidItem)
    {
        Title = "Item not in original offer",
        Detail = $"Item '{itemId}' is not in the original offer",
    };

    public static Error MarketplaceListingNotFound(int listingId) => new(ErrorType.NotFound, ErrorCode.MarketplaceListingNotFound)
    {
        Title = "Marketplace listing was not found",
        Detail = $"Marketplace listing with id '{listingId}' was not found",
    };

    public static Error MarketplaceListingNotAllowed(int listingId) => new(ErrorType.Forbidden, ErrorCode.MarketplaceListingNotAllowed)
    {
        Title = "Operation is not allowed for this marketplace listing",
        Detail = $"Marketplace listing '{listingId}' is not owned by the current user",
    };

    public static Error MarketplaceListingExpired(int listingId) => new(ErrorType.Validation, ErrorCode.MarketplaceListingExpired)
    {
        Title = "Marketplace listing is expired",
        Detail = $"Marketplace listing '{listingId}' has expired",
    };

    public static Error MarketplaceListingLimitReached(int userId, int limit) => new(ErrorType.Validation, ErrorCode.MarketplaceListingLimitReached)
    {
        Title = "Marketplace active listing limit reached",
        Detail = $"User '{userId}' already has {limit} active marketplace listings",
    };

    public static Error MarketplaceListingInvalidAsset(string detail) => new(ErrorType.Validation, ErrorCode.MarketplaceListingInvalidAsset)
    {
        Title = "Invalid marketplace listing asset",
        Detail = detail,
    };

    public static Error MarketplaceListingSelfAccept(int listingId) => new(ErrorType.Validation, ErrorCode.MarketplaceListingSelfAccept)
    {
        Title = "Cannot accept own marketplace listing",
        Detail = $"Marketplace listing '{listingId}' cannot be accepted by its seller",
    };

    public static Error UserQuestNotFound(int userQuestId, int userId) => new(ErrorType.NotFound, ErrorCode.UserQuestNotFound)
    {
        Title = "User quest was not found",
        Detail = $"User quest with id '{userQuestId}' for user with id '{userId}' was not found",
    };

    public static Error QuestRewardAlreadyClaimed(int userQuestId) => new(ErrorType.Validation, ErrorCode.QuestRewardAlreadyClaimed)
    {
        Title = "Quest reward already claimed",
        Detail = $"Reward for quest with id '{userQuestId}' has already been claimed",
    };

    public static Error QuestExpired(int userQuestId) => new(ErrorType.Validation, ErrorCode.QuestExpired)
    {
        Title = "Quest expired",
        Detail = $"Quest with id '{userQuestId}' has expired and cannot be claimed",
    };

    public static Error QuestDefinitionNotFound(int questDefinitionId) => new(ErrorType.NotFound, ErrorCode.QuestDefinitionNotFound)
    {
        Title = "Quest definition was not found",
        Detail = $"Quest definition with id '{questDefinitionId}' was not found",
    };

    public static Error QuestNotCompleted(int userQuestId, int currentValue, int requiredValue) => new(ErrorType.Validation, ErrorCode.QuestNotCompleted)
    {
        Title = "Quest not completed",
        Detail = $"Quest with id '{userQuestId}' requires {requiredValue} but current progress is {currentValue}",
    };

    public static Error ThemeNotFound(int themeId) => new(ErrorType.NotFound, ErrorCode.ThemeNotFound)
    {
        Title = "Theme not found",
        Detail = $"Theme with id '{themeId}' could not be found.",
    };

    internal static Error ThemeEventNotFound(int themeEventId) => new(ErrorType.NotFound, ErrorCode.ThemeEventNotFound)
    {
        Title = "Theme event not found",
        Detail = $"Theme event with id '{themeEventId}' could not be found.",
    };
}
