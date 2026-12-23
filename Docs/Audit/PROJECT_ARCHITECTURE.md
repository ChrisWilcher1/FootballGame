# Project architecture

Independent audit of the Unity 7-on-7 football game, written so that a reviewer with no history on the project can understand it. No code was changed.

## 0. What was audited, and how to read these documents

| | |
|---|---|
| Repository | `github.com/chriswilcher1/footballgame` (private) |
| Commit audited | `04eec9966e1eb34b11b24b816bdd153e0df63db1`, Dec 23 2026 |
| Branches at that commit | `claude/project-thread-mchdsj` and `claude/project-thread-af7jn2` |
| **Do not review `main`** | `origin/main` holds only the Phase 0-1 scaffold (`953f1d1`). All real work is on the branch above. |
| Engine | Unity 6000.6.12f1, URP 17.6, C#, targets iPhone and iPad (landscape, iOS 15+, IL2CPP) |
| Size | 289 commits (Dec 8 to Dec 23 2026), 1,226 tracked files, 43,333 lines of C# |

Claims are labelled by how they are known:

- **Measured**: produced by running the simulation at this commit in .NET 8, outside Unity.
- **Read**: taken from the source at this commit.
- **Reported**: found by other work on this project and not reproduced in this audit.

**Limits of this audit.** The audit itself did not run this commit in the Unity Editor or on a phone. Another work session on this project later ran the Unity tests at this commit and reported that all passed (see `DEVELOPMENT_STATUS.md`). Feel, frame rate, audio mix and visual quality are therefore judged from code and simulation only. The career, front end, stadium, audio and look code was read less closely than the simulation, controls, camera, contact and online code.

Companion documents: `GAMEPLAY_SYSTEMS.md` (how each system works), `TECHNICAL_AUDIT.md` (quality and gameplay findings), `DEVELOPMENT_STATUS.md` (complete, partial, broken, missing), `KNOWN_ISSUES.md` (numbered list that the others refer to as KI-n).

## 1. The architecture in one page

The game is a **pure C# deterministic simulation** with a **Unity presentation layer** on top. This is the single most important fact about it.

```
 touch ──> MatchControls ──> MatchRunner.BuildInput ──> MatchInput (one per 60 Hz tick)
                                                            │
             offline: MatchTape    online: LockstepPeer <───┤──> other phone
                                                            ▼
                                             Match.Tick(input, 1/60)       FootballGame.Sim
                                             (all gameplay decisions)      no UnityEngine
                                                            │
                         ┌──────────────────────────────────┤
                         ▼                                  ▼
             state (Players, Ball, Phase)              Events (EvKind)
                         │                                  │
        MatchPlayerView / BallView / BroadcastCamera   GameAudio, BroadcastDirector,
        ContactDirector / BodyPhysics (look only)      MatchHud, TouchdownDirector, Haptics
```

Rules the code follows, stated in `README.md`:

1. Gameplay decisions live only in `Assets/_Project/Scripts/Sim`, which cannot reference UnityEngine (`noEngineReferences: true` in `FootballGame.Sim.asmdef`).
2. Every random number comes from `Sim/Core/SimRandom.cs` (mulberry32, seeded), and all math is `double`.
3. "No allocations per tick in Sim hot paths." This rule is currently broken (KI-22).

What follows from this design:

- The same seed plus the same inputs gives the same game. Instant replays, resume after closing the app, the career cut-away and online play all depend on it.
- **Unity physics is not used for gameplay or for hits.** There is no `Rigidbody`, `Animator` or `AnimationClip` in the scripts. Movement and collision are custom, in `Sim/Movement`. Falling bodies are a custom Verlet solver, in `Presentation/Players/BodyPhysics.cs`, and are visual only.
- Any change to the simulation changes every replay, saved game and online session. Builds are therefore compared by build id before resuming or connecting.

## 2. Assemblies

| Assembly | Folder | Files | Lines | References |
|---|---|---:|---:|---|
| `FootballGame.Sim` | `Scripts/Sim` | 49 | 10,719 | none, not even UnityEngine |
| `FootballGame.Presentation` | `Scripts/Presentation` | 9 | 1,841 | Sim |
| `FootballGame.Game` | `Scripts/Game` | 63 | 17,380 | Sim, Presentation, Input System, uGUI, URP |
| (none: `Assembly-CSharp`) | `Scripts/Online` | 6 | 1,202 | everything, plus Unity Services |
| `FootballGame.Editor` | `Scripts/Editor` | 8 | 810 | editor only |
| `FootballGame.Tests.EditMode` | `Tests/EditMode` | 33 | | |
| `FootballGame.Tests.PlayMode` | `Tests/PlayMode` | 25 | | |

