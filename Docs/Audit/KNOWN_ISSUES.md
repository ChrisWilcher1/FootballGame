# Known issues

At commit `04eec99`. Paths are relative to `Assets/_Project/Scripts/` unless they start with another top folder. Line numbers are for that commit.

**Evidence:** *Measured* by running the simulation, *Read* in the source, *Reported* by earlier work on the project and not reproduced here.
**Severity:** High blocks the goal or a release. Medium is noticeable. Low is cleanup or rare.

## Summary of high-severity issues

| ID | Issue |
|---|---|
| KI-1 | Repository is missing Unity settings, scenes and `.meta` files |
| KI-4 | CPU difficulty has no measurable effect |
| KI-5 | Tackle timing barely matters |
| KI-7 | Pass defense is too soft |
| KI-24 | iPhone performance unmeasured |
| KI-28 | Online packets are trusted |
| KI-29 | No reconnect in online games |
| KI-30 | Online never tried on two real phones |

## Project and repository

**KI-1. The repository is not a complete Unity project.** High. Read.
`ProjectSettings/`, all `.meta` files, both scenes and `Packages/packages-lock.json` are only on the owner's laptop. A fresh clone generates new asset GUIDs and default settings. `Editor/ProjectBootstrap.cs` can rebuild scenes and materials, but not the exact project.

**KI-2. No continuous integration.** Medium. Read.
There is no `.github` folder or other pipeline. Tests run only when someone runs them.

**KI-3. Several versions of the project exist.** Medium. Read.
`origin/main` is only a scaffold. The current code is on `claude/project-thread-mchdsj`. The laptop is on `22fb828`, which is older.

## Gameplay

**KI-4. CPU difficulty has no measurable effect.** High. Measured.
600 games per level gave the same scores. `Sim/Players/AttributeConfig.cs:25-27` uses the same `Rating` and `React` for all levels. `Noise` is never read by the match. `Read` affects only `ZoneReact` (`Match.Defense.cs:401`). The levels are still offered in `Game/FrontEnd.cs:67` and in career mode.

**KI-5. Tackle timing barely matters.** High. Measured.
`Match.Tackle.cs:93-160`. Mashing gives 88% success against 87% for a well-timed press and 84% for never pressing. At even 80 ratings, a perfect press gives 87% and no press 86%. A press more than about 0.8 s and less than 1.4 s early is worse than none. The causes are the long window, the +0.12 human bonus, the ceiling and `_pressT` resetting on each press.

**KI-6. Player traits are never assigned.** Medium. Read.
`Traits` (`Sim/Players/Rating.cs`) such as QuickRelease, StrongHands and FumbleProne are checked in `Match.Offense.cs:324` and `AttributeModel.cs:199, 257`. No roster, league or career code ever sets them. Only test data does.

**KI-7. Pass defense is too soft.** High. Measured.
83% completion in CPU games and 86% on autopilot, with 4.6 yd of separation at the throw. Main code: `CoverMan` and `CoverZone` in `Match.Defense.cs`, and `ResolveFlight` in `Match.Ball.cs`.

**KI-8. The CPU rarely runs.** Medium. Measured.
About 4.5 runs against 26.5 passes per game for both teams together. `Sim/Teams/PlayCaller.cs`.

**KI-9. Blocking is timers and dice.** Medium. Read.
`Engage` and `Engagements` in `Match.Offense.cs:587-608`. Duration comes from ratings at contact, plus a random win chance per tick. Leverage and position have little effect.

**KI-10. Catches are decided by dice at arrival.** Medium. Read.
`Match.Ball.cs:161-256`. Contested balls run separate interception, break-up and catch rolls. The human influences the odds through catch mode, swat and pick, but often cannot see why a ball was dropped.

**KI-11. The CPU quarterback has perfect knowledge.** Medium. Read.
`QbAI` and `Window` in `Match.Offense.cs` use true positions. The `Misread`, `ReadTime` and `Recognize` curves meant to limit this have no callers.

**KI-12. Kicker ratings are ignored.** Low. Read.
Kick Power and Kick Accuracy always return 60 when not set (`AttributeModel.cs:68-69`), and nothing uses them. CPU field goals depend only on distance (`ArcadeRules.cs:57`).

**KI-13. No gamepad support.** Low. Read.
`Game/MatchControls.cs` handles touch, plus keyboard in the editor.

