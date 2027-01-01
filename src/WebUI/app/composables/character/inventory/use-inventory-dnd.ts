import type { InjectionKey } from 'vue'

import { createSharedComposable, useToggle } from '@vueuse/core'
import { inject, provide, readonly, ref } from 'vue'

import type { EquippedItemId } from '~/models/character'
import type { ItemSlot } from '~/models/item'
import type { UserItem } from '~/models/user'

import { useI18n, useToast } from '#imports'
import { useCharacterItems } from '~/composables/character/use-character-items'
import { useUser } from '~/composables/user/use-user'
import { getAvailableSlotsByItem, getUnEquipItems } from '~/services/item-service'

/** What items are equipped on, by default the current character. */
export type InventoryTarget = Pick<ReturnType<typeof useCharacterItems>, 'equippedItemsBySlot' | 'onUpdateCharacterItems'>

export const _useInventoryDnD = (target?: InventoryTarget) => {
  const { user } = useUser()

  const focusedItemId = ref<number | null>(null)
  const availableSlots = ref<ItemSlot[]>([])
  const fromSlot = ref<ItemSlot | null>(null)
  const toSlot = ref<ItemSlot | null>(null)

  const [dragging, toggleDragging] = useToggle()
  const toast = useToast()
  const { t } = useI18n()

  const { onUpdateCharacterItems, equippedItemsBySlot } = target ?? useCharacterItems()

  const onDragStart = (item: UserItem | null = null, slot: ItemSlot | null = null) => {
    toggleDragging(true)

    if (!item) {
      return
    }

    const { slots, warning } = getAvailableSlotsByItem(item, user.value!.id, equippedItemsBySlot.value)

    if (warning) {
      toast.add({ title: t(warning), color: 'warning', duration: 2000, close: false })
      return
    }

    focusedItemId.value = item.id
    availableSlots.value = slots

    if (slot) {
      fromSlot.value = slot
    }
  }

  const onDragEnter = (slot: ItemSlot) => {
    toSlot.value = slot
  }

  const onDragLeave = () => {
    toSlot.value = null
  }

  const onDragEnd = (_e: DragEvent | null = null, slot: ItemSlot | null = null) => {
    if (slot && !toSlot.value) {
      onUpdateCharacterItems(getUnEquipItems(slot, equippedItemsBySlot.value))
    }

    focusedItemId.value = null
    availableSlots.value = []
    fromSlot.value = null
    toSlot.value = null
    toggleDragging(false)
  }

  const onDrop = (slot: ItemSlot) => {
    if (!availableSlots.value.includes(slot)) {
      return
    }

    const items: EquippedItemId[] = [{ slot, userItemId: focusedItemId.value }]

    // switch items (weapon)
    if (fromSlot.value) {
      items.push({
        slot: fromSlot.value,
        userItemId: equippedItemsBySlot.value[slot]?.id ?? null,
      })
    }

    onUpdateCharacterItems(items)
  }

  return {
    dragging: readonly(dragging),
    availableSlots: readonly(availableSlots),
    focusedItemId: readonly(focusedItemId),
    fromSlot: readonly(fromSlot),
    toSlot: readonly(toSlot),
    onDragEnd,
    onDragEnter,
    onDragLeave,
    onDragStart,
    onDrop,
  }
}

const _useSharedInventoryDnD = createSharedComposable(() => _useInventoryDnD())

const inventoryDnDKey: InjectionKey<ReturnType<typeof _useInventoryDnD>> = Symbol('inventoryDnD')

/** For pages that equip something else than the current character. The components of the page get it from {@link useInventoryDnD}. */
export const provideInventoryDnD = (target: InventoryTarget) => {
  const inventoryDnD = _useInventoryDnD(target)
  provide(inventoryDnDKey, inventoryDnD)
  return inventoryDnD
}

export const useInventoryDnD = () => inject(inventoryDnDKey, null) ?? _useSharedInventoryDnD()
