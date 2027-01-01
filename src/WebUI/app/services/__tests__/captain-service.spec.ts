import { captainBotStrengthAverage } from '~root/data/constants.json'
import { describe, expect, it, vi } from 'vitest'

import type { CharacterCharacteristics, EquippedItem } from '~/models/character'
import type { Item } from '~/models/item'
import type { UserItem } from '~/models/user'

import { ITEM_SLOT, ITEM_TYPE, ITEM_USAGE, WEAPON_CLASS } from '~/models/item'

import {
  computeCaptainArmyMultiplier,
  computeCaptainBotCost,
  computeCaptainBotsMultiplier,
  createCaptainFormationSlots,
  getUsedCaptainFormations,
  isUserItemUsable,
  scaleShares,
  setFormationPreset,
  splitSharesEvenly,
  swapFormations,
} from '../captain-service'

vi.mock('#api/sdk.gen', () => ({}))
vi.mock('../item-service', () => ({ armorTypes: ['BodyArmor'] }))

const weaponSlots = [ITEM_SLOT.Weapon0, ITEM_SLOT.Weapon1, ITEM_SLOT.Weapon2, ITEM_SLOT.Weapon3]

const equip = (...items: Partial<Item>[]) =>
  items.map((item, i) => ({ slot: weaponSlots[i % weaponSlots.length], userItem: { item: { weapons: [], ...item } } }) as unknown as EquippedItem)

const sword = (tier: number) => ({ type: ITEM_TYPE.OneHandedWeapon, tier })
const twoHander = (tier: number) => ({ type: ITEM_TYPE.TwoHandedWeapon, tier })
const shield = { type: ITEM_TYPE.Shield, tier: 9 }
const bow = (tier: number) => ({ type: ITEM_TYPE.Bow, tier })
const arrows = { type: ITEM_TYPE.Arrows, tier: 9 }
const crossbow = (tier: number) => ({ type: ITEM_TYPE.Crossbow, tier })
const bolts = { type: ITEM_TYPE.Bolts, tier: 9 }
const javelins = { type: ITEM_TYPE.Thrown, tier: 9 }
const mount = { type: ITEM_TYPE.Mount, tier: 9 }
const armor = { type: ITEM_TYPE.BodyArmor, tier: 9, armor: { armArmor: 10, bodyArmor: 50, headArmor: 0, legArmor: 10 } } as Partial<Item>
const polearm = (tier: number, weaponClass: string, swingDamage: number) =>
  ({ type: ITEM_TYPE.Polearm, tier, weapons: [{ class: weaponClass, itemUsage: ITEM_USAGE.Polearm, swingDamage }] }) as Partial<Item>
const glaive = polearm(9, WEAPON_CLASS.TwoHandedPolearm, 44)
const lance = polearm(9, WEAPON_CLASS.OneHandedPolearm, 0)
const cheapLongSpear = polearm(1, WEAPON_CLASS.TwoHandedPolearm, 0)
const cheapShortSpear = polearm(1, WEAPON_CLASS.OneHandedPolearm, 0)

const character = (skills: object, weaponProficiencies: object) => ({ skills, weaponProficiencies }) as CharacterCharacteristics
const allRounder = character(
  { powerDraw: 7, powerStrike: 7, powerThrow: 7 },
  { bow: 165, crossbow: 165, oneHanded: 165, polearm: 165, throwing: 165, twoHanded: 165 },
)
const archer = character(
  { powerDraw: 7, powerStrike: 0, powerThrow: 0 },
  { bow: 165, crossbow: 0, oneHanded: 20, polearm: 0, throwing: 0, twoHanded: 0 },
)
const untrained = character(
  { powerDraw: 0, powerStrike: 0, powerThrow: 0 },
  { bow: 0, crossbow: 0, oneHanded: 0, polearm: 0, throwing: 0, twoHanded: 0 },
)

const strength = (items: EquippedItem[], characteristics = allRounder) =>
  captainBotStrengthAverage / computeCaptainBotsMultiplier(items, characteristics)!