`Scripts/Online` has no asmdef. It plugs into the game through static delegates that it fills at startup: `OnlineSession.InternetHost`, `InternetJoin`, `InternetMeet` and `SendReport` (`Game/OnlineSession.cs`), and `Accounts.Status` and `Accounts.Open` (`Game/Accounts.cs`). This keeps Unity Services out of the main assembly, but the wiring is invisible to the compiler.

## 3. Directory structure

```
/
├─ README.md                     early-phase readme, out of date (KI-31)
├─ Packages/manifest.json        package list (no packages-lock.json in the repo)
├─ Reference/
│  ├─ js-engine/                 original JavaScript engine files, read-only reference
│  └─ golden/make_golden.js      generates the parity data in Tests/EditMode/Golden
├─ Tools/
│  ├─ contact_preview/           renders tackles without Unity (C#, own Unity shim)
│  ├─ tackle_probe/Probe.cs      tackle measuring bot
│  ├─ turf_preview/              grass shader preview
│  ├─ player_detail/             Python: builds the player mesh detail
│  ├─ sideline/                  Python: bakes Resources/Sideline/sideline.bytes
│  └─ make_bank.py               builds Resources/Audio/bank.json
└─ Assets/
   ├─ Plugins/iOS/               FGAccounts.mm, FGHaptics.mm, FGShare.mm
   └─ _Project/
      ├─ Scripts/{Sim,Presentation,Game,Online,Editor}
      ├─ Tests/{EditMode,PlayMode}
      ├─ Resources/              951 files, 37 MB, all loaded by name at runtime
      │  ├─ Audio/ (887)  Logos/ (10)  Players/ (4)  Portraits/ (40)
      │  ├─ Shaders/ (3)  Sideline/ (1)  SignIn/ (5)
      │  └─ accounts.json        sign-in provider keys (all empty)
      └─ Art, Audio, Data, Prefabs, Scenes, Settings    almost only .gitkeep
```

Three things a reviewer will trip over:

1. **The repository is not a complete Unity project.** `ProjectSettings/`, every `.meta` file, both `.unity` scenes and `packages-lock.json` exist only on the owner's laptop (KI-1). The scenes are nearly empty: `Editor/MatchSceneBuilder.cs` and `Editor/ProjectBootstrap.cs` build them through the menu item *FootballGame > Setup Project*.
2. **Many folders are empty placeholders.** These hold only `.gitkeep`: `Scripts/{Audio,Networking,Platform,UI}`, `Scripts/Sim/{AI,Ball}`, `Scripts/Presentation/{Crowd,VFX}`, all of `Data/`, `Prefabs/` and `Settings/`, and most of `Art/`. The real code for those topics is elsewhere, as listed below.
3. **There are no prefabs, ScriptableObjects or Animator controllers.** The stadium, field, UI, uniforms and most animation are built in code at load. Player meshes, logos, portraits and audio come from `Resources`.

## 4. Runtime structure

### Scenes and navigation

There is one gameplay scene, `Scenes/Stadiums/Match.unity`, plus `Scenes/Labs/MovementLab.unity` for tuning. Title, team select, career, practice, tutorial, online and the match all run in `Match.unity`. Moving between them **reloads the scene** and passes state through static classes: `GameSetup`, `CareerSession`, `OnlineSession` and static fields on `MatchRunner`.

### One frame in a match (`Game/MatchRunner.cs`, `Update`, line 372)

1. Broadcast state (instant replay, career cut-away), then menus.
2. Time scaling: hit-stop runs at 0.08x for 0.09 s. The audible menu and coach cam hold the clock offline.
3. `SimClock.Accumulate` turns frame time into fixed 1/60 s ticks.
4. For each tick, `BuildInput` (573) makes a `MatchInput`. Offline it goes to `Match.Tick`, and `MatchTape` records it. Online it goes to `LockstepPeer.Pump`.
5. `PushAll` (621) copies positions to the views and sets the camera focus. The views interpolate between the last two ticks, so drawing can run at 120 Hz.
6. `UpdateHud` (886), markers, audio and `ContactDirector` run after the views are drawn.

