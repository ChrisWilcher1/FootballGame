# Gameplay systems

How each system works at commit `04eec99`. Paths are relative to `Assets/_Project/Scripts/`. Units are yards and seconds. Findings and opinions are in `TECHNICAL_AUDIT.md`; KI-n refers to `KNOWN_ISSUES.md`.

**Conventions.** The offense always attacks toward +z, from 0 to 100, with x = 0 at midfield width. `Los` is the line of scrimmage. Each side has 7 players: offense is C, LG, RG, QB, RB, X, Z (`Sim/Teams/Roles.cs`). Ratings run 0 to 99 (`Sim/Players/Rating.cs`), and `Sim/Players/AttributeModel.cs` turns them into gameplay numbers using curves in `AttributeConfig.cs`.

## 1. The match loop

Files: `Sim/Matches/Match.cs`, `Match.Live.cs`, `Match.End.cs`

Phases are PlayCall, PreSnap, Live, Dead, Halftime and Final. `Match.Tick` runs one 1/60 s step. During a live play, `TickLive` (`Match.Live.cs:67`) runs in this order:

1. Timers and a 25 s safety valve, then kick scripts
2. Human buttons (`HumanButtons`)
3. Pending throw release, handoff or pitch, scramble flag
4. Movement for every player: `HumanMove` for controlled players, `OffenseAI` or `DefenseAI` for the rest
5. Block engagements, QB slide, dives, wrap-and-drive
6. Turbo, body separation, integration, ball flight
7. Down check, `TackleChecks`, `BoundaryChecks`

Order matters: every tackle in a tick is decided after all movement.

## 2. Player movement and physics

Files: `Sim/Movement/MovementSystem.cs`, `Steering.cs`, `Body.cs`

This is a custom kinematic model. No Unity physics is involved. AI and stick input both ask for a velocity, and `MovementSystem.Drive` moves the body toward it within limits set by ratings.

### Acceleration, momentum and turning

- `Steering.Steer` limits how fast the heading can turn. The limit is set by Agility and drops by up to 55% at full sprint (`TurnTopLoss`).
- A direction change of more than about 0.6 rad is a cut: the player brakes and keeps a share of speed set by Agility (`CutKeep`).
- Below 0.9 yd/s a player can go in any direction at once.
- Acceleration tapers as the player nears top speed. Braking is stronger than acceleration.

Measured with every rating set to the same value, on a match's own movement system:

| Rating | Top speed | 0 to 90% | Stop from full speed | 90-degree cut | Lowest speed in cut | Full reversal to 80% | Turbo top speed |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 60 | 7.06 yd/s | 1.18 s | 2.1 yd, 0.58 s | 0.28 s | 67% | 1.13 s | 7.82 yd/s |
| 75 | 8.03 | 1.15 s | 2.3 yd, 0.57 s | 0.25 s | 69% | 1.00 s | 9.00 |
| 90 | 9.01 | 1.12 s | 2.5 yd, 0.57 s | 0.23 s | 71% | 0.90 s | 10.20 |
| 99 | 9.60 | 1.10 s | 2.6 yd, 0.55 s | 0.22 s | 73% | 0.83 s | 10.90 |

### Collision

`MovementSystem.Separate` treats players as circles 0.75 yd apart. It pushes overlapping bodies at most 0.035 yd per tick and exchanges momentum by weight. Teammates exchange only 15%.

### Coverage footwork

A coverage defender facing the quarterback backpedals or shuffles at a reduced speed until he opens his hips (`HipTime`, 0.34 to 0.12 s by Agility), then runs normally.

### Human steering

`HumanMove` (`Match.Live.cs:228`) maps the stick to a velocity. With the stick at rest the player is not idle: the quarterback drops back, a carrier runs upfield, a receiver runs the route or goes to the ball, and a defender plays his assignment. On defense, pursuit assist bends the stick toward the intercept point within 6 yd.

## 3. Sprint, turbo and stamina

Files: `MovementSystem.UpdateTurbo`, `TurboTuning`, the `Match` constructor

- A full bar lasts 3.0 s and carries a player 23 to 33 yd (measured). Refill takes 5 s and is slower while still sprinting.
- Turbo adds about 11 to 14% top speed depending on Speed (measured), and about 20% acceleration.
- An empty bar locks turbo out (GASSED) until it refills to 0.3. Every play starts with a full bar.
- Carrier fatigue: after 25 yd with the ball, top speed eases down by up to 9%, less with high Stamina.
- A carrier in the open field with everyone behind him gets a breakaway acceleration boost.
- There is **no stamina across a drive or a game**. `Athlete.Fatigue` exists and is supported by the rating model, but nothing writes to it.
- Two input styles: Arcade sprints when the stick is pushed to the edge, Classic uses a held TURBO button.

## 4. Tackling and collision

Files: `Sim/Matches/Match.Tackle.cs`, `Match.Contact.cs`, `Sim/Contact/ContactMath.cs`

**Trigger.** `TackleChecks` (`Match.Tackle.cs:56`) tests each defender who is upright and unblocked. Reach is 0.95 yd, 1.15 while lunging, plus 0.4 for the human. A second defender arriving at a wrapped carrier finishes the tackle.

