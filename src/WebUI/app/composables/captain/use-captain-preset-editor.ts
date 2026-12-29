import { captainPresetLevel } from '~root/data/constants.json'
import { isEqual } from 'es-toolkit'
import { computed, ref } from 'vue'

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
  name: name.trim(),
  characteristics,
  items: items.map(({ slot, userItem }) => ({ slot, userItemId: userItem.id })).sort((a, b) => a.slot.localeCompare(b.slot)),
})

/** Edits a copy of a preset. Nothing is saved until the page sends `update` to the API. */
export const useCaptainPresetEditor = (preset: CaptainPreset, userItems: Ref<UserItem[]>) => {
  const saved = ref<CaptainPresetUpdate>(toUpdate(preset))
  const name = ref(preset.name)
  const items = ref<EquippedItem[]>([...preset.items])

  const initialCharacteristics = ref(createDefaultCharacteristic(captainPresetLevel))
  const builder = useCharacterCharacteristicBuilder(initialCharacteristics)
  builder.load(preset.characteristics)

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
    name: name.value,
    characteristics: builder.characteristics.value,
    items: items.value,
  }))

  const isDirty = computed(() => !isEqual(update.value, saved.value))

  const onSaved = (newPreset: CaptainPreset) => {
    saved.value = toUpdate(newPreset)
    name.value = newPreset.name
    // The API gives back the conversions that weren't needed.
    initialCharacteristics.value = createDefaultCharacteristic(captainPresetLevel)
    builder.load(newPreset.characteristics)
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
    update,
    isDirty,
    onSaved,
  }
}