describe('computeCaptainBotsMultiplier', () => {
  it('needs a usable weapon', () => {
    expect(computeCaptainBotsMultiplier([], allRounder)).toBeNull()
    expect(computeCaptainBotsMultiplier(equip(bow(9)), allRounder)).toBeNull()
    expect(computeCaptainBotsMultiplier(equip(bow(9), arrows), allRounder)).not.toBeNull()
  })

  it('matches the module', () => {
    // Worked out from CaptainBotStrength.cs: 1.42 / e^(sum).
    expect(computeCaptainBotsMultiplier(equip(twoHander(2.5)), allRounder)).toBeCloseTo(1.27846, 4) // TwoHanded, 0.105
    expect(computeCaptainBotsMultiplier(equip(twoHander(7.5)), allRounder)).toBeCloseTo(1.12261, 4) // TwoHanded, 0.235
    expect(computeCaptainBotsMultiplier(equip(twoHander(12)), allRounder)).toBeCloseTo(1.09489, 4) // TwoHanded, 0.26
    expect(computeCaptainBotsMultiplier(equip(polearm(8, WEAPON_CLASS.TwoHandedPolearm, 21)), allRounder)).toBeCloseTo(1.11701, 4) // Polearm, 0.24
    expect(computeCaptainBotsMultiplier(equip(polearm(8, WEAPON_CLASS.TwoHandedPolearm, 20)), allRounder)).toBeCloseTo(1.36432, 4) // Spear, 0.04
    expect(computeCaptainBotsMultiplier(equip(sword(9), shield, armor), allRounder)).toBeCloseTo(1.05301, 4) // Shield, 0.299
    expect(computeCaptainBotsMultiplier(equip(bow(8), arrows, sword(4)), archer)).toBeCloseTo(1.66972, 4) // Bow, -0.162
  })

  it('gives fewer bots for better equipment', () => {
    const multiplier = computeCaptainBotsMultiplier(equip(sword(3)), allRounder)!
    expect(computeCaptainBotsMultiplier(equip(sword(9)), allRounder)).toBeLessThan(multiplier)
    expect(computeCaptainBotsMultiplier(equip(sword(3), armor), allRounder)).toBeLessThan(multiplier)
  })

  it('does not let a cheap weapon hide a better one', () => {
    expect(strength(equip(cheapLongSpear, sword(9), shield))).toBeCloseTo(strength(equip(sword(9), shield)), 5)
    expect(strength(equip(cheapShortSpear, sword(9), shield))).toBeCloseTo(strength(equip(sword(9), shield)), 5)
    expect(strength(equip(bow(1), arrows, twoHander(9)))).toBeGreaterThanOrEqual(strength(equip(twoHander(9))))
    expect(strength(equip(crossbow(1), bolts, twoHander(9)))).toBeGreaterThanOrEqual(strength(equip(twoHander(9))))
    expect(strength(equip(javelins, twoHander(9)))).toBeGreaterThanOrEqual(strength(equip(twoHander(9))))
  })

  it('does not rate an archer as a swordsman for carrying a sword', () => {
    const archerWithSword = strength(equip(bow(8), arrows, sword(4)), archer)
    expect(archerWithSword).toBeLessThan(strength(equip(sword(4))))
    expect(archerWithSword).toBeGreaterThan(strength(equip(bow(8), arrows), archer))
    expect(strength(equip(bow(8), arrows, sword(4)))).toBeCloseTo(strength(equip(sword(4))), 5)
  })

  it('counts a weapon from the product of its skill and its proficiency', () => {
    const withSword = (powerStrike: number, oneHanded: number) =>
      strength(equip(bow(8), arrows, sword(4)), character({ powerDraw: 7, powerStrike }, { bow: 165, oneHanded }))
    const asSwordsman = strength(equip(sword(4)))
    expect(withSword(7, 0)).toBeCloseTo(asSwordsman, 5)
    expect(withSword(2, 100)).toBeCloseTo(asSwordsman, 5)
    expect(withSword(2, 50)).toBeLessThan(asSwordsman)
    expect(withSword(0, 165)).toBeLessThan(asSwordsman)
  })

  it('rates a character trained with nothing on the weapons it carries', () => {
    expect(strength(equip(sword(9), shield), untrained)).toBeCloseTo(strength(equip(sword(9), shield)), 5)
  })

  it('never gives more bots for one more item to a character trained with everything', () => {
    const loadouts = [[sword(3)], [sword(9), shield], [twoHander(6)], [glaive], [lance], [bow(9), arrows], [crossbow(5), bolts], [javelins]]
    const extras = [sword(1), sword(9), twoHander(9), shield, glaive, lance, cheapLongSpear, cheapShortSpear, bow(1), arrows, crossbow(9), bolts, javelins, mount, armor]
    for (const loadout of loadouts) {
      for (const extra of extras) {
        expect(strength(equip(...loadout, extra))).toBeGreaterThanOrEqual(strength(equip(...loadout)) - 1e-9)
      }
    }
  })

  it('does not give more bots to a rider who could fight on foot', () => {
    expect(strength(equip(lance, glaive, mount))).toBeCloseTo(strength(equip(glaive)), 5)
  })
})

describe('computeCaptainArmyMultiplier', () => {
  it('gives fewer bots when they are more expensive', () => {
    expect(computeCaptainArmyMultiplier([{ cost: 1, share: 100 }])).toBeCloseTo(1)
    expect(computeCaptainArmyMultiplier([{ cost: 2, share: 100 }])).toBeCloseTo(1 / 2)
  })

  it('uses the shares as percentages of the bots', () => {
    // 1 bot out of 4 costs 2: 5 for 4 bots.
    expect(computeCaptainArmyMultiplier([{ cost: 2, share: 25 }, { cost: 1, share: 75 }])).toBeCloseTo(4 / 5)
  })

  it('has no value without formations', () => {
    expect(computeCaptainArmyMultiplier([])).toBeNull()
    expect(computeCaptainArmyMultiplier([{ cost: 1, share: 0 }])).toBeNull()
  })
})

