"""selftest.py <section> [section ...]: checks captain mode with fake players, see CaptainSelfTest.cs. One server per section.

CRPG_TEST_SCENE changes the map. Exits with 1 if a check fails.
"""
import os, sys, time
import fleet

TIMEOUT = 900


def main(sections):
    fleet.prepare()
    tests = []
    for i, section in enumerate(sections):
        results = os.path.join(fleet.S, f'selftest_{section}.txt')
        if os.path.exists(results):
            os.remove(results)
        tests.append((section, results, *fleet.launch_test(section, 7281 + i, results)))
    failed, start = False, time.time()
    try:
        while tests:
            fleet.check_connections({pid for *_, pid in tests})
            for test in tests[:]:
                section, results, handle, _ = test
                exited = fleet.k.WaitForSingleObject(handle, 0) == 0
                lines = open(results).read().splitlines() if os.path.exists(results) else []
                if 'DONE' not in lines and not exited and time.time() - start < TIMEOUT:
                    continue
                tests.remove(test)
                failures = [l for l in lines if l.startswith('FAIL')] + ([] if 'DONE' in lines else ['FAIL it did not finish'])
                failed |= bool(failures)
                fleet.say(f'{section}: {sum(l.startswith("PASS") for l in lines)} passed, {len(failures)} failed')
                print(*failures, sep='\n', end='\n' if failures else '')
            time.sleep(1)
    finally:
        fleet.k.TerminateJobObject(fleet.W.HANDLE(fleet.JOB), 0)
    return failed


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
