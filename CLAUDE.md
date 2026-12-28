# FootballGame: working rules

A 7-on-7 arcade football game for iPhone and iPad. Unity 6000.6.12f1, URP, C#. `README.md` has the layout.
This repository is public. Keep names, emails, keys, account ids and phone ids out of it.

## Ask the owner first

- Merging into `main`. Every merge needs a yes for that merge.
- Buying anything, or starting a paid plan or trial.
- Putting a build on the owner's phone. One build is usually being playtested, and a new install replaces it.
- Deleting anything outside your own branch or your own working copy.

## Never

- Change or delete the original JavaScript game or `Reference/`. It is the reference the golden tests check against.
- Put "Sunday Drive '99" in the game or its branding. "FootballGame" is a working name.
- Attach a self-hosted runner to this repository while it is public.
- Run Unity on rented build servers with the Personal licence. Unity tests run on the owner's Mac.
- Skip, weaken or delete a test to get a pass.

## Code

- Gameplay lives in `Assets/_Project/Scripts/Sim`: plain C#, no `UnityEngine`, fixed 60 Hz. Every random number comes
  from `SimRandom`, because replays, saves and online play rely on the same inputs giving the same match.
- `Game` and `Presentation` draw the match and never change it.
- Raise `Match.RulesVersion` when a change makes the same inputs play out differently. Take a number that no other open
  branch uses.
- Don't allocate each tick in `Sim`.
- Prefer balance changes backed by numbers from many simulated games, before and after.
- Commit the `.meta` file with every new asset or script. Rename and move both together.

## Live Unity control

The project has Unity's Pipeline package. With the project open in the editor, `unity command --project-path .` lists what
the Unity CLI can do: inspect the scene, read the console, recompile, run chosen tests, take screenshots. Always pass the
project path, because other editors may be open. Opening the editor changes `organizationId` in `ProjectSettings.asset`.
Don't commit that, so avoid `git add -A` afterwards.

## Models

Clean and check every Meshy model with `Tools/models` before it goes in. Never ship Meshy's own uniform colours.

## Tests

| What | Command | Where |
| --- | --- | --- |
| Football engine | `Tools/sim_tests/run.sh` | anywhere with .NET 8 |
| Project files complete | `python3 Tools/project_check/check.py` | anywhere |
| Models game-ready | `python3 Tools/models/check.py` | anywhere with numpy and Pillow |
| EditMode and PlayMode | see `README.md` | a Mac with Unity |

- GitHub runs the first three on every push. They don't compile the `Game`, `Presentation` or `Editor` code, so a change
  there still needs Unity.
- While fixing, rerun only what failed. Run everything once at the end.
- Automated runs are silent: no game audio on the Mac or the phone.
- Several people and sessions share the Mac. Use your own copy of the project, and leave other copies and running
  editors alone.
- Look at gameplay and animation changes on film, not only at numbers.

## Phone speed test

Unity menu `FootballGame > Build iOS speed test`. It exports a separate app, `Builds/iOSPerf`, that plays the same silent
CPU game each time and leaves `perf/perf_report.json` in its Documents folder. Compare reports from the same phone,
starting cool, and not charging.
