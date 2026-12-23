# Technical and gameplay audit

Findings at commit `04eec99`. KI-n refers to the numbered entries in `KNOWN_ISSUES.md`, which give file locations. Paths are relative to `Assets/_Project/Scripts/`.

## 1. Verdict

The foundation is strong, and better than usual for a project two weeks old. The simulation is deterministic, separated from Unity, fast and tested. Keep that design.

As an arcade football game it is **half skill-based**. Running and passing clearly reward good play. Tackling, blocking and the difficulty setting do not. The largest gains now come from gameplay tuning and from measuring on a real phone, not from rewriting the architecture.

The five findings that matter most:

1. **Difficulty does nothing noticeable** (KI-4).
2. **Tackle timing is close to meaningless.** Mashing equals good timing, and at even ratings never pressing is within a point of a perfect press (KI-5).
3. **Pass defense is too soft.** About 83 to 86% of passes are completed (KI-7).
4. **Performance on an iPhone is unknown** after the recent turf, sideline and physics work (KI-24).
5. **The repository cannot be opened as the same Unity project** by anyone else (KI-1).

## 2. How this was measured

The simulation was compiled at this commit in .NET 8, with no source changes, and played by scripted bots. "Autopilot" means the CPU also moves the human's player. Ranges are 95% confidence intervals across games.

### Difficulty: autopilot human against the CPU, 600 games per level

| Level | Human points | CPU points | Margin |
|---|---:|---:|---:|
| Rookie | 13.1 ± 0.6 | 12.3 ± 0.6 | +0.8 ± 1.0 |
| Pro | 13.5 ± 0.6 | 12.1 ± 0.6 | +1.4 ± 1.0 |
| All-Pro | 13.5 ± 0.6 | 12.1 ± 0.6 | +1.4 ± 0.9 |

There is no measurable difference. In `AttributeConfig.cs` the three levels have identical `Rating` (0) and `React` (1) values. `Noise` differs, but changing it 100-fold altered 0 of 40 games because nothing in the match reads it. `Read` reaches only `ZoneReact`, a shift of a few hundredths of a second. The table itself is connected: large changes to `Rating`, `Read` or `React` altered 40 of 40 games.

### Human defender policies, 150 games each

| Policy | Tackle success | Tackles per play | Yards allowed per play | Points allowed |
|---|---:|---:|---:|---:|
| Runs to the ball, never presses | 84% | 0.19 | 5.4 ± 0.8 | 11.3 ± 1.2 |
| Presses once when close | 87% | 0.22 | 4.9 ± 0.7 | 11.0 ± 1.3 |
| Presses five times a second | 88% | 0.22 | 4.9 ± 0.6 | 11.1 ± 1.3 |
| Hit stick | 75% | 0.19 | 5.4 ± 0.7 | 12.0 ± 1.3 |
| Dive | 81% | 0.20 | 5.5 ± 0.7 | 12.0 ± 1.2 |
| Touches nothing | 87% | 0.15 | 6.2 ± 0.7 | 13.8 ± 1.3 |

Good timing and mashing are the same. Even putting the phone down costs only about 3 points, partly because an untouched defender plays his assignment by himself.

### Human quarterback policies, 150 games each

| Policy | Completion | Yards per attempt | Interceptions | Sacks per game | Points |
|---|---:|---:|---:|---:|---:|
| Autopilot | 85.9% | 12.5 | 1.8% | 2.3 | 14.3 ± 1.3 |
| Random receiver at 1.5 s | 80.0% | 13.1 | 2.5% | 7.0 | 9.6 ± 1.2 |
| Always receiver X at 1.0 s | 77.4% | 10.8 | 3.9% | 0.0 | 14.5 ± 1.3 |
| Waits for the open man | 76.0% | 16.8 | 4.1% | 4.5 | 15.5 ± 1.4 |
| Open man, led away from the defender | 80.8% | 18.9 | 2.6% | 4.1 | **19.4 ± 1.5** |

Reading and placement pay off, which is good. But throwing blindly to the same receiver after one second scores as well as the CPU quarterback and is never sacked. These bots stand still in the pocket, so their sack counts are higher than a person's would be.

### Human ball carriers, 150 games each

Inside zone called every play. Touches include short catches, and yards count from the line of scrimmage.