**KI-14. Unreachable tackle features.** Low. Read.
`CarrierMove.Truck` has odds and text but nothing produces it. In `Match.Tackle.cs:204`, "TOO EARLY" and "PRESS TACKLE!" cannot appear, because timing quality never drops below 0.7 and `passive` is always false.

**KI-15. Two settings share the names Rookie, Pro and All-Pro.** Medium. Read.
CPU difficulty (`AttributeConfig.cs`) and human assist (`Game/Controls/ControlSettings.cs`). Players are likely to think they are one setting.

## Rules and match flow

**KI-16. Offline overtime has no round limit.** Low. Read.
`ArcadeRules.After`. In 100 CPU games the longest was 4 rounds, so this is rare.

**KI-17. A defensive score on the first overtime possession does not end the game.** Medium. Read.
`ArcadeRules.cs:132-138` only counts possessions. After a safety or return touchdown, a second possession is still played.

**KI-18. A try is played after a touchdown that already won overtime.** Low. Read.
The touchdown case always sets `NextKind.Conv`, before the overtime check.

**KI-19. A handoff can jump 3 to 4 yards when the back is blocked.** Medium. Reported.
`MeshStep` and `Handoff` in `Match.Offense.cs`, timing in `Match.Live.cs`.

**KI-20. Players overlap briefly while getting up.** Low. Reported.
About 6 cases in 12 games, roughly 0.1 s each. `Game/ContactDirector.Bodies.cs`.

**KI-21. Tackles are checked in roster-slot order.** Low. Read.
`Match.Tackle.cs:56`. When two defenders arrive in the same tick, the lower slot goes first, not the nearer man.

## Performance

**KI-22. The simulation allocates every live tick.** Medium. Measured.
About 610 bytes per live tick and 352 during kicks, against the README's rule of none. Sources include the lambdas created for `HumanMove` every tick (`Match.Live.cs:127-128`) and `new[]` in `Match.Kick.cs` (561, 563, 647).

**KI-23. The HUD allocates every frame.** Medium. Read.
Strings and arrays in `MatchRunner.UpdateHud` (`Game/MatchRunner.cs:886`), with repeated `_m.All.IndexOf` lookups.

**KI-24. iPhone performance is unmeasured.** High. Reported, and consistent with the code.
No figures exist for the current turf, sideline and physics tackles. `Game/RenderQuality.cs` lowers quality when frames drop but never raises it again.

**KI-25. Resume replays the whole game in one frame.** Medium. Read.
`Game/MatchRunner.Resume.cs`. Replays run up to 5,000 ticks a frame (`MatchRunner.Broadcast.cs`). A full game takes 0.13 s on a server core; phone time is unknown.

**KI-26. Two scripts set the target frame rate.** Low. Read.
`Game/MatchRunner.cs:94` clamps to 60-120, `Game/MatchControls.cs:154` picks 60 or 120. The last to run wins.

## Saves, online and accounts

**KI-27. A career from a newer version can be overwritten.** Medium. Read.
`CareerSession.Load` returns null for a newer save. Starting a new career moves that file to `.bak`, and the second save deletes it. It needs an app downgrade to happen.

**KI-28. Online packets are trusted.** High for public release. Read.
`Sim/Net/Lockstep.cs:242-256`. The reader accepts the side number inside the packet, so a modified client can send inputs for the opponent. Tick numbers have no upper limit, and an unknown packet type throws with no handler in that file. There is no other cheat protection.

**KI-29. No reconnect.** High for public release. Reported.
A dropped connection ends the game. A player who closes the app while losing records no result.

**KI-30. Online play has never been tried on two real phones.** High. Reported.
The share sheet, backgrounding, expired codes and cross-device determinism are untested. Determinism depends on `Math` functions agreeing across devices.

**KI-31. The README is out of date.** Low. Read.
It describes only the early phases, and lists folders that are now empty.

**KI-32. All named sign-in providers are off.** Medium. Read.
`Assets/_Project/Resources/accounts.json` has no keys. If Facebook is enabled, `Online/AccountService.cs:356` uses the implicit token flow with no `state` check and should be hardened first.

**KI-33. Records exist only on the device.** Low. Read.
Rivals, practice bests and tutorial progress are in `PlayerPrefs`. Deleting the app erases them.

**KI-34. The report-reading script is missing.** Low. Read.
`Online/ReportUploader.cs:16` points to `Tools/fetch_reports.sh`, which is not in the repository.

**KI-35. The desync hash does not cover all state.** Low. Read.
`StateHash` in `Match.Net.cs`. A mismatch in uncovered fields is found only once it affects something covered.