describe('computeCaptainBotCost', () => {
  it('rates bots without a usable weapon', () => {
    expect(computeCaptainBotCost([], allRounder)).toBeCloseTo(Math.exp(-0.42) / captainBotStrengthAverage)
  })

  it('is the inverse of the bots multiplier', () => {
    const items = equip(sword(5))
    expect(computeCaptainBotCost(items, allRounder) * computeCaptainBotsMultiplier(items, allRounder)!)
      .toBeCloseTo(1)
  })
})

describe('isUserItemUsable', () => {
  const userId = 1
  const usableItem = { item: { enabled: true }, isBroken: false, isPersonal: false, clanArmoryLender: null }

  it.each<[string, object, boolean]>([
    ['an item of the user', {}, true],
    ['a broken item', { isBroken: true }, false],
    ['an item lent to the clan armory', { clanArmoryLender: { user: { id: userId } } }, false],
    ['an item borrowed from the clan armory', { clanArmoryLender: { user: { id: 2 } } }, true],
    ['a disabled item', { item: { enabled: false } }, false],
    ['a disabled item that is personal', { item: { enabled: false }, isPersonal: true }, true],
  ])('%s', (_, userItem, expected) => {
    expect(isUserItemUsable({ ...usableItem, ...userItem } as UserItem, userId)).toBe(expected)
  })
})

describe('formation shares', () => {
  const shares = (slots: ReturnType<typeof createCaptainFormationSlots>) => getUsedCaptainFormations(slots).map(f => [f.number, f.share])

  it('has a slot for each formation', () => {
    const slots = createCaptainFormationSlots([{ number: 3, captainPresetId: 1, share: 100 }])
    expect(slots.map(s => s.captainPresetId)).toEqual([null, null, 1, null, null, null, null, null])
  })

  it('splits evenly without losing a percent', () => {
    const slots = createCaptainFormationSlots([1, 2, 5].map(number => ({ number, captainPresetId: 1, share: 0 })))
    expect(shares(splitSharesEvenly(slots))).toEqual([[1, 34], [2, 33], [5, 33]])
  })

  it.each([
    [[50, 50, 50], [34, 33, 33]],
    [[60, 40], [60, 40]],
    [[30, 10], [75, 25]],
    [[100, 1], [99, 1]],
    [[100, 0], [100, 0]],
    [[0, 0, 0], [34, 33, 33]],
  ])('scales %j to %j', (chosen, expected) => {
    const slots = createCaptainFormationSlots(chosen.map((share, i) => ({ number: i + 1, captainPresetId: 1, share })))
    expect(getUsedCaptainFormations(scaleShares(slots)).map(f => f.share)).toEqual(expected)
  })

  it('always scales to 100', () => {
    for (let a = 0; a <= 100; a += 7) {
      for (let b = 0; b <= 100; b += 3) {
        const slots = createCaptainFormationSlots([a, b, 33, 1].map((share, i) => ({ number: i + 1, captainPresetId: 1, share })))
        expect(getUsedCaptainFormations(scaleShares(slots)).reduce((sum, f) => sum + f.share, 0)).toBe(100)
      }
    }
  })

  it('has nothing to scale without formations', () => {
    expect(scaleShares(createCaptainFormationSlots([]))).toEqual(createCaptainFormationSlots([]))
  })

  it('keeps even shares even', () => {
    let slots = setFormationPreset(createCaptainFormationSlots([]), 1, 10)
    expect(shares(slots)).toEqual([[1, 100]])
    slots = setFormationPreset(slots, 2, 11)
    expect(shares(slots)).toEqual([[1, 50], [2, 50]])
    expect(shares(setFormationPreset(slots, 1, null))).toEqual([[2, 100]])
  })

  it('swaps formations with their shares', () => {
    const slots = createCaptainFormationSlots([{ number: 1, captainPresetId: 1, share: 60 }, { number: 2, captainPresetId: 2, share: 40 }])
    expect(getUsedCaptainFormations(swapFormations(slots, 1, 2))).toEqual([
      { number: 1, captainPresetId: 2, share: 40 },
      { number: 2, captainPresetId: 1, share: 60 },
    ])
    expect(shares(swapFormations(slots, 1, 8))).toEqual([[2, 40], [8, 60]])
    expect(swapFormations(slots, 1, 1)).toEqual(slots)
  })

  it('does not change the shares chosen by the player', () => {
    const slots = createCaptainFormationSlots([{ number: 1, captainPresetId: 1, share: 60 }, { number: 2, captainPresetId: 1, share: 10 }])
    expect(shares(setFormationPreset(slots, 3, 1))).toEqual([[1, 60], [2, 10], [3, 35]])
    expect(shares(setFormationPreset(slots, 2, 2))).toEqual([[1, 60], [2, 10]])
    expect(shares(setFormationPreset(slots, 2, null))).toEqual([[1, 60]])
  })
})
