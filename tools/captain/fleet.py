"""Runs Bannerlord servers that fight the battles they are given, see CaptainSimulation.cs.

The servers run without a console, on their own invisible desktop, so that no window can show up or take the focus.
They belong to a job object: they all stop with this script, however it ends.
"""
import ctypes as C, os, subprocess, time
from ctypes import wintypes as W
import settings as D

S = D.RESULTS
CONFIG = os.path.join(S, 'server.txt')
BIN = os.path.join(os.environ['MB_SERVER_PATH'], 'bin', 'Win64_Shipping_Server')
DLL = os.path.join(os.environ['MB_SERVER_PATH'], 'Modules', 'cRPG', 'bin', 'Win64_Shipping_Server', 'Crpg.Module.dll')
THIS_PC = ('0.0.0.0:', '127.', '[::]:', '[::1]:')
DESKTOP = 'crpg_servers'
LIFETIME = 3000  # The warmup ends after an hour, even in the middle of a battle.
MAP = 'crpg_battle_ruinedbattlement'
k = C.WinDLL('kernel32', use_last_error=True)
u = C.WinDLL('user32', use_last_error=True)


class StartupInfo(C.Structure):
    _fields_ = [('cb', W.DWORD), ('r1', W.LPWSTR), ('desktop', W.LPWSTR), ('title', W.LPWSTR)] + [
        (n, W.DWORD) for n in ('x', 'y', 'w', 'h', 'cw', 'ch', 'fill', 'flags')] + [
        ('show', W.WORD), ('cb2', W.WORD), ('r2', C.c_void_p), ('i', W.HANDLE), ('o', W.HANDLE), ('e', W.HANDLE)]


class ProcessInfo(C.Structure):
    _fields_ = [('process', W.HANDLE), ('thread', W.HANDLE), ('pid', W.DWORD), ('tid', W.DWORD)]


class JobLimits(C.Structure):  # JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    _fields_ = [('t1', C.c_int64), ('t2', C.c_int64), ('flags', W.DWORD), ('min', C.c_size_t), ('max', C.c_size_t),
                ('active', W.DWORD), ('affinity', C.c_size_t), ('priority', W.DWORD), ('sched', W.DWORD),
                ('io', C.c_uint64 * 6), ('mem', C.c_size_t * 4)]


k.CreateJobObjectW.restype = u.CreateDesktopW.restype = W.HANDLE
k.SetThreadExecutionState.argtypes = [W.DWORD]
k.CreateJobObjectW.argtypes = [C.c_void_p, W.LPCWSTR]
k.SetInformationJobObject.argtypes = [W.HANDLE, C.c_int, C.c_void_p, W.DWORD]
k.AssignProcessToJobObject.argtypes = [W.HANDLE, W.HANDLE]
k.TerminateProcess.argtypes = [W.HANDLE, W.UINT]
k.WaitForSingleObject.argtypes = [W.HANDLE, W.DWORD]
k.ResumeThread.argtypes = k.CloseHandle.argtypes = [W.HANDLE]
k.CreateProcessW.argtypes = [W.LPCWSTR, W.LPWSTR, C.c_void_p, C.c_void_p, W.BOOL, W.DWORD, C.c_void_p, W.LPCWSTR, C.c_void_p, C.c_void_p]
u.CreateDesktopW.argtypes = [W.LPCWSTR, C.c_void_p, C.c_void_p, W.DWORD, W.DWORD, C.c_void_p]


def check(result):
    if not result:
        raise C.WinError(C.get_last_error())
    return result


def launch(args):
    info, process = StartupInfo(desktop='WinSta0\\' + DESKTOP, flags=1), ProcessInfo()
    info.cb = C.sizeof(info)
    flags = 0x4 | 0x4000 | 0x08000000  # CREATE_SUSPENDED, BELOW_NORMAL_PRIORITY_CLASS, CREATE_NO_WINDOW
    check(k.CreateProcessW(None, C.create_unicode_buffer(args), None, None, False, flags, None, BIN, C.byref(info), C.byref(process)))
    check(k.AssignProcessToJobObject(JOB, process.process))
    k.ResumeThread(process.thread)
    k.CloseHandle(process.thread)
    return process.process, process.pid


def launch_test(section, port, results, options=''):
    return launch(f'"{BIN}\\DedicatedCustomServer.Starter.exe" _MODULES_*Native*Multiplayer*cRPG*_MODULES_ '
                  f'/dedicatedcustomserverconfigfile {CONFIG} /port {port} /playerhosteddedicatedserver '
                  f'/no_watchdog {options} /crpg_captain_test {section} {port} {results}')


class Server:
    def __init__(self, index):
        self.index, self.starts, self.handle = index, 0, None
        self.battle, self.sent = None, 0

    def start(self):
        self.starts += 1
        self.results = os.path.join(S, f'duel_{os.getpid()}_{self.index + 1}_{self.starts}.txt')
        self.started = time.time()
        os.environ['CRPG_TEST_SCENE'] = MAP
        self.handle, self.pid = launch_test(f'simulation{self.index + 1}', 7231 + self.index, self.results)

    def problem(self):
        if k.WaitForSingleObject(self.handle, 0) == 0:
            if not os.path.exists(self.results):
                return 'exited'
            with open(self.results) as f:
                return next((f'exited ({l.strip()})' for l in f if l.startswith('FAIL')), 'exited')
        try:
            age = time.time() - os.path.getmtime(self.results)
        except OSError:
            age = time.time() - self.started
        return 'frozen' if age > 60 and time.time() - self.started > 300 else None

    def restart(self):
        k.TerminateProcess(self.handle, 1)
        k.WaitForSingleObject(self.handle, 10000)
        k.CloseHandle(self.handle)
        self.start()


