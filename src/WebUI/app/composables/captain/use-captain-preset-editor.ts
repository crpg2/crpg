import { captainPresetLevel } from '~root/data/constants.json'
import { isEqual } from 'es-toolkit'
import { computed, ref, shallowRef } from 'vue'

import type { CaptainPreset, CaptainPresetUpdate } from '~/models/captain'
import type { CharacteristicConversion, EquippedItem, EquippedItemId } from '~/models/character'
import type { UserItem, UserItemsBySlot } from '~/models/user'

import { useCharacterCharacteristicBuilder } from '~/composables/character/use-character-characteristic-builder'
import { CHARACTERISTIC_CONVERSION } from '~/models/character'
import {
  ATTRIBUTES_TO_SKILLS_RATE,
  createDefaultCharacteristic,
  SKILLS_TO_ATTRIBUTES_RATE,
} from '~/services/character-service'

const toUpdate = ({ name, characteristics, items }: Omit<CaptainPreset, 'id'>): CaptainPresetUpdate => ({
  name,
  characteristics,
  items: items.map(({ slot, userItem }) => ({ slot, userItemId: userItem.id })).sort((a, b) => a.slot.localeCompare(b.slot)),
})

/**
 * Edits a copy of a preset. `update` is what the page has to save: the name and the items as they are, and the
 * characteristics as they were the last time the player confirmed them.
 */
export const useCaptainPresetEditor = (preset: CaptainPreset, userItems: Ref<UserItem[]>) => {
  const savedPreset = shallowRef(preset)
  const saved = computed(() => toUpdate(savedPreset.value))
  const name = ref(preset.name)
  const items = ref<EquippedItem[]>([...preset.items])

  const initialCharacteristics = ref(createDefaultCharacteristic(captainPresetLevel))
  const builder = useCharacterCharacteristicBuilder(initialCharacteristics)
  builder.load(preset.characteristics)

  const confirmedCharacteristics = shallowRef(preset.characteristics)
  const areCharacteristicsDirty = computed(() => !isEqual(builder.characteristics.value, confirmedCharacteristics.value))
  const confirmCharacteristics = () => {
    confirmedCharacteristics.value = builder.characteristics.value
  }

  const convertCharacteristics = (conversion: CharacteristicConversion) => {
    const { attributes, skills } = initialCharacteristics.value
    const direction = conversion === CHARACTERISTIC_CONVERSION.AttributesToSkills ? 1 : -1
    attributes.points -= direction * ATTRIBUTES_TO_SKILLS_RATE
    skills.points += direction * SKILLS_TO_ATTRIBUTES_RATE
  }

  const equippedItemsBySlot = computed(() =>
    Object.fromEntries(items.value.map(({ slot, userItem }) => [slot, userItem])) as UserItemsBySlot)

  const onUpdateCharacterItems = async (updatedItems: EquippedItemId[]) => {
    const updatedSlots = new Set(updatedItems.map(({ slot }) => slot))
    items.value = [
      ...items.value.filter(({ slot }) => !updatedSlots.has(slot)),
      ...updatedItems.flatMap(({ slot, userItemId }) => {
        const userItem = userItems.value.find(({ id }) => id === userItemId)
        return userItem ? [{ slot, userItem }] : []
      }),
    ]
  }

  const update = computed(() => toUpdate({
    name: name.value.trim() || savedPreset.value.name,
    characteristics: confirmedCharacteristics.value,
    items: items.value,
  }))

  const onSaved = (sent: CaptainPresetUpdate, newPreset: CaptainPreset) => {
    savedPreset.value = newPreset
    if (!isEqual(sent.characteristics, confirmedCharacteristics.value)) {
      return
    }

    // The API gives back the conversions that weren't needed.
    const hasOtherChanges = areCharacteristicsDirty.value
    confirmedCharacteristics.value = newPreset.characteristics
    if (!hasOtherChanges) {
      initialCharacteristics.value = createDefaultCharacteristic(captainPresetLevel)
      builder.load(newPreset.characteristics)
    }
  }

  /** The characteristics being edited are kept, so that the player can correct them. */
  const restoreSaved = () => {
    name.value = savedPreset.value.name
    items.value = [...savedPreset.value.items]
    confirmedCharacteristics.value = savedPreset.value.characteristics
  }

  const resetBuild = () => {
    initialCharacteristics.value = createDefaultCharacteristic(captainPresetLevel)
    builder.reset()
  }

  return {
    name,
    items,
    equippedItemsBySlot,
    onUpdateCharacterItems,
    builder,
    convertCharacteristics,
    resetBuild,
    areCharacteristicsDirty,
    confirmCharacteristics,
    saved,
    update,
    onSaved,
    restoreSaved,
  }
}
