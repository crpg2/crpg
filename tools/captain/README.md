# Strength of captain bots

These scripts measure how strong bots are with their equipment, by making armies of bots fight on dedicated servers. They
write `captainBotStrengthPerArmor` and `captainBotStrengthByFightingStyle` in `data/constants.json`. The other `captain...`
constants don't come from here.

## What they need

- Windows, and Python 3.12 with `numpy` and `scipy`. Only the scripts that start servers need Windows.
- A Bannerlord dedicated server, with `MB_SERVER_PATH` set to its folder.
- A Debug build of the mod in it (`dotnet build src/Module.Server -c Debug`), with the scenes and assets of cRPG. The
  battles are fought on `crpg_battle_ruinedbattlement`.
- `CRPG_CAPTAIN_RESULTS`: the folder of the results, without any space in its path. By default, `crpg-captain-results`
  next to the repository.

Neither a server token nor the cRPG API is needed.

## Redo the numbers

Run these from this folder, in this order. `<servers>` is how many servers fight at the same time, on ports 7231 and up.
Survey and team fights under 18 ticks per second are left out of the fits, so use fewer servers if the PC can't keep up.

| Command | What it does | Result |
|---|---|---|
| `python survey.py <servers> 1472` | One random troop against another | `survey.jsonl` |
| `python teams.py <servers> 350` | Random teams of four captains | `teams.jsonl` |
| `python exam3.py <servers> 36` | Teams shared by the strengths of the first two steps, or by price | `exam3.jsonl` |
| `python exam4.py <servers> 40` | Teams shared by a formula with one straight line per tier, or by price | `exam4.jsonl` |
| `python export_formula.py` | Fits the formula on all these fights | `data/constants.json` |

Those are the numbers of battles and matchups behind the current constants. In `survey.jsonl`, 79 of the 1472 battles had
lancers, while `survey.py` draws them in about one battle out of six. Troops are random and so are fights: new battles
give close numbers, not the same ones.

`survey.py` and `teams.py` add battles when they are launched again. Delete `exam3.jsonl` or `exam4.jsonl` before launching
its script again.

`python exam3.py report` and `python exam4.py report` tell how fair the fights were. `python launch_fit.py` and
`python launch_fit3.py` tell how well the formulas predict fights they haven't seen.

## The other files

- `fleet.py`: starts the servers, gives them their battles, reads the results and restarts the servers that freeze.
- `settings.py`: folders and settings of the battles.
- `survey_report.py`, `items_model.py`, `exam2.py`, `team_fit.py`: parts of the fits.
