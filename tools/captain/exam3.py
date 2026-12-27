"""exam3.py <servers> <matchups>: new random teams, bots shared by the formula corrected with team fights or by price, from both ends of the field."""
import json, math, os, random, sys
import numpy as np
import settings as D, exam2 as E, survey as V, teams as T, team_fit as F

OUT = os.path.join(D.RESULTS, 'exam3.jsonl')
RULES = ('corrected', 'price')
load = lambda: [json.loads(l) for l in open(OUT)] if os.path.exists(OUT) else []


def strengths():
    F.setup()
    X, y = F.data([r for r in T.load() if r['fps'] >= 18])
    p = F.fit(X, y, 'class')
    fix = dict(zip(V.CLASSES, p[2:2 + len(V.CLASSES)]))
    return {'corrected': lambda l: F.RAW(l) * math.exp(fix[l['cls']]), 'price': F.base['price']}, len(y)


def main():
    import fleet
    s, n0 = strengths()
    fleet.say(f'formula fitted on {n0} team fights')
    rg, jobs = random.Random(2026), []
    for m in range(int(sys.argv[2])):
        teams = [[V.loadout(rg) for _ in range(4)] for _ in range(2)]
        for rule in RULES:
            c = E.counts(teams, s[rule])
            jobs += [dict(matchup=m, rule=rule, first=f, teams=teams, counts=c, tactic=('charge', 'hold,support')[m % 2]) for f in (True, False)]
    jobs.reverse()
    flying, n = [0], [0]

    def next_battle():
        if not jobs:
            return None if flying[0] else False
        j = jobs.pop(); flying[0] += 1; n[0] += 1
        a = [[(c, l['items']) for c, l in zip(cs, t)] for cs, t in zip(j['counts'], j['teams'])]
        return dict(id=f'{os.getpid()}-{n[0]}', distance=D.DISTANCE, attackers=a[not j['first']], defenders=a[j['first']], tactic=j['tactic'], job=j)

    def on_result(b, r):
        flying[0] -= 1
        if r is None:
            jobs.append(b['job']); return
        i = 0 if b['job']['first'] else 1
        with open(OUT, 'a') as f:
            f.write(json.dumps(dict(b['job'], margin=r['health'][i] - r['health'][1 - i], seconds=r['seconds'], fps=r['fps'], troops=r['troops'])) + '\n')

    fleet.run(int(sys.argv[1]), next_battle, on_result)


def report():
    by, rg = {}, np.random.default_rng(0)
    for r in load(): by.setdefault(r['matchup'], {})[r['rule'], r['first']] = r['margin']
    full = [v for v in by.values() if len(v) == 4]
    rms, U = lambda v: float(np.sqrt(np.mean(np.square(v)))), {}
    print(len(full), 'matchups, both ends of the field')
    for rule in RULES:
        a, b = [np.array([v[rule, f] for v in full]) for f in (True, False)]
        U[rule] = u = (a + b) / 2
        q = [rms(u[rg.integers(len(u), size=len(u))]) for _ in range(2000)]
        print(f'{rule:10s} unfairness {rms(u):.3f} [{np.quantile(q, .1):.3f} {np.quantile(q, .9):.3f}] typical {np.median(abs(u)):.2f} worst {abs(u).max():.2f} lopsided {np.mean(abs(u) > .5):.0%} | winner changes with the side {np.mean(a * b < 0):.0%} | luck {rms((a - b) / 2):.2f}')
    d = U[RULES[0]] ** 2 - U['price'] ** 2
    print(f'{RULES[0]} minus price {d.mean():+.4f} +- {d.std() / len(d) ** .5:.4f}, {RULES[0]} fairer in {np.mean(abs(U[RULES[0]]) < abs(U["price"])):.0%}')


if __name__ == '__main__':
    report() if sys.argv[1] == 'report' else main()