| Policy | Yards per touch | Tackle tries broken |
|---|---:|---:|
| Holds straight ahead with turbo | 0.3 ± 0.1 | 16% |
| Straight ahead, with moves | 1.6 ± 0.4 | 30% |
| Steers away from the nearest man | 5.0 ± 0.7 | 20% |
| Steers and uses moves | **9.6 ± 0.8** | 30% |
| Autopilot | 7.9 ± 0.6 | 25% |

This is the best skill curve in the game.

### CPU against CPU

- 100 games: all finished, 24.3 ± 2.4 combined points, 9 went to overtime, the longest lasted 4 rounds, none ended by mercy.
- 24 games in `BalanceTests`: 83% completion, 26.5 passes and 4.5 runs per game, runs average 5.9 yd, 9.2% of snaps are sacks, 0.33 interceptions and 0.83 fumbles per game.
- Round robin: win rates from 34% to 73%, correlation with team overall 0.87.

## 3. Gameplay audit

The question asked: does it deliver responsive, skill-based arcade football?

| Area | Responsive? | Skill-based? | Summary |
|---|---|---|---|
| Movement | Yes, by the numbers | Yes | Cuts in about a quarter second, stops in 2 to 3 yd |
| Running | Yes | **Yes** | Steering and moves transform results |
| Passing | Yes, 0.17 s release | Mostly | Reads and leads pay, but defense is soft |
| Tackling | Yes | **No** | Assist and the odds cap remove timing |
| Blocking | Not controllable | **No** | Timers and random wins |
| Pass defense | Yes | Partly | Swat and pick exist, base coverage is weak |
| CPU decisions | n/a | n/a | Sensible, but the same at every difficulty |

**Player movement.** The model is well suited to arcade play: quick cuts with a visible cost and a turbo that must be managed. Two cautions. A slow and a fast player take about the same time to reach their own top speed (1.18 s against 1.10 s to 90%), so ratings show up mostly as speed rather than as a distinct quickness. A full reversal takes 0.8 to 1.1 s, which may feel heavy to someone changing their mind on defense. Input delay on the phone itself has not been measured.

**AI decisions.** Defenders take real pursuit angles, bite on fakes and rotate. The CPU quarterback reads true positions with no error (KI-11), so it can be made harder or easier only through ratings and dice. Because difficulty does nothing, a strong player has nowhere to go.

**Tackling.** Three layers cancel the timing game: a long press window of about 0.7 to 0.8 s, a flat +12 points for humans, and a cap that trims a good press down to about the level of no press. Timing matters only against carriers with much higher Break Tackle. A press far too early is *worse* than none, and the message that would explain it can never appear (KI-14). There is also no cost to pressing again.

**Blocking.** The block length is rolled mostly from ratings at first contact, then a random chance runs each tick. Position, leverage and double teams have little influence, and the human carrier cannot set up a block except by where he runs. It looks right, but outcomes can feel arbitrary (KI-9).

**Passing.** The input design is good: tap, hold, drag to lead, choose a catch mode. The payoff exists. The weakness is on the other side of the ball, below.

**Defensive behavior.** Receivers average 4.6 yd of separation at the throw and 3.4 yd at the catch (measured over 24 CPU games). That is wide open by football standards. It explains the completion rate, the CPU's reluctance to run and the lack of interceptions. Closing this gap is probably the most valuable tuning change, but it must be done with the quarterback's timing in mind, since sacks are already 9% of snaps.

## 4. Technical audit

### Strengths to preserve

- The simulation and presentation split, enforced by `FootballGame.Sim.asmdef`.
- Golden parity tests against the original engine, and regression tests for past bugs.
- One input format for replays, resume and online play.
- Resilient career saving, with a temporary file and backup.
- Simulation speed: 11.5 µs per live tick on a server core, and 0.13 s for a whole game. The simulation is not the performance problem.

### Weak or incomplete systems

Difficulty (KI-4), traits (KI-6), tackling timing (KI-5), blocking (KI-9), online resilience (KI-28 to KI-30) and accounts (KI-32).

### Bugs and potential bugs

Confirmed by reading: overtime logic (KI-16 to KI-18), a career save that can be overwritten (KI-27), and an online packet reader that trusts its input (KI-28). Reported by earlier work: handoff jumps (KI-19) and overlapping bodies (KI-20).

### Duplicate or conflicting logic

