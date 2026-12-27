"""survey.py <servers> <battles> [class that one side must have]: random classes, weapons of every tier and armor against each other, near even odds.

Results go to survey.jsonl. Launching it again adds battles.
"""
import json, math, os, random, sys
import numpy as np
import settings as D

OUT = os.path.join(D.RESULTS, 'survey.jsonl')
ITEMS = {i['id']: i for i in json.load(open(os.path.join(D.REPO, 'data', 'items.json'), encoding='utf8'))}
POOL = {}
for _i in ITEMS.values():
    if _i['id'].endswith('_h0') and 'disabled' not in _i['id']:
        POOL.setdefault(_i['type'], []).append(_i)
ARMOR = ('HeadArmor', 'ShoulderArmor', 'BodyArmor', 'HandArmor', 'LegArmor')
usages = lambda i: {w['itemUsage'] for w in i['weapons']}
is_pike = lambda i: 'polearm_pike' in usages(i)
is_couch = lambda i: 'polearm_couch' in usages(i)
swings = lambda i: i['weapons'][0]['swingDamage'] > 20
one_hand = lambda i: i['weapons'][0]['class'] == 'OneHandedPolearm'
FILTERS = {'polearm': lambda i: swings(i) and not one_hand(i) and not is_pike(i), 'spear': lambda i: not swings(i) and not one_hand(i) and not is_pike(i),
           'spearshield': one_hand, 'pike': is_pike, 'lance': lambda i: is_couch(i) and 180 <= i['weapons'][0]['length'] <= 250}
CLASSES = ['shield', 'onehanded', 'twohanded', 'polearm', 'spear', 'spearshield', 'pike', 'bow', 'crossbow', 'throwing', 'lancer']


def draw(rg, type_, keep=lambda i: True, target=None, spread=1.):
    """Every tier is as likely as any other."""
    L = [i for i in POOL[type_] if keep(i)]
    target = rg.uniform(0, 10.3) if target is None else target
    near = [i for i in L if abs(i['tier'] - target) < spread]
    return rg.choice(near)['id'] if near else min(L, key=lambda i: (abs(i['tier'] - target), rg.random()))['id']


def loadout(rg, c=None):
    c, level = c or rg.choice(CLASSES), rg.uniform(0, 10.3)
    armor = [draw(rg, t, target=min(10.3, max(0, level + rg.uniform(-1.5, 1.5)))) for t in ARMOR]
    one = lambda: draw(rg, 'OneHandedWeapon')
    shield = lambda: draw(rg, 'Shield')
    if c == 'shield': w = [one(), shield()]
    elif c == 'onehanded': w = [one()]
    elif c == 'twohanded': w = [draw(rg, 'TwoHandedWeapon')]
    elif c in ('polearm', 'spear'): w = [draw(rg, 'Polearm', FILTERS[c])]
    elif c == 'spearshield': w = [draw(rg, 'Polearm', FILTERS[c]), shield()]
    elif c == 'pike': w = [draw(rg, 'Polearm', FILTERS[c]), one()]
    elif c == 'bow': w = [draw(rg, 'Bow')] + [draw(rg, 'Arrows')] * 2 + [one()]
    elif c == 'crossbow': w = [draw(rg, 'Crossbow')] + [draw(rg, 'Bolts')] * 2 + [draw(rg, 'TwoHandedWeapon')]
    elif c == 'throwing': w = [draw(rg, 'Thrown')] * 2 + [draw(rg, 'Polearm', FILTERS['polearm'])]
    else:
        mount = draw(rg, 'Mount')
        family = ITEMS[mount]['mount']['familyType']
        w = [draw(rg, 'Polearm', FILTERS['lance']), mount]
        if rg.random() < .5:
            w.insert(1, draw(rg, 'Polearm', FILTERS['polearm']))
        if rg.random() < .75:
            w.append(draw(rg, 'MountHarness', lambda i: i['armor']['familyType'] == family))
    return dict(cls=c, items=armor + w)


def basics(l):
    """Class, armor points and tier of each kind of weapon: enough to keep the battles close."""
    f = {'class:' + l['cls']: 1., 'armor': 0.}
    for i in map(ITEMS.get, l['items']):
        if 'armor' in i and i['type'] != 'MountHarness':
            f['armor'] += sum(v for k, v in i['armor'].items() if k.endswith('Armor')) / 100
        else:
            k = f'{l["cls"]}:{i["type"]}'
            f[k] = i['tier'] / 10
    return f


def matrix(rows, features, names=None):
    X = [{'bots': math.log(r['na'] / r['nb'])} for r in rows]
    for x, r in zip(X, rows):
        fa, fb = features(r['a']), features(r['b'])
        for k in set(fa) | set(fb):
            x[k] = fa.get(k, 0) - fb.get(k, 0)
    names = names or sorted({k for x in X for k in x})
    return np.array([[x.get(k, 0.) for k in names] for x in X]), names


def load():
    return [json.loads(l) for l in open(OUT)] if os.path.exists(OUT) else []


def main():
    import fleet, items_model
    rows, target = load(), int(sys.argv[2])
    start, rg = len(rows), random.Random()
    model, flying, n, lost = [{}], [0], [0], [0]

    def learn():
        if len(rows) >= 60:
            X, names = matrix(rows, basics)
            w = dict(zip(names, items_model.fit(X, np.array([r['margin'] for r in rows]), names, .5)))
            if w['bots'] > .3:
                model[0] = {k: v / w['bots'] for k, v in w.items()}
    learn()
    guess = lambda l: sum(model[0].get(k, .2 * (k == 'armor')) * v for k, v in basics(l).items())

    def next_battle():
        if len(rows) - start + flying[0] >= target:
            return None if flying[0] else False
        a, b = loadout(rg, sys.argv[3] if len(sys.argv) > 3 else None), loadout(rg)
        if rg.random() < .5:
            a, b = b, a
        total = rg.choice((140, 200, 280))
        ratio = math.exp(max(-2, min(2, guess(b) - guess(a) + rg.uniform(-.3, .3))))
        na = max(10, min(total - 10, round(total * ratio / (1 + ratio))))
        flying[0] += 1; n[0] += 1
        return dict(id=f'{os.getpid()}-{n[0]}', distance=D.DISTANCE, attackers=[(na, a['items'])], defenders=[(total - na, b['items'])], row=dict(a=a, b=b, na=na, nb=total - na))

    def on_result(b, r):
        flying[0] -= 1
        if r is None:
            lost[0] += 1
            fleet.say(f'lost: {b["row"]["a"]["cls"]} {b["row"]["b"]["cls"]}')
            return
        rows.append(dict(b['row'], margin=round(r['health'][0] - r['health'][1], 4), alive=r['alive'], seconds=r['seconds'], fps=r['fps'], held=r['held'], missiles=r['missiles']))
        with open(OUT, 'a') as f:
            f.write(json.dumps(rows[-1]) + '\n')
        if len(rows) % 50 == 0:
            learn()
        if len(rows) % 100 == 0:
            fleet.say(f'{len(rows)} battles, last 100: mean margin {np.mean([abs(r["margin"]) for r in rows[-100:]]):.2f}, {np.mean([r["seconds"] for r in rows[-100:]]):.0f}s, fps min {min(r["fps"] for r in rows[-100:]):.0f}, timeouts {sum(r["seconds"] > 239 for r in rows[-100:])}, lost {lost[0]}')

    fleet.run(int(sys.argv[1]), next_battle, on_result)
    fleet.say('done')


if __name__ == '__main__':
    main()
