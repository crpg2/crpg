import {
  captainBotsMultiplierWithoutCaptain,
  captainBotStrengthAverage,
  captainBotStrengthByFightingStyle,
  captainBotStrengthPerArmor,
  captainMainWeaponMinWorth,
  captainWeaponFullDamageSkill,
  captainWeaponFullProficiency,
  captainWeaponWorthWithoutDamageSkill,
  captainWeaponWorthWithoutProficiency,
} from '~root/data/constants.json'
import { clamp } from 'es-toolkit'

import type { CharacterCharacteristics, CharacterSkills, EquippedItem, WeaponProficienciesKey } from '~/models/character'
import type { Item, ItemType } from '~/models/item'

import { ITEM_TYPE, ITEM_USAGE, WEAPON_CLASS } from '~/models/item'
import { computeOverallArmor } from '~/services/character-service'

export type CaptainFightingStyle = keyof typeof captainBotStrengthByFightingStyle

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

/**
 * How many bots the character leads in captain mode compared to the bots of a team without captains, null if it has no
 * usable weapon. Same formula as CaptainBotStrength in the module: the weaker the bots, the more of them.
 */
export const computeCaptainBotsMultiplier = (
  equippedItems: EquippedItem[],
  characteristics: CharacterCharacteristics,
): number | null => {
  const items = equippedItems.map(ei => ei.userItem.item)
  const types = new Set(items.map(item => item.type))
  const weapons = items.filter(({ type }) => type in trainingByWeaponType && (!ammoByWeaponType[type] || types.has(ammoByWeaponType[type])))

  if (weapons.length === 0) {
    return null
  }

  // A weapon only counts as the main one if the character is trained with it: an archer isn't a swordsman for carrying
  // a good sword. A bot gets less out of a weapon without proficiency or without the skill that adds to its damage, and
  // both multiply each other. The bots have to be rated on something, so every weapon counts for a character trained
  // with none.
  const trainedWeapons = weapons.filter((weapon) => {
    const [proficiency, damageSkill] = trainingByWeaponType[weapon.type]!
    const skillWorth = damageSkill === null
      ? 1
      : lerp(captainWeaponWorthWithoutDamageSkill, 1, characteristics.skills[damageSkill] / captainWeaponFullDamageSkill)
    const proficiencyWorth = lerp(captainWeaponWorthWithoutProficiency, 1, characteristics.weaponProficiencies[proficiency] / captainWeaponFullProficiency)
    return skillWorth * proficiencyWorth >= captainMainWeaponMinWorth
  })

  // The bots are the strongest kind of troop they can be: each of these weapons is tried as the main one, with and
  // without the shield, so that no weapon can hide a better one.
  const weaponsStrength = Math.max(...(trainedWeapons.length > 0 ? trainedWeapons : weapons).flatMap((weapon) => {
    const backupTier = Math.max(0, ...weapons.filter(({ type }) => type !== weapon.type).map(({ tier }) => tier))
    return [false, types.has(ITEM_TYPE.Shield)].map((hasShield) => {
      const [base = 0, mainAtMiddleTier = 0, mainAtMaxTier = 0, backupAtMiddleTier = 0, backupAtMaxTier = 0] = captainBotStrengthByFightingStyle[
        getFightingStyle(weapon, hasShield)
      ]
      return base + getTierBonus(weapon.tier, mainAtMiddleTier, mainAtMaxTier) + getTierBonus(backupTier, backupAtMiddleTier, backupAtMaxTier)
    })
  }))
  const { armArmor, bodyArmor, headArmor, legArmor } = computeOverallArmor(items)

  const strength = Math.exp(
    weaponsStrength
    + captainBotStrengthPerArmor * (armArmor + bodyArmor + headArmor + legArmor),
  )

  return captainBotStrengthAverage / strength / captainBotsMultiplierWithoutCaptain
}