- Tackle odds live in two places, `ContactMath.TackleContest` and `Match.AttemptTackle`. Ratings are applied three times: in the contest, in `RatingSwing` and in the ceiling.
- Rookie, Pro and All-Pro name two unrelated settings (KI-15).
- Both `MatchRunner.Awake` and `MatchControls.Awake` set the target frame rate, by different rules (KI-26).
- `TouchControls`, `FieldBuilder` and `PlayerView` are older versions of match classes, kept for the Movement Lab (KI-38).
- Some comments contradict the code (KI-39).

### Architecture and complexity

- `Match` is one class of about 5,000 lines in 13 partial files. Every method can touch every field, so splitting it by file gives no real isolation (KI-36).
- `MatchRunner` is one MonoBehaviour of 2,667 lines that owns setup, input, camera, HUD, menus, settings, career and online (KI-36).
- All screens share one scene and pass state through statics. It works, but hidden state is easy to leave behind (KI-40, KI-42).
- Tuning numbers are spread across `AttributeConfig`, `ArcadeRules`, public fields on `Match` and literals inside methods. There is no single place to balance the game.

None of this is urgent, and a large rewrite would put determinism and the golden tests at risk. Extract pieces only when a feature needs it.

### Performance

- **Unmeasured on device**, and the highest technical risk (KI-24). The likely costs, in order, are 4x MSAA at full scale with 4096 shadows (`Game/RenderQuality.cs`), the turf shader, sideline crowds, and the body solver at 240 Hz during pile-ups.
- Garbage: the simulation allocates about 610 bytes per live tick, or 36 KB a second (KI-22). The HUD builds strings and arrays each frame (KI-23). Small, but steady garbage collection causes hitches.
- Resume and replay run many ticks in one frame (KI-25). A full game is 0.13 s on a server core, and a phone will be slower.
- `Resources` holds 37 MB. Everything in it ships and is indexed at startup.

### Systems that will be hard to extend

| Change | Why it is hard |
|---|---|
| New carrier or defender move | Touches input codec, `HumanButtons`, `AttemptTackle`, contact look, animation, tutorial and online protocol version |
| Penalties | `ArcadeRules.After` has no concept of a play being undone |
| 11-on-11 or other team sizes | Roles, arrays and formations assume 7 |
| More than two human players | Control state is stored per side |
| Editable plays or tuning by a designer | All data is C# code |
| Any simulation change after release | Old and new builds cannot play each other, and unfinished games are dropped |

### Tests

Strong for the simulation: 142 passing here, covering golden parity, rules, career and past bugs. Missing:

1. A test that difficulty levels differ. One would have caught KI-4.
2. A test that skill pays: good timing beats mashing, and good reads beat random ones.
3. Tight balance bands. `BalanceTests` accepts very wide ranges, so 83% completion passes.
4. Hostile or damaged network packets.
5. An allocation test for the "no allocations per tick" rule.
6. Real assertions in the PlayMode tests, most of which only take screenshots (KI-41).
7. Frame time on a phone.
8. Any automation: nothing runs on a push (KI-2).

## 5. Suggested order of work

These are suggestions for the reviewer to challenge. Nothing here has been started.

1. **Make the project reviewable.** Commit `ProjectSettings`, `.meta` files, scenes and `packages-lock.json` from the laptop. Add a CI job for the .NET tests.
2. **Measure on an iPhone** before adding any more visuals.
3. **Fix difficulty.** The table already works, so start with values for `Rating` and `React`, then add read errors for the CPU quarterback. Test with the bot method above.
4. **Make tackle timing count.** Narrow the window, reduce the flat assist at higher assist levels, add a cost for repeat presses, and show feedback for early presses.
5. **Tighten coverage** toward roughly 65 to 70% completion for an average player, then re-check sacks, runs and scoring.
6. **Give blocking some positional logic**, so leverage and angle change how long a block holds.
7. **Test online play on two real phones**, then add reconnect and packet checks.
8. **Clean up** dead code, comments and the README as those files are touched.

## 6. Questions for the reviewing assistant

1. How should tackling reward timing on a touch screen without frustrating casual players?
2. Should difficulty change ratings, reactions, decisions or human assists, and should the two settings be merged?
3. Is a 7-on-7 game with 26 passes and 4 or 5 runs the intended balance?
4. What is the smallest blocking model that reads as physical but stays deterministic?
5. Which parts of `Match` and `MatchRunner` would you extract first, if any?