### Persistence

| Data | Where | Code |
|---|---|---|
| Career (one slot) | `persistentDataPath/career.json` and `.bak` | `Game/CareerSession.cs` |
| Unfinished game | input tape and `ResumeInfo` | `Game/ResumeStore.cs`, `Game/MatchRunner.Resume.cs` |
| Settings, online name, rivals, practice bests, tutorial, tips | `PlayerPrefs` | `ControlSettings.cs`, `Rivals.cs`, `PracticeScreen.cs`, `Tutorial.cs`, `Tips.cs` |
| Problem reports | `persistentDataPath/Reports`, uploaded to Unity Cloud Save | `Online/ReportUploader.cs` |

## 5. Packages and external dependencies

From `Packages/manifest.json`:

| Package | Version | Use |
|---|---|---|
| `com.unity.render-pipelines.universal` | 17.6.0 | Rendering |
| `com.unity.inputsystem` | 1.20.1 | Touch input (EnhancedTouch) |
| `com.unity.ugui` | 2.6.0 | All UI (legacy `Text`, built in code) |
| `com.unity.services.multiplayer` | 2.2.1 | Relay and Lobby for internet play |
| `com.unity.services.cloudsave` | 3.4.0 | Problem report upload |
| `com.unity.test-framework` | 1.8.0 | Tests |
| `com.unity.cinemachine` | 6.6.0 | **Not used** by any script or asmdef. The camera is `BroadcastCamera.cs`. |
| `com.unity.ide.rider`, `ide.visualstudio` | 3.1.0, 2.0.27 | Editor only |

Unity Authentication and Unity Transport arrive as dependencies of the services packages. External services are Unity Cloud (Authentication, Relay, Lobby, Cloud Save), Apple Game Center and Sign in with Apple, Google OAuth and Facebook OAuth. Every sign-in provider is switched off in this build because `Resources/accounts.json` has no keys, so only anonymous guest play works. Art and audio were made with outside tools (Meshy for the player body, ElevenLabs for voices), and nothing calls those at runtime.

## 6. Script inventory

Paths are relative to `Assets/_Project/Scripts/`. The number is lines of code.

### Sim/Matches: the match itself

`Match` is one partial class of about 5,000 lines over 13 files. The other files are its data types.

| Script | Lines | Responsibility |
|---|---:|---|
| `Sim/Matches/Match.cs` | 484 | Setup, phases (`Step`), possessions, play-call clock, halves, final |
| `Sim/Matches/Match.Live.cs` | 492 | `TickLive` order of play, human buttons and movement, juke/spin/stiff arm, player switching, boundaries |
| `Sim/Matches/Match.Offense.cs` | 628 | Routes, CPU quarterback, throwing, handoffs, CPU carrier, blocking and engagements |
| `Sim/Matches/Match.Defense.cs` | 444 | Man and zone coverage, pass rush lanes, pursuit, play-action bite, spy |
| `Sim/Matches/Match.Tackle.cs` | 259 | Lunges, tackle checks, tackle odds and outcomes |
| `Sim/Matches/Match.Contact.cs` | 427 | Press jams, QB slide, carrier dive, wrap-and-drive, fumble odds, career injuries |
| `Sim/Matches/Match.Ball.cs` | 343 | Ball flight, catch/break-up/interception resolution, loose balls |
| `Sim/Matches/Match.Kick.cs` | 992 | Kickoffs, punts, field goals, blocks, returns, fakes, kick meter |
| `Sim/Matches/Match.Snap.cs` | 316 | Alignment, routes at the snap, audibles, pre-snap switching |
| `Sim/Matches/Match.End.cs` | 142 | The whistle: spot, downs, scores, possession changes |
| `Sim/Matches/Match.Stats.cs` | 139 | Box score bookkeeping |
| `Sim/Matches/Match.Drill.cs` | 123 | Practice, career and tutorial drill reps |
| `Sim/Matches/Match.Net.cs` | 30 | Tick counter and `StateHash` for desync checks |
| `Sim/Matches/MatchStats.cs` | 82 | `StatLine` and per-game stats container |
| `Sim/Matches/MatchTypes.cs` | 49 | `MatchInput`, phases, events, enums |
| `Sim/Matches/Player.cs` | 100 | One man on the field: body, assignment, action state |
| `Sim/Matches/BallState.cs` | 42 | Ball and flight state |

