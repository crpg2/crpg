"""plans.py <servers> <name> <draws> [charge|stand|noplan] [seed]: random captains against each battle plan of the AI.
plans.py report <name> [name ...]: how often the AI won.

A draw is one captain per class, each of them against every plan. The men are shared like in captain mode. The captain's
army charges, or stands still with stand. With noplan, the troops of the plan charge too: tells what its tactics are worth.
Results go to plans_<name>.jsonl, launching it again only fights the battles that are missing. The same seed gives the
same captains, to compare two versions of the AI.
"""
import collections, json, os, random, sys
import settings as D, survey as V

PLANS = ('EliteAssault', 'ShieldAssault', 'SplitAttack', 'ShootingLine', 'HighGround')
TACTICS = {'charge': 'charge,plan,even,quick', 'stand': 'charge,stand,plan,even,quick', 'noplan': 'charge,even,quick'}
MAP, DISTANCE, SIZE = 'crpg_captain_howlingmeadow', 220, 120
KEY = ('seed', 'draw', 'cls', 'plan', 'captain')


def path(name):
    return os.path.join(D.RESULTS, f'plans_{name}.jsonl')


def load(name):
    if not os.path.exists(path(name)):
        return []
    with open(path(name)) as f:
        return [json.loads(l) for l in f]


def report(names):
    won = lambda R: f'{sum(r["margin"] > 0 for r in R)}/{len(R)} {sum(r["margin"] for r in R) / len(R):+.2f}' if R else '-'
    for name in names:
        if not load(name):
            print(f'{name}: no battle yet')
    for name, captain in [(n, c) for n in names for c in TACTICS]:
        rows, cells = [r for r in load(name) if r['captain'] == captain], collections.defaultdict(list)
        if not rows:
            continue
        for r in rows:
            for c in (r['cls'], 'all'):
                for p in (r['plan'], 'all'):
                    cells[c, p].append(r)
        print(f'{name}, {captain}: battles won by the AI, and its share of health left minus the one of the captain. '
              f'Slowest server: {min(r["fps"] for r in rows):.0f} ticks/s')
        print(' ' * 12, *[p.rjust(14) for p in (*PLANS, 'all')])
        for c in (*V.CLASSES, 'all'):
            if cells[c, 'all']:
                print(c.ljust(12), *[won(cells[c, p]).rjust(14) for p in (*PLANS, 'all')])


def main(servers, name, draws, captain='charge', seed='1'):
    import fleet
    fleet.MAP = MAP
    rg, done, flying, sent = random.Random(int(seed)), {tuple(r[k] for k in KEY) for r in load(name)}, [0], [0]
    queue = []
    for draw in range(int(draws)):
        for c in V.CLASSES:
            items = V.loadout(rg, c)['items']
            queue += [dict(seed=int(seed), draw=draw, cls=c, plan=p, captain=captain, items=items) for p in PLANS]
    queue = [b for b in queue if tuple(b[k] for k in KEY) not in done]
    fleet.say(f'{len(queue)} battles to fight')
    if not queue:
        return report([name])

    def next_battle():
        if not queue:
            return None if flying[0] else False
        row = queue.pop(0)
        flying[0] += 1; sent[0] += 1
        return dict(id=f'{os.getpid()}-{sent[0]}', distance=DISTANCE, attackers=[(SIZE, row['items'])],
                    defenders=[(SIZE, ['plan=' + row['plan']])], tactic=TACTICS[captain], row=row)

    def on_result(b, r):
        flying[0] -= 1
        row = b['row']
        if r is None:
            row['tries'] = row.get('tries', 0) + 1
            if row['tries'] < 2:
                queue.append(row)
            else:
                fleet.say(f'lost: {row["cls"]} against {row["plan"]}')
            return
        r['margin'] = round(r['health'][1] - r['health'][0], 4)
        with open(path(name), 'a') as f:
            f.write(json.dumps({**row, **r}) + '\n')

    fleet.run(int(servers), next_battle, on_result)
    report([name])


if __name__ == '__main__':
    report(sys.argv[2:]) if sys.argv[1] == 'report' else main(*sys.argv[1:])
