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
    const { builder, isDirty, equippedItemsBySlot } = createEditor()

    expect(builder.characteristics.value).toEqual(createPreset().characteristics)
    expect(equippedItemsBySlot.value[ITEM_SLOT.Head].id).toBe(1)
    expect(isDirty.value).toBe(false)
  })

  it('can take points back from a saved build', () => {
    const { builder, isDirty } = createEditor()

    builder.onInputWithAutoClamp('attributes', 'strength', 5)

    expect(builder.characteristics.value.attributes.strength).toBe(5)
    expect(builder.characteristics.value.attributes.points).toBe(28)
    expect(isDirty.value).toBe(true)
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

  it('is clean once saved', () => {
    const { name, isDirty, onSaved } = createEditor()

    name.value = 'Swordsmen'
    expect(isDirty.value).toBe(true)

    onSaved({ ...createPreset(), name: 'Swordsmen' })
    expect(isDirty.value).toBe(false)
  })
})
