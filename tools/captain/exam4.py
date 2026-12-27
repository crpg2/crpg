"""exam4.py <servers> <matchups>: class + armor + one straight line per tier, fitted on the survey, teams and exam3, against price, on teams nobody has used."""
import math, os, random, sys
import numpy as np
import exam3 as X, exam2 as E, launch_fit as L, survey as V, teams as T

EXAM3 = X.load()
X.OUT = os.path.join(X.D.RESULTS, 'exam4.jsonl')
X.RULES = ('game', 'price')
STYLES = {'onehanded': 'OneHanded', 'shield': 'Shield', 'twohanded': 'TwoHanded', 'polearm': 'Polearm', 'spear': 'Spear', 'spearshield': 'SpearShield', 'pike': 'Pike', 'bow': 'Bow', 'crossbow': 'Crossbow', 'throwing': 'Throwing'}
S, ARMOR = {}, 0.
PROFICIENCY = {'bow': 'Bow', 'crossbow': 'Crossbow', 'throwing': 'Thrown', 'pike': 'Polearm'}


def fit():
    """Base, then what each tier of the main and of the backup weapon adds."""
    global ARMOR
    DS, yS = L.pack([r for r in V.load() if r['fps'] >= 18], 0)
    DT, yT = L.pack([r for r in T.load() if r['fps'] >= 18], 1)
    DE, yE = L.pack(EXAM3, 1)
    base, armor, main, side, _ = L.unpack(L.fit('full', DS, yS, np.concatenate([DT, DE]), np.r_[yT, yE]), 'full')
    for c, style in STYLES.items():
        i = L.C.index(c)
        S[style] = [round(float(base[i] - base[L.C.index('twohanded')]), 2), round(float(main[i]) / 10, 3), round(float(side[i]) / 10, 3) if c in L.SIDE else 0]
    ARMOR = round(armor / 100, 4)
    return len(yT) + len(yE)


def game(l):
    items = [V.ITEMS[i] for i in l['items']]
    shield = any(i['type'] == 'Shield' for i in items)
    weapons = [i for i in items if i['type'] in ('OneHandedWeapon', 'TwoHandedWeapon', 'Polearm', 'Bow', 'Crossbow', 'Thrown')]
    best = PROFICIENCY.get(l['cls'], weapons[0]['type'])

    def style(w):
        t, first = w['type'], w['weapons'][0]
        if t == 'OneHandedWeapon': return 'Shield' if shield else 'OneHanded'
        if t == 'Polearm':
            if any(u['itemUsage'] == 'polearm_pike' for u in w['weapons']): return 'Pike'
            if shield and first['class'] == 'OneHandedPolearm': return 'SpearShield'
            return 'Polearm' if first['swingDamage'] > 20 else 'Spear'
        return {'TwoHandedWeapon': 'TwoHanded', 'Bow': 'Bow', 'Crossbow': 'Crossbow', 'Thrown': 'Throwing'}[t]

    def value(w):
        k = S[style(w)]
        backup = max([o['tier'] for o in weapons if o['type'] != w['type']] or [0])
        return k[0] + k[1] * min(max(w['tier'], 0), 10) + k[2] * min(max(backup, 0), 10)

    armor = sum(v for i in items if 'armor' in i and i['type'] != 'MountHarness' for k, v in i['armor'].items() if k.endswith('Armor'))
    return math.exp(max(value(w) for w in weapons if w['type'] == best) + ARMOR * armor)


def strengths():
    n = fit()
    return {'game': game, 'price': E.fit_rules()['price']}, n


X.strengths = strengths
_random = random.Random
X.random = type('R', (), {'Random': staticmethod(lambda seed: _random(4004))})

if __name__ == '__main__':
    X.report.__globals__['RULES'] = X.RULES
    X.report() if sys.argv[1] == 'report' else X.main()
