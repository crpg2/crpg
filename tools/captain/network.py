"""network.py <players:packets> [...]: speed and traffic of captain mode with 800 bots and real connections.

One server per argument, all at the same time. 100:1,2,3 has 100 players and tries 1, 2 then 3 packets per frame. With 0, the
network code of the game isn't patched, so it can't be tried with other numbers on the same server. Needs the .NET 10 SDK.
See TestNetwork in CaptainSelfTest.cs and FakeClients.cs. Each server gets CRPG_NETWORK_CORES cores of the second half of the
processor, and the clients get the last two.
"""
import os, subprocess, sys, time
from datetime import datetime, timedelta
import fleet

TIMEOUT = 240
CLIENTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'FakeClients.cs')
CORES = int(os.environ.get('CRPG_NETWORK_CORES', '3'))
WINDOW = ('time', 'packets', 'fps', 'slowest ms', 'cpu cores', 'bots', 'connected')


def threads(first_core, count):
    return sum(3 << 2 * core for core in range(first_core, first_core + count))


def keep_on(process, mask):
    """The game changes its own affinity, but it can't leave the one of its job."""
    job, limits = fleet.check(fleet.k.CreateJobObjectW(None, None)), fleet.JobLimits(flags=0x10, affinity=mask)
    fleet.check(fleet.k.SetInformationJobObject(job, 9, fleet.C.byref(limits), fleet.C.sizeof(limits)))
    fleet.check(fleet.k.AssignProcessToJobObject(job, process))


def received(clients, end):
    """Average of the 3 seconds before the end of a measure."""
    rows, end = [], datetime.strptime(end, '%H:%M:%S')
    for l in clients:
        fields = l.split('|')
        if fields[0] == 'CLIENTS' and timedelta(0) <= end - datetime.strptime(fields[1], '%H:%M:%S') < timedelta(seconds=3):
            rows.append([int(f) for f in fields[2:]])
    return [round(sum(c) / len(rows)) for c in zip(*rows)] or ['no data']


def main(variants):
    for variant in variants:
        packets = variant.split(':')[1].split(',')
        if '0' in packets and len(packets) > 1:
            raise SystemExit(f'The patch stays for as long as the server runs, give 0 its own server: {variant}')
    half = os.cpu_count() // 4  # First core of the second half, with two threads per core.
    if half + CORES * len(variants) > 2 * half - 2:
        raise SystemExit('Not enough cores, lower CRPG_NETWORK_CORES or try fewer variants')
    subprocess.run(['dotnet', 'build', CLIENTS, '-v', 'q', '--nologo'], check=True, stdout=subprocess.DEVNULL)
    fleet.prepare()
    tests = []
    for i, variant in enumerate(variants):
        players, packets = variant.split(':')
        results = os.path.join(fleet.S, f'network_{i}.txt')
        if os.path.exists(results):
            os.remove(results)
        os.environ['CRPG_TEST_MAX_PACKETS'] = packets
        handle, pid = fleet.launch_test(f'network{players}', 7271 + i, results, '/tickrate 240')  # Like the real servers.
        keep_on(handle, threads(half + i * CORES, CORES))
        with open(results.replace('.txt', '_clients.txt'), 'w') as output:
            clients = subprocess.Popen(['dotnet', 'run', '--no-build', CLIENTS, '--', str(7271 + i), results, f'{threads(2 * half - 2, 2):x}'], stdout=output)
        fleet.check(fleet.k.AssignProcessToJobObject(fleet.JOB, int(clients._handle)))  # They stop with the servers.
        tests.append((variant, results, handle, clients, pid))
    start, failed = time.time(), False
    try:
        for variant, results, handle, clients, _ in tests:
            lines, exited = [], False
            while 'DONE' not in lines and not exited and time.time() - start < TIMEOUT:
                time.sleep(1)
                fleet.check_connections({pid for *_, pid in tests})
                exited = fleet.k.WaitForSingleObject(handle, 0) == 0
                lines = open(results).read().splitlines() if os.path.exists(results) else []
            failed |= report(variant, lines, open(results.replace('.txt', '_clients.txt')).read().splitlines())
            clients.kill()
    finally:
        fleet.k.TerminateJobObject(fleet.W.HANDLE(fleet.JOB), 0)
    return failed


def report(variant, lines, clients):
    print(f'\nServer {variant}')
    print(*[l for l in lines if l.startswith('FAIL')], sep='\n')
    print(*WINDOW, 'alive: players, packets/s, kbit/s each', 'others: players, packets/s, kbit/s each', sep=' | ')
    windows = [l.split('|')[1:] for l in lines if l.startswith('WINDOW')]
    for window in windows:
        print(*window, *received(clients, window[0]), sep=' | ')
    return 'DONE' not in lines or not windows


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