### Sim: everything the match uses

| Script | Lines | Responsibility |
|---|---:|---|
| `Sim/Movement/MovementSystem.cs` | 225 | Caps from ratings, `Drive`, turbo, fatigue, body collision, integration |
| `Sim/Movement/Steering.cs` | 147 | Turn-rate limit, cuts, acceleration curve |
| `Sim/Movement/Body.cs` | 54 | Body state and movement caps |
| `Sim/Contact/ContactMath.cs` | 166 | Tackle contest, hit stick odds, intercept point, tackle window and ceiling |
| `Sim/Core/SimMath.cs` | 58 | Double-precision helpers |
| `Sim/Core/SimClock.cs` | 47 | Fixed 60 Hz accumulator |
| `Sim/Core/SimRandom.cs` | 38 | Seeded generator |
| `Sim/Core/Field.cs` | 20 | Field geometry |
| `Sim/Players/AttributeModel.cs` | 266 | Turns ratings into gameplay numbers |
| `Sim/Players/AttributeConfig.cs` | 90 | All rating curves and the difficulty table |
| `Sim/Players/PlayerRatings.cs` | 62 | Ratings and `Athlete` |
| `Sim/Players/Rating.cs` | 51 | Rating, trait and position enums |
| `Sim/Rules/ArcadeRules.cs` | 152 | Points, clock, downs, conversions, overtime, field goal odds, `SpeedScale` |
| `Sim/Teams/Playbook.cs` | 188 | Formations and offensive plays |
| `Sim/Teams/DefenseCalls.cs` | 254 | Defensive and special teams calls, alignment |
| `Sim/Teams/PlayCaller.cs` | 199 | CPU play selection by situation and scheme |
| `Sim/Teams/Roster.cs` | 188 | Roster generation and overalls |
| `Sim/Teams/League.cs` | 129 | The 10 teams and their identities |
| `Sim/Teams/Venues.cs` | 67 | 10 stadium descriptions |
| `Sim/Teams/Weather.cs` | 71 | Clear, rain, snow (look only) |
| `Sim/Teams/Roles.cs` | 26 | Position enums |

### Sim/Career and Sim/Net

| Script | Lines | Responsibility |
|---|---:|---|
| `Sim/Career/CareerRules.cs` | 652 | Career data classes, tiers, seasons, grades, development, save version |
| `Sim/Career/CareerStory.cs` | 629 | Cast, relationships, story events, combine, draft |
| `Sim/Career/CareerRise.cs` | 219 | Trust, roles, promotion, challenges |
| `Sim/Career/CareerBody.cs` | 233 | Body types and starting ratings |
| `Sim/Career/CareerTeams.cs` | 139 | Builds teams for each tier |
| `Sim/Career/CareerStar.cs` | 65 | Featured plays for the career player |
| `Sim/Net/LanMatch.cs` | 451 | TCP pipe, handshake and lobby for same-Wi-Fi play |
| `Sim/Net/Lockstep.cs` | 282 | Lockstep peer, adaptive delay, hash checks |
| `Sim/Net/MatchTape.cs` | 191 | Offline input tape (replay, resume) |
| `Sim/Net/MatchLog.cs` | 187 | Online command log |
| `Sim/Net/InputCodec.cs` | 81 | 18-byte input encoding |

### Presentation

| Script | Lines | Responsibility |
|---|---:|---|
| `Presentation/Camera/BroadcastCamera.cs` | 103 | The only match camera |
| `Presentation/Ball/BallView.cs` | 36 | Draws the ball |
| `Presentation/Players/PlayerRig.cs` | 488 | Rig pivots and `PlayerAnimator`, the procedural animation |
| `Presentation/Players/BodyPhysics.cs` | 485 | 15-point Verlet falling bodies |
| `Presentation/Players/PlayerSkin.cs` | 223 | Loads the skinned player mesh |
| `Presentation/Players/MatchPlayerView.cs` | 152 | Draws one match player |
| `Presentation/Players/ContactIK.cs` | 137 | Two-bone arm IK |
| `Presentation/Players/Dances.cs` | 174 | Touchdown dances |
| `Presentation/Players/PlayerView.cs` | 43 | Movement Lab player view |

### Game: running a match

