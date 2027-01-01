"""teams.py <servers> <battles>: random teams of four captains, to fit strengths where they are used. Adds to teams.jsonl.

Ranged troops charge at once in half of the battles, and hold until their allies fight in the others. Bot counts are around
even for the current best formula, with some noise, so that the effect of numbers can be told apart from that of gear.
"""
import json, math, os, random, sys
import settings as D, exam2 as E, survey as V

OUT = os.path.join(D.RESULTS, 'teams.jsonl')
load = lambda: [json.loads(l) for l in open(OUT)] if os.path.exists(OUT) else []


def main():
    import fleet
    s, rg = E.fit_rules()['tier'], random.Random()
    left, flying, n = [int(sys.argv[2])], [0], [0]

    def next_battle():
        if left[0] <= 0:
            return None if flying[0] else False
        left[0] -= 1; flying[0] += 1; n[0] += 1
        teams = [[V.loadout(rg) for _ in range(4)] for _ in range(2)]
        noise = {id(c): math.exp(rg.gauss(0, .25)) for t in teams for c in t}
        counts = E.counts(teams, lambda c: s(c) * noise[id(c)])
        tactic = rg.choice(('charge', 'hold,support'))
        a = [[(c, l['items']) for c, l in zip(cs, t)] for cs, t in zip(counts, teams)]
        return dict(id=f'{os.getpid()}-{n[0]}', distance=D.DISTANCE, attackers=a[0], defenders=a[1], tactic=tactic, row=dict(teams=teams, counts=counts, tactic=tactic))

    def on_result(b, r):
        flying[0] -= 1
        if r is None: return
        with open(OUT, 'a') as f:
            f.write(json.dumps(dict(b['row'], margin=r['health'][0] - r['health'][1], seconds=r['seconds'], fps=r['fps'], troops=r['troops'])) + '\n')
        k = sum(1 for _ in open(OUT))
        if k % 50 == 0: fleet.say(f'{k} battles')

    fleet.run(int(sys.argv[1]), next_battle, on_result)


if __name__ == '__main__':
    main()
