import {
  captainBotStrengthAverage,
  captainBotStrengthByFightingStyle,
  captainBotStrengthPerArmor,
  captainMainWeaponMinWorth,
  captainMaxFormations,
  captainWeaponFullDamageSkill,
  captainWeaponFullProficiency,
  captainWeaponWorthWithoutDamageSkill,
  captainWeaponWorthWithoutProficiency,
} from '~root/data/constants.json'
import { clamp, isEqual, meanBy, sumBy } from 'es-toolkit'

import type { CaptainFormation, CaptainFormationSlot, CaptainPreset, CaptainPresetUpdate } from '~/models/captain'
import type { CharacterCharacteristics, CharacterSkills, EquippedItem, WeaponProficienciesKey } from '~/models/character'
import type { Item, ItemType } from '~/models/item'
import type { UserItem } from '~/models/user'

import {
  deleteUsersSelfCaptainPresetsById,
  getUsersSelfCaptainFormations,
  getUsersSelfCaptainPresets,
  postUsersSelfCaptainPresets,
  putUsersSelfCaptainFormations,
  putUsersSelfCaptainPresetsById,
} from '#api/sdk.gen'
import { ITEM_TYPE, ITEM_USAGE, WEAPON_CLASS } from '~/models/item'
import { computeOverallArmor } from '~/services/character-service'

export type CaptainFightingStyle = keyof typeof captainBotStrengthByFightingStyle

export const getCaptainPresets = async (): Promise<CaptainPreset[]> => (await getUsersSelfCaptainPresets({})).data!

export const createCaptainPreset = async (preset: CaptainPresetUpdate): Promise<CaptainPreset> =>
  (await postUsersSelfCaptainPresets({ body: preset })).data!

export const updateCaptainPreset = async (id: number, preset: CaptainPresetUpdate): Promise<CaptainPreset> =>
  (await putUsersSelfCaptainPresetsById({ path: { id }, body: preset })).data!

export const deleteCaptainPreset = (id: number) => deleteUsersSelfCaptainPresetsById({ path: { id } })

export const getCaptainFormations = async (): Promise<CaptainFormation[]> => (await getUsersSelfCaptainFormations({})).data!

export const updateCaptainFormations = async (formations: CaptainFormation[]): Promise<CaptainFormation[]> =>
  (await putUsersSelfCaptainFormations({ body: { formations } })).data!

const maxTier = 10
const minSwingDamage = 20

const lerp = (from: number, to: number, amount: number) => from + (to - from) * clamp(amount, 0, 1)

// Proficiency and skill that tell if a character is trained with a weapon. A crossbow or a gun has no skill that adds
// to its damage.
const trainingByWeaponType: Partial<Record<ItemType, [WeaponProficienciesKey, keyof CharacterSkills | null]>> = {
  [ITEM_TYPE.OneHandedWeapon]: ['oneHanded', 'powerStrike'],
  [ITEM_TYPE.TwoHandedWeapon]: ['twoHanded', 'powerStrike'],
  [ITEM_TYPE.Polearm]: ['polearm', 'powerStrike'],
  [ITEM_TYPE.Bow]: ['bow', 'powerDraw'],
  [ITEM_TYPE.Thrown]: ['throwing', 'powerThrow'],
  [ITEM_TYPE.Crossbow]: ['crossbow', null],
  [ITEM_TYPE.Musket]: ['crossbow', null],
  [ITEM_TYPE.Pistol]: ['crossbow', null],
}

const ammoByWeaponType: Partial<Record<ItemType, ItemType>> = {
  [ITEM_TYPE.Bow]: ITEM_TYPE.Arrows,
  [ITEM_TYPE.Crossbow]: ITEM_TYPE.Bolts,
  [ITEM_TYPE.Musket]: ITEM_TYPE.Bullets,
  [ITEM_TYPE.Pistol]: ITEM_TYPE.Bullets,
}

// Straight lines from 0 at tier 0 to the middle tier, then to the maximum tier.
const getTierBonus = (tier: number, atMiddleTier: number, atMaxTier: number) => {
  const position = clamp(tier, 0, maxTier) / (maxTier / 2)
  return position < 1
    ? atMiddleTier * position
    : atMiddleTier + (atMaxTier - atMiddleTier) * (position - 1)
}

