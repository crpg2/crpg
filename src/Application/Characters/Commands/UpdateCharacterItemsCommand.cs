using System.Text.Json.Serialization;
using AutoMapper;
using Crpg.Application.Common.Interfaces;
using Crpg.Application.Common.Mediator;
using Crpg.Application.Common.Results;
using Crpg.Application.Items;
using Crpg.Application.Items.Models;
using Crpg.Domain.Entities.Items;
using Microsoft.EntityFrameworkCore;

namespace Crpg.Application.Characters.Commands;

public record UpdateCharacterItemsCommand : IMediatorRequest<IList<EquippedItemViewModel>>
{
    [JsonIgnore]
    public int CharacterId { get; init; }

    [JsonIgnore]
    public int UserId { get; init; }

    public IList<EquippedItemIdViewModel> Items { get; init; } = Array.Empty<EquippedItemIdViewModel>();

    internal class Handler : IMediatorRequestHandler<UpdateCharacterItemsCommand, IList<EquippedItemViewModel>>
    {
        private readonly ICrpgDbContext _db;
        private readonly IMapper _mapper;

        public Handler(ICrpgDbContext db, IMapper mapper)
        {
            _db = db;
            _mapper = mapper;
        }

        public async ValueTask<Result<IList<EquippedItemViewModel>>> Handle(UpdateCharacterItemsCommand req,
            CancellationToken cancellationToken)
        {
            var character = await _db.Characters
                .Include(c => c.EquippedItems).ThenInclude(ei => ei.UserItem!.Item)
                .FirstOrDefaultAsync(c => c.Id == req.CharacterId && c.UserId == req.UserId, cancellationToken);

            if (character == null)
            {
                return new(CommonErrors.CharacterNotFound(req.CharacterId, req.UserId));
            }

            int[] newUserItemIds = req.Items
                .Where(ei => ei.UserItemId != null)
                .Select(ei => ei.UserItemId!.Value)
                .ToArray();

            Dictionary<int, UserItem> userItemsById = await _db.UserItems
                .Include(ui => ui.Item)
                .Include(ui => ui.ClanArmoryItem)
                .Include(ui => ui.PersonalItem)
                .Where(ui =>
                    (ui.ClanArmoryBorrowedItem!.BorrowerUserId == req.UserId || (ui.UserId == req.UserId && ui.ClanArmoryItem == null))
                    && newUserItemIds.Contains(ui.Id))
                .ToDictionaryAsync(ui => ui.Id, cancellationToken);

            Dictionary<ItemSlot, EquippedItem> oldItemsBySlot = character.EquippedItems.ToDictionary(c => c.Slot);

            foreach (EquippedItemIdViewModel newEquippedItem in req.Items)
            {
                EquippedItem? equippedItem;
                if (newEquippedItem.UserItemId == null) // If null, remove item in the slot.
                {
                    if (oldItemsBySlot.TryGetValue(newEquippedItem.Slot, out equippedItem))
                    {
                        character.EquippedItems.Remove(equippedItem);
                    }

                    continue;
                }

                if (!userItemsById.TryGetValue(newEquippedItem.UserItemId.Value, out UserItem? userItem))
                {
                    return new(CommonErrors.UserItemNotFound(newEquippedItem.UserItemId.Value));
                }

                if (!userItem.Item!.Enabled && userItem.PersonalItem == null)
                {
                    return new(CommonErrors.ItemDisabled(userItem.ItemId));
                }

                if (userItem.IsBroken)
                {
                    return new(CommonErrors.ItemBroken(userItem.ItemId));
                }

                if (!ItemSlotRules.CanBePutInSlot(userItem.Item!, newEquippedItem.Slot))
                {
                    return new(CommonErrors.ItemBadSlot(userItem.ItemId, newEquippedItem.Slot));
                }

                if (oldItemsBySlot.TryGetValue(newEquippedItem.Slot, out equippedItem))
                {
                    // Character already has an item in this slot. Replace it.
                    equippedItem.UserItem = userItem;
                }
                else
                {
                    // Character has no item in this slot. Create it.
                    equippedItem = new EquippedItem
                    {
                        CharacterId = req.CharacterId,
                        Slot = newEquippedItem.Slot,
                        UserItem = userItem,
                    };

                    character.EquippedItems.Add(equippedItem);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
            return new(_mapper.Map<IList<EquippedItemViewModel>>(character.EquippedItems));
        }
    }
}