def replace(source, target):
    while True:
        try:
            return os.replace(source, target)
        except PermissionError:  # The server is reading it.
            time.sleep(0.02)


def say(text):
    print(time.strftime('%H:%M:%S'), text, flush=True)


def check_offline():
    with open(DLL, 'rb') as f:
        if b'OfflineServer' not in f.read():
            raise SystemExit(f'Its servers would call the TaleWorlds services, make a Debug build of the mod: {DLL}')
    for name in ('Watchdog', 'symsrv.dll'):
        if os.path.exists(os.path.join(BIN, name)):
            raise SystemExit(f'It can go online when a server crashes, rename it in a copy of the server: {os.path.join(BIN, name)}')


def check_connections(pids):
    """In case an update of the game finds another way to go online."""
    connections = [l.split() for l in subprocess.run(['netstat', '-ano'], capture_output=True, text=True, errors='ignore').stdout.splitlines()]
    outside = [c for c in connections if c and c[0] == 'TCP' and int(c[-1]) in pids and not c[2].startswith(THIS_PC)]
    if outside:
        raise SystemExit(f'A server connected to {outside[0][2]}, stopping all of them')


def prepare():
    global DESKTOP_HANDLE, JOB
    check_offline()
    if ' ' in S:
        raise SystemExit(f'The game splits its arguments on spaces, choose a results folder without any: {S}')
    os.makedirs(S, exist_ok=True)
    open(CONFIG, 'w').close()  # The self-test sends its own settings, but the mod needs a config file and its maps.
    with open(CONFIG.replace('.txt', '_maps.txt'), 'w') as f:
        f.write(MAP)
    os.environ.pop('CRPG_API_BASE_URL', None)
    os.environ.pop('CRPG_API_KEY', None)
    k.SetErrorMode(0x3)  # Inherited by the servers: no crash dialogs.
    k.SetThreadExecutionState(0x80000001)  # ES_CONTINUOUS | ES_SYSTEM_REQUIRED: the PC doesn't sleep during the run.
    DESKTOP_HANDLE = check(u.CreateDesktopW(DESKTOP, None, None, 0, 0x10000000, None))
    JOB = check(k.CreateJobObjectW(None, None))
    limits = JobLimits(flags=0x2000 | 0x20, priority=0x4000)  # KILL_ON_JOB_CLOSE, PRIORITY_CLASS below normal
    if D.THREADS:
        limits.flags, limits.affinity = limits.flags | 0x10, D.THREADS
    check(k.SetInformationJobObject(JOB, 9, C.byref(limits), C.sizeof(limits)))


def run(count, next_battle, on_result):
    """next_battle() gives a dict with id, distance, attackers and defenders, None to wait or False when all is done."""
    prepare()
    servers, started, files, checked = [Server(i) for i in range(count)], 0, set(), 0
    try:
        while True:
            if started < count:
                servers[started].start()
                started += 1
            running, finished = servers[:started], False
            if time.time() - checked > 5:
                checked = time.time()
                check_connections({s.pid for s in running})
            for s in running:
                files.add(s.results)
                if problem := s.problem():
                    if 'No flat ground' in problem:  # The search always gives the same result.
                        raise SystemExit(f'server {s.index + 1} {problem}')
                    say(f'server {s.index + 1} {problem}, restarting it')
                    if s.battle:
                        on_result(s.battle, None)
                        s.battle = None
                    s.restart()
                    continue
                try:
                    with open(s.results) as f:
                        lines = f.read().split('\n')[:-1]
                except OSError:
                    continue
                if s.battle:
                    r = next((l.split('|') for l in lines if l.startswith(f'RESULT|{s.battle["id"]}|')), None)
                    if r is None:
                        continue
                    on_result(s.battle, dict(alive=[int(r[2]), int(r[3])], health=[float(r[4]), float(r[5])], seconds=float(r[6]), fps=float(r[7]), held=float(r[8]), missiles=[[float(v) for v in x.split(',')] for x in r[9:11]], troops=[dict(zip(('name', 'count', 'alive', 'damage', 'taken', 'missile', 'melee', 'charge'), [x.split(',')[0]] + [float(v) for v in x.split(',')[1:]])) for x in r[11].split(';')]))
                    s.battle = None
                if time.time() - s.started > LIFETIME:
                    s.restart()
                    continue
                if any(l.startswith('GROUND') for l in lines):
                    b = next_battle()
                    if b is False:
                        finished = True
                    elif b:
                        s.battle = b
                        b['results'] = s.results
                        army = lambda troops: ';'.join(f'{n}:{"+".join(items)}' for n, items in troops)
                        with open(s.results + '.tmp', 'w') as f:
                            f.write(f'{b["id"]}|{b["distance"]}|{army(b["attackers"])}|{army(b["defenders"])}|{b.get("tactic", "hold")}')
                        replace(s.results + '.tmp', s.results + '.order')
            if finished and not any(s.battle for s in running):
                return
            time.sleep(0.5)
    finally:
        k.TerminateJobObject(W.HANDLE(JOB), 0)
        time.sleep(3)
        for path in files:
            for p in (path, path + '.order'):
                if os.path.exists(p):
                    os.remove(p)
