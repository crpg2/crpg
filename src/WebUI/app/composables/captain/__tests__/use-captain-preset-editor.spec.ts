import { describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'

import type { CaptainPreset } from '~/models/captain'
import type { UserItem } from '~/models/user'

import { CHARACTERISTIC_CONVERSION } from '~/models/character'
import { ITEM_SLOT } from '~/models/item'
import { createDefaultCharacteristic } from '~/services/character-service'

import { useCaptainPresetEditor } from '../use-captain-preset-editor'

vi.mock('#api/sdk.gen', () => ({}))
vi.mock('#imports', () => ({ useI18n: vi.fn() }))

const createUserItem = (id: number) => ({ id, item: { id: `item_${id}` } }) as UserItem

const createPreset = (): CaptainPreset => {
  const characteristics = createDefaultCharacteristic(30)
  characteristics.attributes.strength += 10
  characteristics.attributes.points -= 10
  return {
    id: 1,
    name: 'Archers',
    characteristics,
    items: [{ slot: ITEM_SLOT.Head, userItem: createUserItem(1) }],
  }
}

const createEditor = () => useCaptainPresetEditor(createPreset(), ref([createUserItem(1), createUserItem(2)]))

describe('useCaptainPresetEditor', () => {
  it('starts from the preset', () => {
    const { builder, saved, update, areCharacteristicsDirty, equippedItemsBySlot } = createEditor()

    expect(builder.characteristics.value).toEqual(createPreset().characteristics)
    expect(equippedItemsBySlot.value[ITEM_SLOT.Head].id).toBe(1)
    expect(areCharacteristicsDirty.value).toBe(false)
    expect(update.value).toEqual(saved.value)
  })

  it('can take points back from a saved build', () => {
    const { builder, areCharacteristicsDirty } = createEditor()

    builder.onInputWithAutoClamp('attributes', 'strength', 5)

    expect(builder.characteristics.value.attributes.strength).toBe(5)
    expect(builder.characteristics.value.attributes.points).toBe(28)
    expect(areCharacteristicsDirty.value).toBe(true)
  })

  it('converts points both ways', () => {
    const { builder, convertCharacteristics } = createEditor()
    const { attributes, skills } = builder.characteristics.value

    convertCharacteristics(CHARACTERISTIC_CONVERSION.AttributesToSkills)
    expect(builder.characteristics.value.attributes.points).toBe(attributes.points - 1)
    expect(builder.characteristics.value.skills.points).toBe(skills.points + 2)

    convertCharacteristics(CHARACTERISTIC_CONVERSION.SkillsToAttributes)
    expect(builder.characteristics.value.attributes.points).toBe(attributes.points)
    expect(builder.characteristics.value.skills.points).toBe(skills.points)
  })

  it('replaces and removes items', async () => {
    const { update, onUpdateCharacterItems } = createEditor()

    await onUpdateCharacterItems([{ slot: ITEM_SLOT.Head, userItemId: 2 }])
    expect(update.value.items).toEqual([{ slot: ITEM_SLOT.Head, userItemId: 2 }])

    await onUpdateCharacterItems([{ slot: ITEM_SLOT.Head, userItemId: null }])
    expect(update.value.items).toEqual([])
  })

  it('keeps the saved name while the new one is empty', () => {
    const { name, update } = createEditor()

    name.value = ' Swordsmen '
    expect(update.value.name).toBe('Swordsmen')

    name.value = ' '
    expect(update.value.name).toBe('Archers')
  })

  it('does not save characteristics with the items', async () => {
    const { builder, saved, update, areCharacteristicsDirty, onUpdateCharacterItems, onSaved } = createEditor()

    builder.onInputWithAutoClamp('attributes', 'strength', 5)
    await onUpdateCharacterItems([{ slot: ITEM_SLOT.Head, userItemId: 2 }])
    expect(update.value.characteristics).toEqual(createPreset().characteristics)

    onSaved(update.value, { ...createPreset(), items: [{ slot: ITEM_SLOT.Head, userItem: createUserItem(2) }] })
    expect(update.value).toEqual(saved.value)
    expect(builder.characteristics.value.attributes.strength).toBe(5)
    expect(areCharacteristicsDirty.value).toBe(true)
  })

  it('saves the characteristics once they are confirmed', () => {
    const { builder, saved, update, areCharacteristicsDirty, confirmCharacteristics, onSaved } = createEditor()

    builder.onInputWithAutoClamp('attributes', 'strength', 5)
    confirmCharacteristics()
    expect(update.value.characteristics.attributes.strength).toBe(5)
    expect(update.value).not.toEqual(saved.value)

    onSaved(update.value, { ...createPreset(), characteristics: update.value.characteristics })
    expect(update.value).toEqual(saved.value)
    expect(areCharacteristicsDirty.value).toBe(false)
  })

  it('goes back to the saved preset but keeps the characteristics being edited', async () => {
    const { name, builder, saved, update, confirmCharacteristics, onUpdateCharacterItems, restoreSaved } = createEditor()

    name.value = 'Swordsmen'
    await onUpdateCharacterItems([{ slot: ITEM_SLOT.Head, userItemId: null }])
    builder.onInputWithAutoClamp('attributes', 'strength', 5)
    confirmCharacteristics()
    restoreSaved()

    expect(name.value).toBe('Archers')
    expect(update.value).toEqual(saved.value)
    expect(builder.characteristics.value.attributes.strength).toBe(5)
  })
})