const getFightingStyle = (weapon: Item, hasShield: boolean): CaptainFightingStyle => {
  switch (weapon.type) {
    case ITEM_TYPE.OneHandedWeapon:
      return hasShield ? 'Shield' : 'OneHanded'
    case ITEM_TYPE.TwoHandedWeapon:
      return 'TwoHanded'
    case ITEM_TYPE.Bow:
      return 'Bow'
    case ITEM_TYPE.Thrown:
      return 'Throwing'
    case ITEM_TYPE.Polearm: {
      const [primaryWeapon] = weapon.weapons
      if (weapon.weapons.some(w => w.itemUsage === ITEM_USAGE.PolearmPike)) {
        return 'Pike'
      }
      if (hasShield && primaryWeapon?.class === WEAPON_CLASS.OneHandedPolearm) {
        return 'SpearShield'
      }
      return (primaryWeapon?.swingDamage ?? 0) > minSwingDamage ? 'Polearm' : 'Spear'
    }
    default:
      return 'Crossbow'
  }
}

const getUsableWeapons = (items: Item[]) => {
  const types = new Set(items.map(item => item.type))
  return items.filter(({ type }) => type in trainingByWeaponType && (!ammoByWeaponType[type] || types.has(ammoByWeaponType[type])))
}

// A weapon only counts as the main one if the character is trained with it: an archer isn't a swordsman for carrying a
// good sword. A bot gets less out of a weapon without proficiency or without the skill that adds to its damage, and both
// multiply each other.
const isTrainedWith = (weapon: Item, characteristics: CharacterCharacteristics) => {
  const [proficiency, damageSkill] = trainingByWeaponType[weapon.type]!
  const skillWorth = damageSkill === null
    ? 1
    : lerp(captainWeaponWorthWithoutDamageSkill, 1, characteristics.skills[damageSkill] / captainWeaponFullDamageSkill)
  const proficiencyWorth = lerp(captainWeaponWorthWithoutProficiency, 1, characteristics.weaponProficiencies[proficiency] / captainWeaponFullProficiency)
  return skillWorth * proficiencyWorth >= captainMainWeaponMinWorth
}

const getStyleStrength = (style: CaptainFightingStyle, weaponTier: number, backupTier: number) => {
  const [base = 0, mainAtMiddleTier = 0, mainAtMaxTier = 0, backupAtMiddleTier = 0, backupAtMaxTier = 0] = captainBotStrengthByFightingStyle[style]
  return base + getTierBonus(weaponTier, mainAtMiddleTier, mainAtMaxTier) + getTierBonus(backupTier, backupAtMiddleTier, backupAtMaxTier)
}

/** Same formula as CaptainBotStrength in the module. */
const computeCaptainBotStrength = (items: Item[], characteristics: CharacterCharacteristics): number => {
  const weapons = getUsableWeapons(items)
  const trainedWeapons = weapons.filter(weapon => isTrainedWith(weapon, characteristics))
  const hasShield = items.some(({ type }) => type === ITEM_TYPE.Shield)

  // The bots are the strongest kind of troop they can be: each of these weapons is tried as the main one, with and
  // without the shield, so that no weapon can hide a better one. The bots have to be rated on something, so every weapon
  // counts for a character trained with none.
  const weaponsStrength = weapons.length === 0
    ? getStyleStrength('OneHanded', 0, 0)
    : Math.max(...(trainedWeapons.length > 0 ? trainedWeapons : weapons).flatMap((weapon) => {
        const backupTier = Math.max(0, ...weapons.filter(({ type }) => type !== weapon.type).map(({ tier }) => tier))
        return [false, hasShield].map(withShield => getStyleStrength(getFightingStyle(weapon, withShield), weapon.tier, backupTier))
      }))
  const { armArmor, bodyArmor, headArmor, legArmor } = computeOverallArmor(items)

  return Math.exp(weaponsStrength + captainBotStrengthPerArmor * (armArmor + bodyArmor + headArmor + legArmor))
}

/** Compared to the average class bot. */
export const computeCaptainBotCost = (equippedItems: EquippedItem[], characteristics: CharacterCharacteristics): number =>
  computeCaptainBotStrength(equippedItems.map(ei => ei.userItem.item), characteristics) / captainBotStrengthAverage

