"""Shares the bots of two teams by strength. tier is fitted on the survey, price is (100 + price of the gear)^0.2."""
import math
import numpy as np
import settings as D, survey as V, survey_report as S, items_model as M

RULES = {'tier': 'armor tier curve', 'price': None}


def on_foot(l):
    """A lancer without a horse, so that dismounting never gives more infantry."""
    if l['cls'] != 'lancer':
        return l
    items = [i for i in l['items'] if V.ITEMS[i]['type'] not in ('Mount', 'MountHarness')]
    swinging = [i for i in items if V.ITEMS[i]['type'] == 'Polearm' and V.FILTERS['polearm'](V.ITEMS[i])]
    weapon = swinging or [i for i in items if V.ITEMS[i]['type'] == 'Polearm']
    return dict(cls='polearm' if swinging else 'spear', items=[i for i in items if V.ITEMS[i]['type'] != 'Polearm'] + weapon[:1])


def fit_rules():
    R = [r for r in V.load() if r['fps'] >= 18]
    y, out = np.array([r['margin'] for r in R]), {}
    for rule, kind in RULES.items():
        if kind:
            X, names = V.matrix(R, lambda l: S.features(l, kind))
            w = dict(zip(names, M.fit(X, y, names, .5)))
            b = w.pop('bots')
            out[rule] = lambda l, w=w, b=b, kind=kind: math.exp(sum(w.get(k, 0) * v for k, v in S.features(l, kind).items()) / b)
            if rule == 'tier':
                out['tier'] = lambda l, s=out['tier']: max(s(l), s(on_foot(l)))
    out['price'] = lambda l: math.exp(S.features(l, 'price')['price']) ** .2
    return out


def counts(teams, s):
    """Every captain of a team gets the same strength, and both teams the same total."""
    w = [[1 / s(c) for c in t] for t in teams]
    power = [len(t) / sum(x) for t, x in zip(teams, w)]  # of one bot, on average
    n0 = round(D.BOTS * power[1] / (power[0] + power[1]))
    result = []
    for n, x in zip((n0, D.BOTS - n0), w):
        q = [n * v / sum(x) for v in x]
        c = [int(v) for v in q]
        for i in sorted(range(len(c)), key=lambda i: c[i] - q[i])[:n - sum(c)]:
            c[i] += 1
        result.append(c)
    return result
