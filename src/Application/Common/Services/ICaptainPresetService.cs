using Crpg.Application.Captains.Models;
using Crpg.Application.Characters;
using Crpg.Application.Characters.Models;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Results;
using Crpg.Application.Items;
using Crpg.Application.Items.Models;
using Crpg.Domain.Entities.Captains;
using Crpg.Domain.Entities.Characters;
using Crpg.Domain.Entities.Items;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Application.Common.Services;

/// <summary>
/// Common logic for captain presets.
/// </summary>
internal interface ICaptainPresetService
{
    /// <summary>
    /// Replaces the name, the build and the items of a preset. <see cref="CaptainPreset.Items"/> should be loaded. If an
    /// error is returned, the preset may have been partially modified and must not be saved.
    /// </summary>
    Task<Error?> UpdatePresetAsync(ICrpgDbContext db, CaptainPreset preset, CaptainPresetUpdateViewModel update, CancellationToken cancellationToken);
}

/// <inheritdoc />
internal class CaptainPresetService(ICharacterService characterService, Constants constants) : ICaptainPresetService
{
    private const int SkillPointsPerAttributePoint = 2;

    private readonly ICharacterService _characterService = characterService;
    private readonly Constants _constants = constants;

    /// <inheritdoc />
    public async Task<Error?> UpdatePresetAsync(ICrpgDbContext db, CaptainPreset preset, CaptainPresetUpdateViewModel update,
        CancellationToken cancellationToken)
    {
        preset.Name = update.Name;

        // Always built from scratch, so points can be moved around freely.
        Character character = new() { Level = _constants.CaptainPresetLevel };
        _characterService.ResetCharacterCharacteristics(character, respecialization: true);
        ConvertMissingPoints(character.Characteristics, update.Characteristics);
        Error? error = CharacteristicPointsSpender.Spend(character.Characteristics, update.Characteristics, _constants);
        if (error != null)
        {
            return error;
        }

        preset.Characteristics = character.Characteristics;
        return await UpdateItemsAsync(db, preset, update.Items, cancellationToken);
    }

    /// <summary>Converts just enough points for the build, as players do with their characters.</summary>
    private static void ConvertMissingPoints(CharacterCharacteristics stats, CharacterCharacteristicsViewModel newStats)
    {
        long missingAttributePoints = (long)newStats.Attributes.Strength - stats.Attributes.Strength
                                      + newStats.Attributes.Agility - stats.Attributes.Agility
                                      - stats.Attributes.Points;
        long missingSkillPoints = (long)newStats.Skills.IronFlesh + newStats.Skills.PowerStrike + newStats.Skills.PowerDraw
                                  + newStats.Skills.PowerThrow + newStats.Skills.Athletics + newStats.Skills.Riding
                                  + newStats.Skills.WeaponMaster + newStats.Skills.MountedArchery + newStats.Skills.Shield
                                  - stats.Skills.Points;
        if (missingAttributePoints > 0 && missingAttributePoints * SkillPointsPerAttributePoint <= stats.Skills.Points)
        {
            stats.Attributes.Points += (int)missingAttributePoints;
            stats.Skills.Points -= (int)missingAttributePoints * SkillPointsPerAttributePoint;
            return;
        }

        long attributePointsToConvert = (missingSkillPoints + SkillPointsPerAttributePoint - 1) / SkillPointsPerAttributePoint;
        if (attributePointsToConvert > 0 && attributePointsToConvert <= stats.Attributes.Points)
        {
            stats.Attributes.Points -= (int)attributePointsToConvert;
            stats.Skills.Points += (int)attributePointsToConvert * SkillPointsPerAttributePoint;
        }
    }

    private static async Task<Error?> UpdateItemsAsync(ICrpgDbContext db, CaptainPreset preset,
        IList<EquippedItemIdViewModel> items, CancellationToken cancellationToken)
    {
        Dictionary<ItemSlot, int> userItemIdsBySlot = items
            .Where(i => i.UserItemId != null)
            .ToDictionary(i => i.Slot, i => i.UserItemId!.Value);
        int[] userItemIds = userItemIdsBySlot.Values.ToArray();

        // Items that can't be used right now (broken, lent to the clan armory...) are allowed. They stay in the preset but
        // the bots don't get them.
        Dictionary<int, UserItem> userItemsById = await db.UserItems
            .Include(ui => ui.Item)
            .Include(ui => ui.PersonalItem)
            .Where(ui => userItemIds.Contains(ui.Id)
                         && (ui.UserId == preset.UserId || ui.ClanArmoryBorrowedItem!.BorrowerUserId == preset.UserId))
            .ToDictionaryAsync(ui => ui.Id, cancellationToken);

        foreach (CaptainPresetItem presetItem in preset.Items.Where(i => !userItemIdsBySlot.ContainsKey(i.Slot)).ToArray())
        {
            preset.Items.Remove(presetItem);
        }

        foreach ((ItemSlot slot, int userItemId) in userItemIdsBySlot)
        {
            if (!userItemsById.TryGetValue(userItemId, out UserItem? userItem))
            {
                return CommonErrors.UserItemNotFound(userItemId);
            }

            if (!ItemSlotRules.CanBePutInSlot(userItem.Item!, slot))
            {
                return CommonErrors.ItemBadSlot(userItem.ItemId, slot);
            }

            CaptainPresetItem? presetItem = preset.Items.FirstOrDefault(i => i.Slot == slot);
            if (presetItem == null)
            {
                presetItem = new CaptainPresetItem { Slot = slot };
                preset.Items.Add(presetItem);
            }

            presetItem.UserItemId = userItemId;
            presetItem.UserItem = userItem;
        }

        return null;
    }
}