| Script | Lines | Responsibility |
|---|---:|---|
| `Game/MatchRunner.cs` | 1879 | Match host: setup, input, camera focus, HUD feed, menus, settings, career recording |
| `Game/MatchRunner.Broadcast.cs` | 407 | Replays and career cut-away |
| `Game/MatchRunner.Playbook.cs` | 256 | Play-call screens and featured plays |
| `Game/MatchRunner.Resume.cs` | 125 | Save and resume a game |
| `Game/MatchControls.cs` | 927 | All match touch controls, 15 modes |
| `Game/MatchHud.cs` | 916 | Scoreboard, cards, menus, markers |
| `Game/MatchHud.Broadcast.cs` | 209 | Drive tracker, lower thirds |
| `Game/MatchHud.Stats.cs` | 218 | End-of-game stats |
| `Game/ContactDirector.cs` | 772 | Fits pairs of players together in contact |
| `Game/ContactDirector.Bodies.cs` | 788 | Hands bodies to the physics solver and back |
| `Game/CoverageView.cs` | 267 | Coach-cam assignment drawing |
| `Game/PassTargetView.cs` | 111 | Pass landing ring |
| `Game/TurboMeterView.cs` | 157 | Turbo arc |
| `Game/TouchdownDirector.cs` | 141 | Celebrations |
| `Game/Controls/ControlSettings.cs` | 71 | Control preferences and assist levels |
| `Game/Controls/ControlArt.cs` | 91 | Generated button sprites |
| `Game/Platform/Haptics.cs` | 28 | iPhone haptics |
| `Game/Platform/Share.cs` | 28 | Share sheet |
| `Game/ResumeStore.cs` | 108 | Resume file |
| `Game/GameplayLog.cs` | 37 | Records what the look code played, for tests |
| `Game/MovementLab.cs` | 212 | Movement tuning scene |
| `Game/TouchControls.cs` | 159 | Movement Lab controls only |
| `Game/FieldBuilder.cs` | 103 | Movement Lab field only |

### Game: screens and flow

| Script | Lines | Responsibility |
|---|---:|---|
| `Game/FrontEnd.cs` | 334 | Title and team select |
| `Game/GameSetup.cs` | 28 | Choices carried over the scene reload |
| `Game/CareerScreen.cs` | 663 | Career root, results, season |
| `Game/CareerScreen.Create.cs` | 457 | Player creation |
| `Game/CareerScreen.Hub.cs` | 449 | Career hub tabs |
| `Game/CareerScreen.Story.cs` | 549 | Story, combine, draft |
| `Game/CareerSession.cs` | 69 | Career save file |
| `Game/OnlineScreen.cs` | 449 | Online setup |
| `Game/OnlineSession.cs` | 121 | Connection carried over the reload |
| `Game/Rivals.cs` | 136 | Online name and records |
| `Game/PracticeScreen.cs` | 127 | Practice |
| `Game/Tutorial.cs` | 368 | Four coached lessons |
| `Game/TutorialScreen.cs` | 105 | Lesson list |
| `Game/RosterScreen.cs` | 211 | Roster ratings |
| `Game/PlayerPreview.cs` | 155 | 3D created player |
| `Game/Accounts.cs` | 16 | Account hooks for the title screen |
| `Game/Tips.cs` | 39 | One-time tips |
| `Game/UiKit.cs` | 156 | UI helpers |
| `Game/SafeFrame.cs` | 34 | Safe area |

### Game: look and sound

| Script | Lines | Responsibility |
|---|---:|---|
| `Game/StadiumBuilder.cs` | 752 | Builds the stadium |
| `Game/StadiumDressing.cs` | 327 | Pylons, chains, field furniture |
| `Game/StadiumReflections.cs` | 90 | Reflection probe |
| `Game/VenueAtmosphere.cs` | 524 | Sky, light, surroundings |
| `Game/SidelineLife.cs` | 490 | Sideline people and props |
| `Game/SidelineAsset.cs` | 136 | Loads the sideline mesh file |
| `Game/WeatherFx.cs` | 131 | Rain and snow |
| `Game/BroadcastLook.cs` | 46 | Post-processing |
| `Game/RenderQuality.cs` | 111 | Quality settings and frame-rate governor |
| `Game/PlayerModelBuilder.cs` | 378 | Uniforms and player bodies |
| `Game/Art/FieldPainter.cs` | 265 | Field texture |
| `Game/Art/LogoPainter.cs` | 263 | Logos |
| `Game/Art/PlayArt.cs` | 242 | Play diagrams |
| `Game/Art/BlockFont.cs` | 139 | Vector font |
| `Game/Art/BlockDigits.cs` | 78 | Jersey numbers |
| `Game/Art/PortraitPainter.cs` | 116 | Career portraits |
| `Game/Art/TurfMaps.cs` | 96 | Grass textures |
| `Game/Audio/GameAudio.cs` | 251 | Crowd, hits, whistle, mix |
| `Game/Audio/BroadcastDirector.cs` | 200 | Maps match events to commentary |
| `Game/Audio/Commentary.cs` | 169 | Booth and PA pacing |
| `Game/Audio/AudioBank.cs` | 100 | Loads `Resources/Audio/bank.json` |