**Human input.** TACKLE queues for up to 1 s. When the carrier comes within the wrap reach (2.9, 2.6 or 2.0 yd by assist level) the defender lunges and homes in. HIT STICK, DIVE and STRIP are separate actions.

**Odds.** `AttemptTackle` (`Match.Tackle.cs:93`) works in layers:

1. `ContactMath.TackleContest` blends timing `Qt` (55%) and approach angle (45%), then adds Tackle minus Break Tackle, momentum, helpers and the carrier's move, and stretches the result about 0.5.
2. The human defender gets +0.12, and everything is multiplied by `ArcadeRules.TackleMult` (0.95).
3. Smaller adjustments cover ratings with a human involved, chasing from behind, a late slide, stripping and a quarterback in the pocket.
4. `TackleCeiling` caps the result: 0.97, or 0.87 for a dive, minus 0.005 for each Break Tackle point over 60.

Human timing quality is 1.0 for a press up to about 0.7 to 0.8 s before contact, falls to a floor of 0.7 for earlier presses, and is 0.8 with no press at all. Computed odds for a human wrap from a neutral angle, before the small adjustments in step 3:

| Tackler TAK / carrier BTK | Good press | Pressed much too early | No press |
|---|---:|---:|---:|
| 95 / 70 | 92% | 92% | 92% |
| 80 / 80 | 87% | 79% | 86% |
| 70 / 70 | 92% | 79% | 86% |
| 70 / 95 | 80% | 60% | 68% |

**Outcomes.** A made tackle can become wrap-and-drive (0.3 to 0.8 s of struggle, `WrapTick`). A plain miss makes the defender stumble. A missed dive leaves him down for 1.4 s. The carrier who breaks one is immune for 0.45 s. A hit stick has its own odds (`BigHitOdds`): harder, more fumbles, more misses.

**Carrier moves.** Juke (a sideways pulse), spin, stiff arm and dive. Each has a cooldown and an effectiveness that depends on angle and timing. A truck move has odds and text but no input ever produces it (KI-14).

**Fumbles.** `FumbleOdds` starts at 0.9% and grows with hits, helpers and strips. Injuries apply only to the career player.

**Looks.** `Game/ContactDirector.cs` and `ContactDirector.Bodies.cs` fit bodies together and hand falling men to `Presentation/Players/BodyPhysics.cs`. This never feeds back into the simulation, so what is seen can differ slightly from what was decided.

## 5. Passing, catching and interceptions

Files: `Match.Offense.cs` (`Fire`, `ThrowTo`, `Window`), `Match.Ball.cs` (`ReleasePass`, `ResolveFlight`)

**Human throw.** Each receiver has a button. A tap picks the throw by distance: bullet under 8 yd, touch under 18, otherwise a lob. Holding for 0.18 s throws a bullet, and dragging aims it up to 5 yd off the receiver. The ball leaves 0.17 s later. Error comes from accuracy, pressure and movement multiplied by a random draw. No pass is allowed past the line.

**Arrival.** `ResolveFlight` (`Match.Ball.cs:161`) finds the receiver within 1.75 yd and a defender within 1.45 yd of the landing point.

- Uncontested: one catch roll from `AttributeModel` (Catching, throw type, catch mode).
- Contested: an interception roll (`InterceptionChance`), then a break-up roll, then the catch.
- Human receivers choose a catch mode: high point, possession or stride. Human defenders can press SWAT (2.1 yd) or PICK (2.3 yd).

`Game/PassTargetView.cs` draws a ring where the ball will land.

## 6. The quarterback: AI, scrambling and pass rush

`QbAI` (`Match.Offense.cs:163`) drops back, works through a read order on timers, and throws when separation and lane pass its thresholds. Otherwise it checks down, throws away or runs. Pressure counts from about 5 yd. It reads true positions (KI-11).

**Scrambling.** `WantsToRun`, `BestLane` and `QbTakeOff` handle CPU runs. A human simply runs. Crossing the line by 0.3 yd sets the `Scramble` flag, which ends passing and changes defender behavior. The quarterback can slide (`StartSlide`) and cannot be tackled once down. A linebacker becomes a spy when the quarterback takes off, and coverage men whose receivers are short come up.

**Pass rush.** Rushers have lanes: edge, gap or delayed (`LaneStep`). They win against blockers through the engagement system in section 8.

## 7. Defensive AI

File: `Match.Defense.cs`

- **Man** (`CoverMan`): leverage, reaction lag, a lost step at route breaks (`LostStep`), optional press with a jam and release contest (`JamCover`, `JamRelease`).
- **Zone** (`CoverZone`): each zone has a landmark and a leash. Defenders react to routes entering it, delayed by `ZoneReact`.
- **Play action** (`Bite`): defenders bite for 0.3 to 0.75 s by Awareness. `Fooled` does the same for fake kicks.
- **Pursuit** (`PursueCarrier`): runs to an intercept point from `ContactMath.InterceptPoint`.
- **Calls**: 13 defensive calls and 6 special teams units (`Sim/Teams/DefenseCalls.cs`): 6 zone or man bases, goal line, and 6 blitzes with different lanes.