/**
 * How many bots a captain leads compared to an army of average class bots, null without formations. All the captains have
 * the same budget, so the more expensive the bots, the fewer of them. The shares are percentages of the bots, not of
 * the budget.
 */
export const computeCaptainArmyMultiplier = (formations: { cost: number, share: number }[]): number | null => {
  const totalShare = sumBy(formations, f => f.share)
  return totalShare === 0
    ? null
    : totalShare / sumBy(formations, f => f.share * f.cost)
}

/** Same, for a character without formations, whose bots are copies of it. Null if it has no usable weapon. */
export const computeCaptainBotsMultiplier = (
  equippedItems: EquippedItem[],
  characteristics: CharacterCharacteristics,
): number | null =>
  getUsableWeapons(equippedItems.map(ei => ei.userItem.item)).length === 0
    ? null
    : computeCaptainArmyMultiplier([{ cost: computeCaptainBotCost(equippedItems, characteristics), share: 100 }])

/** The game doesn't give these items to the bots. */
export const isUserItemUsable = (userItem: UserItem, userId: number) =>
  !userItem.isBroken
  && userItem.clanArmoryLender?.user.id !== userId
  && (userItem.item.enabled || userItem.isPersonal)

export const createCaptainFormationSlots = (formations: CaptainFormation[]): CaptainFormationSlot[] =>
  Array.from({ length: captainMaxFormations }, (_, i) =>
    formations.find(f => f.number === i + 1) ?? { number: i + 1, captainPresetId: null, share: 0 }).map(slot => ({ ...slot }))

export const getUsedCaptainFormations = (slots: CaptainFormationSlot[]): CaptainFormation[] =>
  slots.filter((slot): slot is CaptainFormation => slot.captainPresetId !== null)

/** Players choose any shares. The API wants percentages that add up to 100. */
export const scaleShares = (slots: CaptainFormationSlot[]): CaptainFormationSlot[] => {
  const used = getUsedCaptainFormations(slots)
  const totalShare = sumBy(used, f => f.share)
  const percentages = used.map(({ number, share }) => ({
    number,
    percentage: totalShare === 0 ? 100 / used.length : share * 100 / totalShare,
  }))
  const lostByRounding = 100 - sumBy(percentages, p => Math.floor(p.percentage))
  const roundedUp = percentages
    .toSorted((a, b) => b.percentage % 1 - a.percentage % 1)
    .slice(0, lostByRounding)
    .map(p => p.number)
  return slots.map((slot) => {
    const percentage = percentages.find(p => p.number === slot.number)?.percentage ?? 0
    return { ...slot, share: Math.floor(percentage) + (roundedUp.includes(slot.number) ? 1 : 0) }
  })
}

export const splitSharesEvenly = (slots: CaptainFormationSlot[]): CaptainFormationSlot[] =>
  scaleShares(slots.map(slot => ({ ...slot, share: 0 })))

const areSharesEven = (slots: CaptainFormationSlot[]) => isEqual(scaleShares(slots), splitSharesEvenly(slots))

/** Shares that were even stay even. Otherwise the player chose them, so a new formation gets their average. */
export const setFormationPreset = (slots: CaptainFormationSlot[], number: number, captainPresetId: number | null): CaptainFormationSlot[] => {
  const wasEven = areSharesEven(slots)
  const wasEmpty = slots.find(s => s.number === number)?.captainPresetId === null
  const share = Math.round(meanBy(getUsedCaptainFormations(slots), f => f.share))
  const newSlots = slots.map((slot) => {
    if (slot.number !== number) {
      return slot
    }
    return { ...slot, captainPresetId, ...(captainPresetId === null ? { share: 0 } : wasEmpty && { share }) }
  })
  return wasEven ? splitSharesEvenly(newSlots) : newSlots
}

/** Exchanges the presets and the shares of two formations. One of them can be empty. */
export const swapFormations = (slots: CaptainFormationSlot[], numberA: number, numberB: number): CaptainFormationSlot[] => {
  const wasEven = areSharesEven(slots)
  const a = slots.find(s => s.number === numberA)!
  const b = slots.find(s => s.number === numberB)!
  const newSlots = slots.map((slot) => {
    const source = slot === a ? b : slot === b ? a : slot
    return { ...source, number: slot.number }
  })
  return wasEven ? splitSharesEvenly(newSlots) : newSlots
}
