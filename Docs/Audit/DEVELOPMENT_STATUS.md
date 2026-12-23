# Development status

State at commit `04eec99`. KI-n refers to `KNOWN_ISSUES.md`.

**Status words.** *Complete* means the code is present, connected end to end and has no known blocking fault. It does not mean verified on a phone, because this commit has not been run on one. *Partial* means usable with gaps. *Broken* means it exists but does not do what it claims.

## Test status

| Check | Result | Source |
|---|---|---|
| Simulation tests in .NET 8 | **142 passed, 0 failed** | Measured in this audit |
| `CareerSaveTests`, `LeagueTests`, `LockstepTests`, `ControlsTests`, `BodyPhysicsTests`, `RivalsTests` | Not run in this audit (need Unity); included in the EditMode run below | |
| Unity compile at this commit | Clean | Reported |
| Unity EditMode tests | 171 of 171 passed | Reported |
| Unity PlayMode tests | 25 of 25 passed, across 22 classes, no exceptions in the logs. Includes the online tests, with both players automated on one Mac | Reported |
| iPhone or iPad run at this commit, and online play on two real phones | Not done | |

*Reported* results come from another work session on this project, which ran them in a copy on the owner's laptop. Most PlayMode tests save pictures and check little (KI-41), so a pass does not mean the screen looks right. Problems seen in those pictures are in KI-45 to KI-47.

The laptop copy of the project was, when last checked, on an older commit, `22fb828` (Dec 21).

## Complete

| System | Main files | Notes |
|---|---|---|
| Deterministic match core | `Sim/Matches/*`, `Sim/Core/*` | 100 of 100 CPU games finished (measured) |
| Movement and turbo | `Sim/Movement/*` | Matches the reference engine in golden tests |
| Rules and possession flow | `Sim/Rules/ArcadeRules.cs` | Regulation is sound; overtime has edge cases (KI-16 to KI-18) |
| Playbook, defensive calls, audibles | `Sim/Teams/Playbook.cs`, `DefenseCalls.cs` | 26 plays, 13 calls |
| Kicking game with returns, blocks, fakes | `Match.Kick.cs` | Kicker ratings ignored (KI-12) |
| Player switching | `Match.Live.cs` | |
| Touch controls | `Game/MatchControls.cs` | |
| Camera and coach cam | `BroadcastCamera.cs`, `CoverageView.cs` | |
| Ten teams, ten venues, rosters | `Sim/Teams/*` | Team win rates 34% to 73%, tracking overall rating (measured) |
| Stats, instant replay, resume | `Match.Stats.cs`, `MatchRunner.Broadcast.cs`, `ResumeStore.cs` | Resume works only within the same build, by design |
| Practice and tutorial | `PracticeScreen.cs`, `Tutorial.cs` | |
| Stadium, field, weather, sideline visuals | `Game/Stadium*.cs`, `WeatherFx.cs`, `SidelineLife.cs` | Phone frame cost unmeasured (KI-24) |
| Commentary, crowd and effects audio | `Game/Audio/*` | |

## Partially complete

| System | What works | What is missing |
|---|---|---|
| Tackling | Wraps, dives, hit stick, strips, broken tackles | Timing barely matters and mashing is as good (KI-5) |
| Blocking | Pickups, engagements, sheds | Timer and dice rather than position or leverage (KI-9) |
| Defense against the pass | Man, zone, press, blitz | Gives up about 83 to 86% completions (KI-7) |
| CPU play calling | Situation and scheme weights | Runs only about 4.5 times a game (KI-8) |
| Career mode | Full loop from creation to pro tier | One save slot; a save from a newer version can be lost (KI-27) |
| Online head-to-head | Wi-Fi and internet code paths, desync detection, rematch, records | Never tried on two real phones, no reconnect, no cheat protection (KI-28 to KI-30) |
| Accounts | Guest sign-in | All five named providers are switched off (KI-32) |
| Problem reports | Upload to Unity Cloud Save | The script to read them is missing (KI-34) |
| Physics-based hits | Falling bodies and pile-ups | Brief overlaps while rising (KI-20); phone cost unknown |
| Automated tests | Good simulation coverage | No CI, few presentation checks (KI-2, KI-41) |

## Broken or not doing what it says

| Item | Detail |
|---|---|
| CPU difficulty | Rookie, Pro and All-Pro produce the same results (KI-4) |
| Player traits | Defined and coded, never given to any player (KI-6) |
| Truck move, "TOO EARLY" and "PRESS TACKLE!" messages | Unreachable code (KI-14) |
| Overtime after a defensive score | The game continues when it should probably end (KI-17) |
| Opening the repository as a Unity project | Settings, scenes and `.meta` files are missing (KI-1) |

## Not implemented

- Penalties of any kind
- Stamina or fatigue across a game, and injuries outside career mode
- Gamepad input
- Automatic difficulty adjustment
- Reconnecting to an online game, skill-based matchmaking, push invitations, server-side results or leaderboards
- Account deletion in the app (KI-44)
- Cloud backup of careers or online records
- Playbook, roster or team editing, and tuning data as assets (`Data/` is empty)
- Continuous integration
- TestFlight and App Store release, which need a paid Apple Developer account
- Permanent name and branding: "FootballGame" and "7 ON 7 ARCADE FOOTBALL" are placeholders
