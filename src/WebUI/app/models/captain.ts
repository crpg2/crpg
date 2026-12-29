import type { CharacterCharacteristics, EquippedItem, EquippedItemId } from '~/models/character'

export interface CaptainPreset {
  id: number
  name: string
  characteristics: CharacterCharacteristics
  items: EquippedItem[]
}

export interface CaptainPresetUpdate {
  name: string
  characteristics: CharacterCharacteristics
  items: EquippedItemId[]
}

export interface CaptainFormation {
  /** Position in the order bar of the game, from 1. */
  number: number
  captainPresetId: number
  /** Percentage of the captain's bots. */
  share: number
}

/** A formation of the form: all of them are there, with or without a preset. */
export interface CaptainFormationSlot {
  number: number
  captainPresetId: number | null
  share: number
}