## Code health

**KI-36. Two very large classes.** Medium. Read.
`Match`: about 5,000 lines in 13 files. `MatchRunner`: 2,667 lines in 4 files.

**KI-37. Unused code.** Low. Read.
- `AttributeModel`: `AccelMult`, `BiteTime`, `CutbackSee`, `MaxThrowDistance`, `Misread`, `Noise`, `ReadTime`, `Recognize`, `Separation` and `ShedRate` are called only by tests.
- `DefenseCalls.Pick` has no callers.
- `_intMult` (`Match.Ball.cs:31`) is always 1. `MoveTired` is always false.
- `Player.FlightId`, `Player.SpeedMul`, `Athlete.Fatigue` and `Athlete.Injured` do nothing in a match.

**KI-38. Older duplicates kept for the Movement Lab.** Low. Read.
`Game/TouchControls.cs`, `Game/FieldBuilder.cs`, `Presentation/Players/PlayerView.cs`.

**KI-39. Comments that no longer match.** Low. Read.
`ContactMath.cs:56` says tackles are about 70% timing and angle, before later layers remove most of that. Several methods carry two stacked summaries, and many comments are dated change notes.

**KI-40. Changeable global state.** Medium. Read.
Tuning values such as `ContactMath.CeilingSlope` and `ArcadeRules.Kicking` are public static variables. A change in one game or test carries into the next.

**KI-41. PlayMode tests check little.** Medium. Read.
Most of the 25 files play a scene and save screenshots with few or no assertions.

**KI-42. Test hooks in shipping code.** Low. Read.
`Autoplay`, `OnlineAutopilot`, `SeedOverride`, `WeatherOverride` and others are public static fields on game classes.

**KI-43. Leftovers.** Low. Read.
Cinemachine is installed but unused. `Tools/player_detail/__pycache__` is committed. Audio generation scripts sit unmerged on `claude/project-thread-7o0qky` (`e799a2b`).

**KI-44. No account deletion.** Medium. Read.
No code deletes a Unity account. Check Apple's current rules on in-app account deletion before submitting.

## Visual issues

Reported by the session that ran the Unity tests at this commit, from the test pictures. This audit has not seen the pictures. None are fixed. Picture names are in brackets; the pictures are on the owner's laptop, not in the repository.

**KI-45. Screens with overlapping or cut-off elements.** Medium. Reported.
- Online: leave-game buttons cover the matchup card (`5_leave_confirm`); end-zone lettering shows through titles (`ipad_2b_rivals`, `iphone_4b_versus`); the stats line is wider than its background (`6_opponent_left`); the paste message is jammed against cards (`iphone_2_nothing_to_paste`); the 1ST DOWN badge runs into pause (`5_live`); the goalpost shows through the play menu (`4_play_call`).
- Coach cam: job labels overlap and are cut off (`c1_zone_b_coach_cam`).
- Tutorial play menu: matchup card and caption show through the header (`1_passing_a_playbook`).
- Opening card: the LIVE FROM line is unreadable, and HAMMERHEADS runs into its logo (`a_goal_line_both_ends_0`).
- iPad: large buttons cover players near the middle (`ipad_o2_3and6_at44_run_c_live_1.8s`).
- The goalpost blocks the field or a menu (`8_rain_game3`, `d8_swing_1_start`, `ipad_09_hub_1` to `5`).
- Small: NEXT overlaps the player card (`iphone_07_career_create`), REPORT A PROBLEM sits over name tags (`a9_pause_menu`), "+1" wraps (`4_final`).

**KI-46. On-field markers draw wrongly.** Low. Reported.
The tackle marker is a solid disc where the code asks for a see-through ring (`3_defense_step4_make_the_tackle`), and older pictures show it too. The yellow player marker stays behind during a dive (`carrier1_3_0.80s_side`).

**KI-47. A player may stand over a downed man.** Low. Reported, unconfirmed.
Seen in one still (`tackle_broken_1_side`). It needs checking in motion.

**KI-48. Online waiting has not been measured in real time.** Medium. Read, with reported figures.
The internet play test passed with 73 of 73 state checks matching, but logged "stalls 64574/64576" in 20 s. That figure does not measure lag. `LockstepPeer.Pump` (`Sim/Net/Lockstep.cs`) adds one to `Stalls` each time it is called with no input ready, and the test calls it every frame with no frame limit, about 3,200 times a second. What is missing is an internet run at 60 frames a second that reports how long each wait lasts.