## 8. Offensive AI: blocking, routes and carriers

File: `Match.Offense.cs`

**Blocking.** `PickUpRusher` assigns the nearest threat, `BlockAI` puts the blocker between his man and the ball, and `Engage` locks the two together. The lock is a **timer** set from ratings when contact starts: 1.2 to 4.6 s on passes, 0.5 to 3 s on runs. Each tick the rusher also has a small random chance to win (`Engagements`, line 608). A human defender fighting the block runs the timer 1.5 times faster. After a win the defender cannot be re-blocked for 0.8 s.

**Routes.** `FollowRoute` runs the legs defined in `Sim/Teams/Playbook.cs`, with speed kept through breaks set by Route Running. Receivers turn upfield, sit in holes or work back during a scramble. `Escort` makes teammates block downfield for the carrier.

**Carrier AI.** `CarrierAI` (line 450) scores 9 headings by nearby defenders, the goal and the sideline, and rolls for jukes, spins and stiff arms.

**Playbook.** 26 standard plays in 5 formations, each can be flipped, plus 4 fake kicks and the real kicks. `Sim/Teams/PlayCaller.cs` weights calls by situation and by team scheme. Both sides can audible.

## 9. Player switching

Files: `Match.Live.cs` (`SwitchPlayer`, `SelectDefender`, `LatchStick`), `Match.Offense.cs` (`AutoSwitchCore`)

SWITCH picks the defender nearest the ball, and pressing again within 1 s cycles. Before the snap a defender can be tapped directly. On offense, control follows the ball. Control does not jump automatically when a pass is thrown at a defender (`AutoSwitchOnThrow` is off at every assist level). After a switch the stick direction is latched until it moves about 35 degrees, so the new player does not run off on the old input.

## 10. Rules and match management

Files: `Sim/Rules/ArcadeRules.cs`, `Match.cs`, `Match.End.cs`, `Match.Kick.cs`

| Rule | Value |
|---|---|
| Halves | 2 x 2:00 by default (options to 5:00) |
| Downs | 4; first down at midfield, then goal to go |
| Touchdown / try | 6; 1 point from the 3, 2 points from the 10 |
| Field goal / safety | 3 / 2 |
| Mercy | Game ends at a 28-point lead |
| Clock | Runs; stops on incompletions, and out of bounds in a half's last 30 s |
| Overtime | Alternating possessions from midfield; 2-point tries forced from round 2; no round limit offline, tie after 4 rounds online |
| Penalties | None |
| Kicking | Kickoffs, punts, field goals, blocks, returns, fair catch, fakes; human meter with a sweet spot at 0.75 to 0.92 |

`ArcadeRules.After` is one function that decides score, next possession and game end. `Match.Snap.cs` places players. Online games add a 20 s play clock, a 12 s automatic snap and a 60 s idle forfeit.

## 11. Controls

Files: `Game/MatchControls.cs`, `Game/Controls/ControlSettings.cs`

A floating stick appears under the left thumb (dead zone 0.10, full at 0.75). Up to four context buttons sit on the right and change with 15 control modes. Swipes trigger jukes, spins and hit sticks. In the editor, keyboard keys work. There is no gamepad support.

Assist levels change help for the human only: pursuit steering 0.55 / 0.40 / 0.15, wrap reach 2.9 / 2.6 / 2.0 yd and input buffer 0.20 / 0.15 / 0.10 s for Rookie, Pro and All-Pro. These are **separate** from the CPU difficulty, which uses the same three names (KI-15).

## 12. Animation

File: `Presentation/Players/PlayerRig.cs` (class `PlayerAnimator`)

There are no animation clips. `PlayerAnimator` sets joint angles from speed, action and 17 key poses, with Catmull-Rom stride keys. `ContactIK` places hands. `Dances.cs` holds touchdown dances. `MatchPlayerView.cs` interpolates between simulation ticks. The skinned mesh comes from `Resources/Players/player_fgs.bytes` through `PlayerSkin.cs`.

## 13. Camera

Files: `Presentation/Camera/BroadcastCamera.cs`, `MatchRunner.PushAll`

The camera sits 9 yd up and 13 yd behind the offense with a 45-degree field of view, smoothed. It leads the ball, zooms by situation, and has a raised coach cam that shows assignments (`Game/CoverageView.cs`). It turns 180 degrees when possession changes, and the stick mapping follows the camera's current yaw.

## 14. Modes built on the match

- **Career**: `Sim/Career/*`, `Game/CareerScreen*.cs`. Four tiers, season, playoffs, story, combine, draft, trust and featured plays. The human plays one created player's unit; the rest is simulated and can be watched.
- **Practice, drills and tutorial**: `Match.Drill.cs`, `Game/PracticeScreen.cs`, `Game/Tutorial.cs`.
- **Online**: `Sim/Net/*`, `Online/*`. Both phones run the whole simulation and exchange only inputs. State hashes are compared every 60 ticks.
