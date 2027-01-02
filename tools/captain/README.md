# Captain battles on test servers

These scripts start dedicated servers on which armies of bots fight, without any player, and read the results. They
tell:

- how often the AI of a team without captain wins (`plans.py`),
- whether captain mode still works (`selftest.py`),
- how many players and bots the server can send to everyone (`network.py`),
- how strong bots are with their equipment, see [Strength of captain bots](#strength-of-captain-bots).

## Set up

It needs Windows, and Python 3.12 with `numpy` and `scipy`.

1. Copy the folder of your Bannerlord dedicated server, with the scenes and assets of cRPG in it, and only use the copy
   for this.
2. In `bin/Win64_Shipping_Server` of the copy, rename the `Watchdog` folder and `symsrv.dll`, for example to
   `Watchdog.disabled` and `symsrv.dll.disabled`. They can go online when a server crashes.
3. Set `MB_SERVER_PATH` to the copy, then build the mod into it: `dotnet build src/Module.Server -c Debug`. Build again
   after each change of the code, once all the servers have stopped: they lock the DLL.

Two more variables can be set:

- `CRPG_CAPTAIN_RESULTS`: the folder of the results, without any space in its path. By default, `crpg-captain-results`
  next to the repository.
- `CRPG_CAPTAIN_THREADS`: the processor threads that the servers may use, as a hexadecimal mask. With `FFFF0000`, they
  stay on threads 16 to 31 and leave the others to a game running on the same PC.

The servers stay offline: they need neither a token nor the cRPG API, they are not in the server list, and
`SelfTest/OfflineServer.cs` makes every call to the TaleWorlds services fail before it leaves the PC. Release builds
don't have it, and a server launched without `/crpg_captain_test` logs in as usual. The scripts refuse to start servers without
it, and stop all of them if one connects to another machine.

## Fight against the AI

Run the scripts from this folder. `<servers>` is how many servers fight at the same time, on ports 7231 and up.

```
python plans.py 20 before 3
python plans.py report before
```

A draw is 11 captains with random equipment, one per class, each of them against the 5 battle plans: the 3 draws above
make 165 battles, on `crpg_captain_howlingmeadow`. The men are shared like in captain mode. `report` gives the battles
won by the AI and its margin: its share of health left minus the one of the captain.

- To compare two versions of the AI, build the other one and use another name, like `after`: the captains are the same.
  Add a seed at the end to get others: `python plans.py 20 other 3 charge 2`.
- The captain charges. With `stand` instead of `charge`, their army waits. With `noplan`, the troops of the AI charge as
  well: the difference with `charge` is what its tactics are worth. `report` prints one table for each of them.
- A battle can go either way: the same 55 battles, fought twice with the same AI, gave 42 and 48 wins. Compare versions
  on several draws.
- No flag shows up, since the battles are fought during the warmup. `selftest.py solo` checks that part.
- A server needs about 1 GB of memory and half a processor thread. Below 18 ticks per second the results can't be
  trusted: use fewer servers.

## Check captain mode

```
python selftest.py orders deployment formations topdown solo unarmed weapons
```

Each section has its own server with fake players, on ports 7281 and up. `load` and `cavalry` measure the speed of the
server with 800 bots: run them alone. `swimming1` to `swimming12` make armies cross deep water, see
`SelfTest/CaptainSwimmingTest.cs`. `CRPG_TEST_SCENE` changes the map. When a section has no check that passed, its server
didn't manage to start: launch it again.

## Measure the network

```
python network.py 100:0 100:1,2,3
```

Starts one server per argument with 800 bots that fight without dying, and connects real UDP clients to it
(`FakeClients.cs`, which needs the .NET 10 SDK). `100:1,2,3` has 100 captains and tries 1, 2 then 3 packets per frame, see
`crpg_captain_max_packets_per_frame`. `100:0` leaves the network code of the game as it is. Half of the captains are
eliminated halfway. It prints the speed of the server and what each player receives, with and without a living soldier.

Each server gets 3 cores of the second half of the processor, or `CRPG_NETWORK_CORES`. With 1, a recent processor is about
as slow as a busy server.

## How it works

A server launched with `/crpg_captain_test simulation1 <port> <results file>` finds flat ground, then fights the battle
written in `<results file>.order`: `id|distance|attackers|defenders|tactic`. It adds a `RESULT` line to the results file
and waits for the next order. The format is in `SelfTest/CaptainSimulation.cs`. `fleet.py` does this for all the
servers: to fight other battles, call `fleet.run` like `plans.py` does. It also replaces the servers that crash, freeze
or are about to reach the end of their one hour warmup. A server that doesn't manage to start is normal from time to
time.

The field is 300 x 120 m, or 120 x 60 m on maps without room for it. A run stops with `No flat ground` when the map has
neither, or when the armies of a battle start further apart than the field is long.

The log of a server is `rgl_log_<process id>.txt`, in `C:\ProgramData\Mount and Blade II Bannerlord\logs`.

## Strength of captain bots

These battles measure how strong bots are with their equipment. They write `captainBotStrengthPerArmor` and
`captainBotStrengthByFightingStyle` in `data/constants.json`. The other `captain...` constants don't come from here.
They are fought on `crpg_battle_ruinedbattlement`.

### Redo the numbers

Run these in this order. Survey and team fights under 18 ticks per second are left out of the fits.

| Command | What it does | Result |
|---|---|---|
| `python survey.py <servers> 1472` | One random troop against another | `survey.jsonl` |
| `python teams.py <servers> 350` | Random teams of four captains | `teams.jsonl` |
| `python exam3.py <servers> 36` | Teams shared by the strengths of the first two steps, or by price | `exam3.jsonl` |
| `python exam4.py <servers> 40` | Teams shared by a formula with one straight line per tier, or by price | `exam4.jsonl` |
| `python export_formula.py` | Fits the formula on all these fights | `data/constants.json` |

Those are the numbers of battles and matchups behind the current constants. In `survey.jsonl`, 79 of the 1472 battles
had lancers, while `survey.py` draws them in about one battle out of six. Troops are random and so are fights: new
battles give close numbers, not the same ones.

`survey.py` and `teams.py` add battles when they are launched again. Delete `exam3.jsonl` or `exam4.jsonl` before
launching its script again.

`python exam3.py report` and `python exam4.py report` tell how fair the fights were. `python launch_fit.py` and
`python launch_fit3.py` tell how well the formulas predict fights they haven't seen.

### The other files

- `settings.py`: folders and settings of the battles.
- `survey_report.py`, `items_model.py`, `exam2.py`, `team_fit.py`: parts of the fits.