### Online

| Script | Lines | Responsibility |
|---|---:|---|
| `Online/AccountService.cs` | 387 | Unity Authentication and providers |
| `Online/AccountScreen.cs` | 193 | Account screen |
| `Online/InternetMatch.cs` | 284 | Relay codes and Lobby meeting |
| `Online/RelayLink.cs` | 196 | Lockstep packets over Unity Transport |
| `Online/NativeSignIn.cs` | 71 | iOS sign-in sheets |
| `Online/ReportUploader.cs` | 71 | Problem report upload |

### Editor

| Script | Lines | Responsibility |
|---|---:|---|
| `Editor/ProjectBootstrap.cs` | 147 | Setup Project menu item |
| `Editor/MatchSceneBuilder.cs` | 74 | Builds the match scene |
| `Editor/IosBuild.cs` | 47 | Xcode export and build stamp |
| `Editor/IosPostProcess.cs` | 58 | Info.plist changes |
| `Editor/PlayerMaterial.cs` | 85 | Player materials |
| `Editor/CoverageMaterial.cs` | 37 | Coach-cam material |
| `Editor/ContactSnapshots.cs` | 231 | Contact sheet of tackles and blocks |
| `Editor/AnimSnapshots.cs` | 131 | Contact sheet of animations |

## 7. Where to change what

| To change | Go to |
|---|---|
| Speed, acceleration, turning | `Sim/Players/AttributeConfig.cs`, then `Sim/Movement/MovementSystem.cs`, `Steering.cs`; global scale `ArcadeRules.SpeedScale` |
| Turbo | `TurboTuning`, `Match.cs` constructor, `MovementSystem.UpdateTurbo` |
| Tackle odds | `Sim/Contact/ContactMath.cs` (`TackleContest`) **and** `Match.Tackle.cs` (`AttemptTackle`); both layers matter |
| Blocking | `Match.Offense.cs`: `BlockAI`, `PickUpRusher`, `Engage`, `Engagements` |
| Coverage and pursuit | `Match.Defense.cs` |
| CPU quarterback | `Match.Offense.cs`: `QbAI` |
| Catching, interceptions | `Match.Ball.cs`: `ResolveFlight` |
| Plays, defensive calls | `Sim/Teams/Playbook.cs`, `Sim/Teams/DefenseCalls.cs` |
| Touch controls | `Game/MatchControls.cs`, `Game/Controls/ControlSettings.cs`, `MatchRunner.BuildInput`, `Match.Live.cs` (`HumanButtons`, `HumanMove`) |
| Camera | `Presentation/Camera/BroadcastCamera.cs` and `MatchRunner.PushAll` |
| How hits look | `Game/ContactDirector.cs`, `Game/ContactDirector.Bodies.cs`, `Presentation/Players/BodyPhysics.cs` |
| Rules, clock, overtime | `Sim/Rules/ArcadeRules.cs`, `Match.End.cs`, `Match.cs` |

## 8. Working without Unity

The simulation compiles as a plain .NET 8 project by including `Scripts/Sim/**/*.cs`. The EditMode tests that do not touch `Game` code run the same way with a small shim for `UnityEngine.JsonUtility`, `Mathf` and `Debug`. This is the fastest way for another assistant to test gameplay ideas: a full CPU game simulates in roughly an eighth of a second (measured).

Tests that need Unity: `CareerSaveTests`, `LeagueTests`, `LockstepTests`, `ControlsTests`, `BodyPhysicsTests`, `RivalsTests` and everything in `Tests/PlayMode`.
