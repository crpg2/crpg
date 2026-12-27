"""Describes the gear of a bot for the fits."""
import os
os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import math
import survey as V

lg = lambda v: math.log(max(v, 1))
SIDE = {'bow': 'OneHandedWeapon', 'crossbow': 'TwoHandedWeapon', 'throwing': 'Polearm', 'pike': 'OneHandedWeapon'}
AMMO = ('Arrows', 'Bolts')


def parts(l):
    I = [V.ITEMS[i] for i in l['items']]
    armor = [i for i in I if 'armor' in i and i['type'] != 'MountHarness']
    gear = {}
    for i in I:
        if i in armor or i['type'] in gear:
            continue
        role = i['type'] if i['type'] in AMMO + ('Shield', 'Mount', 'MountHarness') else 'side' if SIDE.get(l['cls']) == i['type'] or l['cls'] == 'lancer' and not V.FILTERS['lance'](i) else 'main'
        gear[role] = i
    return armor, gear


def melee(i):
    power = lambda w: max(w['swingDamage'] * w['swingSpeed'], .8 * w['thrustDamage'] * w['thrustSpeed'])
    w = max(i['weapons'], key=power)
    s = w['swingDamage'] * w['swingSpeed'] >= .8 * w['thrustDamage'] * w['thrustSpeed']
    k = 'swing' if s else 'thrust'
    t = w[k + 'DamageType']
    return dict(damage=lg(w[k + 'Damage']), speed=lg(w[k + 'Speed']), reach=lg(w['length']), handling=lg(w['handling']), thrusts=float(not s), pierce=float(t == 'Pierce'), blunt=float(t == 'Blunt'))


def features(l, kind):
    c, (armor, gear) = l['cls'], parts(l)
    f = {'class:' + c: 1.}
    if kind == 'class':
        return f
    if kind == 'price':
        return {'price': math.log(100 + sum(i['price'] for i in armor) + sum(i['price'] * (2 if r in AMMO or c == 'throwing' and r == 'main' else 1) for r, i in gear.items()))}
    pts = {p: sum(i['armor'][p + 'Armor'] for i in armor) / 100 for p in ('head', 'body', 'arm', 'leg')}
    if 'parts' in kind:
        f |= {'armor ' + p: v for p, v in pts.items()}
    else:
        f['armor'] = sum(pts.values())
    if 'curve' in kind:
        f['armor2'] = sum(pts.values()) ** 2
    if c == 'lancer' and 'side' not in gear:
        f['lancer:no side'] = 1.
    for role, i in gear.items():
        k = role if role in ('Mount', 'MountHarness') else f'{c}:{role}'
        t = i['tier'] / 10
        if 'tier' in kind or role in ('Mount', 'MountHarness', *AMMO) and 'stats' not in kind:
            f[k] = t
            if 'curve' in kind:
                f[k + '^2'] = t * t
        if 'logprice' in kind:
            f[k + ' price'] = math.log(100 + i['price'])
        if 'stats' in kind:
            w = i['weapons'][0] if i['weapons'] else None
            if role in ('main', 'side') and i['type'] not in ('Bow', 'Crossbow', 'Thrown'):
                f |= {f'{k} {a}': v for a, v in melee(i).items()}
            elif role == 'main':
                w = max(i['weapons'], key=lambda w: w['missileSpeed'])
                f |= {f'{k} damage': lg(w['thrustDamage'] or w['swingDamage']), f'{k} speed': lg(w['thrustSpeed']), f'{k} missile': lg(w['missileSpeed']), f'{k} accuracy': lg(w['accuracy'])}
                if i['type'] == 'Thrown':
                    f[f'{k} stack'] = lg(w['stackAmount'])
            elif role in AMMO:
                f |= {f'{k} damage': w['thrustDamage'] / 10, f'{k} stack': lg(w['stackAmount'])}
            elif role == 'Shield':
                f |= {'shield hp': lg(w['stackAmount']), 'shield size': lg(w['length']), 'shield speed': lg(w['swingSpeed']), 'shield armor': w['bodyArmor'] / 10}
            elif role == 'Mount':
                m = i['mount']
                f |= {'horse hp': lg(m['hitPoints']), 'horse speed': lg(m['speed']), 'horse maneuver': lg(m['maneuver']), 'horse charge': lg(m['chargeDamage'])}
            elif role == 'MountHarness':
                f['horse armor'] = i['armor']['bodyArmor'] / 100
    return f
