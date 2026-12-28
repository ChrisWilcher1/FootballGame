# FootballGame (internal working name)

Unity 6.6 (6000.6.12f1) · URP 17.6 · C# · iPhone and iPad.

A 7-on-7 arcade American football game, rebuilt from the original JavaScript game. The JavaScript game is the
reference: its formulas are ported here and checked against it with golden tests. It is never modified.

## Layout

| Path | What |
| --- | --- |
| `Assets/_Project/Scripts/Sim` | The match simulation. Pure C#, **no UnityEngine** (`noEngineReferences`). Fixed 60 Hz, seeded random, double precision. |
| `Assets/_Project/Scripts/Game` | Unity glue: runs the simulation, turns touches into commands, labs. |
| `Assets/_Project/Scripts/Presentation` | Draws simulation state: player views, cameras. Never changes the simulation. |
| `Assets/_Project/Scripts/Editor` | `FootballGame > Setup Project`: render pipeline, iOS settings, lab scene. |
| `Assets/_Project/Tests/EditMode` | NUnit tests: golden parity with the JavaScript engine, determinism, behaviour. |
| `Reference/js-engine` | Read-only copies of the reference engine files used to make golden data. |
| `Reference/golden/make_golden.js` | Regenerates `Tests/EditMode/Golden/GoldenData.cs` (`node Reference/golden/make_golden.js`). |

## Run the tests

Without Unity (.NET 8): `Tools/sim_tests/run.sh` runs the football engine tests, and `python3 Tools/project_check/check.py`
checks that no project file is missing. GitHub runs both on every push.

In Unity: Window > General > Test Runner > EditMode > Run All.

Command line (macOS):

```
/Applications/Unity/Hub/Editor/6000.6.12f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . \
  -runTests -testPlatform EditMode -testResults Logs/editmode-results.xml -logFile Logs/tests.log
```

`-testPlatform PlayMode` runs the PlayMode tests.

## Movement Lab

`Assets/_Project/Scenes/Labs/MovementLab.unity`. Left thumb: floating stick. Right thumb: hold for turbo.
Editor: WASD or arrows, Shift for turbo. Three CPU defenders take pursuit angles; the readout shows fps, worst frame,
speed and turbo.

## Rules for this repo

`CLAUDE.md` has the full working rules.

- Gameplay decisions live in `Sim` only, and every random number comes from `SimRandom`.
- No allocations per tick in `Sim` hot paths.
- Commit before major changes. Large binaries go through Git LFS (see `.gitattributes`).
