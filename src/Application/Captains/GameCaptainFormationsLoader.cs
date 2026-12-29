using AutoMapper;
using Crpg.Application.Captains.Models;
using Crpg.Application.Characters.Models;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Items.Models;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Application.Captains;

internal static class GameCaptainFormationsLoader
{
    /// <summary>
    /// Gets the formations of users as the game needs them, by user id. Users without formations and formations without a
    /// share are not included. Items that can't be equipped are left out, so a preset can lose a weapon until it's repaired.
    /// </summary>
    public static async Task<Dictionary<int, IList<GameCaptainFormationViewModel>>> LoadAsync(ICrpgDbContext db, IMapper mapper,
        int[] userIds, CancellationToken cancellationToken)
    {
        var formations = await db.CaptainFormations
            .AsNoTracking()
            .Include(f => f.CaptainPreset)
            .Where(f => userIds.Contains(f.UserId) && f.Share > 0)
            .OrderBy(f => f.Number)
            .ToArrayAsync(cancellationToken);
        if (formations.Length == 0)
        {
            return new();
        }

        int[] presetIds = formations.Select(f => f.CaptainPresetId).Distinct().ToArray();
        var presetItems = await db.CaptainPresetItems
            .AsNoTracking()
            .Include(i => i.UserItem)
            .Where(i => presetIds.Contains(i.CaptainPresetId)
                        && (i.UserItem!.ClanArmoryBorrowedItem!.BorrowerUserId == i.CaptainPreset!.UserId
                            || (i.UserItem.UserId == i.CaptainPreset.UserId && i.UserItem.ClanArmoryItem == null))
                        && !i.UserItem.IsBroken
                        && (i.UserItem.Item!.Enabled || i.UserItem.PersonalItem != null))
            .ToArrayAsync(cancellationToken);
        var itemsByPresetId = presetItems.ToLookup(i => i.CaptainPresetId, i => new GameEquippedItemViewModel
        {
            Slot = i.Slot,
            UserItem = mapper.Map<GameUserItemViewModel>(i.UserItem),
        });

        return formations
            .GroupBy(f => f.UserId)
            .ToDictionary(g => g.Key, g => (IList<GameCaptainFormationViewModel>)g
                .Select(f => new GameCaptainFormationViewModel
                {
                    Number = f.Number,
                    Share = f.Share,
                    PresetName = f.CaptainPreset!.Name,
                    Characteristics = mapper.Map<CharacterCharacteristicsViewModel>(f.CaptainPreset.Characteristics),
                    EquippedItems = itemsByPresetId[f.CaptainPresetId].ToArray(),
                })
                .ToArray());
    }
}
