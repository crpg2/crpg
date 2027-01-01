"""team_fit.py: corrects the single-fight strengths with team fights."""
import os
os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import math, numpy as np
from scipy.optimize import least_squares
import exam2 as E, survey as V, survey_report as S

base = E.fit_rules()
C = V.CLASSES


def data(rows):
    """Per captain: side, bots, log strength from single fights, class, armor and weapon part."""
    A = []
    for r in rows:
        for s, (t, c) in enumerate(zip(r['teams'], r['counts'])):
            for l, n in zip(t, c):
                armor, gear = S.parts(l)
                pts = sum(v for i in armor for k, v in i['armor'].items() if k.endswith('Armor')) / 100
                A.append((s, n, math.log(RAW(l)), C.index(l['cls']), pts, gear['main']['tier'] / 10, r['tactic'] != 'charge'))
    return np.array(A, float).reshape(len(rows), 8, 7), np.array([r['margin'] for r in rows])


def predict(p, D, kind):
    k, side = math.exp(p[0]), p[1]
    x = D[:, :, 2].copy()
    if kind != 'none':
        i = D[:, :, 3].astype(int)
        x += p[2:2 + len(C)][i]
    if kind in ('all', 'all+tactic'):
        x += p[13] * D[:, :, 4] + p[14] * (D[:, :, 5] - .5)
    if kind == 'all+tactic':
        x += p[15:15 + len(C)][i] * (D[:, :, 6] - .5)
    f = D[:, :, 1] * np.exp(x)
    a = (f * (D[:, :, 0] == 0)).sum(1); b = (f * (D[:, :, 0] == 1)).sum(1)
    return np.tanh(k * np.log(a / b) + side)


def fit(D, y, kind):
    n = 2 + len(C) + 2 + len(C)
    pull = np.r_[0, 1, np.full(len(C), 1.2), 2, 1, np.full(len(C), 2.)] * RIDGE
    return least_squares(lambda p: np.r_[(predict(p, D, kind) - y), pull * p], np.r_[.3, np.zeros(n - 1)]).x


RAW = lambda l: MOUNTED(l)
MOUNTED = None
RIDGE = .35


def setup():
    global MOUNTED
    import items_model as M
    R = [r for r in V.load() if r['fps'] >= 18]
    kind = 'armor tier curve'
    X, names = V.matrix(R, lambda l: S.features(l, kind))
    w = dict(zip(names, M.fit(X, np.array([r['margin'] for r in R]), names, .5))); b = w.pop('bots')
    MOUNTED = lambda l: math.exp(sum(w.get(k, 0) * v for k, v in S.features(l, kind).items()) / b)
