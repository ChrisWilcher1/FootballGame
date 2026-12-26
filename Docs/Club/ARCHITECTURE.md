# FootballGame: club and player progression architecture (Phase 0)

Dec 26, 2026. Living version: https://claude.ai/artifact/M9hGpXPSis6UifooKn7SxC

The club game can be built beside the football engine without changing it. A match already accepts any two teams of 14 rated players, so a club lineup can go in as an ordinary team. In a check of 10 full games, copied rosters played out identically to the originals on every tick.

Nothing has been implemented. The audit covers commit `2ca7653`, the gameplay version approved on December 26.

## Decisions for Chris

| Decision | Recommendation | Why |
| --- | --- | --- |
| What happens to the current career mode? | Keep it as a separate mode with its own save. The club becomes the main mode when Phase 3 is done. | Career follows one player and the club follows 24. Merging them would put a finished mode at risk. |
| Do coins or chests ever cost real money? | Not in the first release. Everything is earned by playing. | It avoids pay-to-win and Apple’s odds rules, and lets the economy be tuned first. The wallet can support purchases later. |
| How are uneven clubs treated in ranked games? | Match by ranked rating first, inside a club power range, and count the power gap when ratings change. | A 6-point power gap already wins 72% of games (measured below). |

Phase 1 depends on none of these answers. It does need the My Team reference screenshot, which has not arrived; the mock-up here follows the written description only.

## What exists today

The match simulation is pure C# with no Unity code in it, runs at a fixed 60 steps a second, and gives the same game for the same seed and inputs. That makes both a clean link to the club and server checking realistic.

| System | Where | Use for the club |
| --- | --- | --- |
| Match engine, tackle timing, contact | `Sim/Matches`, `Sim/Contact` | Use as it is. No edits. |
| Player ratings and positions | `Sim/Players` | Reuse the 26 ratings. Club cards store whole numbers and convert at the link. |
| Team and roster spot | `Sim/Teams/Roster.cs` (`TeamInfo`, `RosterSpot`) | Reuse as the way into a match. |
| Roster generator | `RosterFactory` | Reuse its position templates and speed limits to write the player catalog. Don’t use its random names. |
| League teams, lower-tier clubs, stadiums | `League.cs`, `CareerTeams.cs`, `Venues.cs` | Reuse as solo opponents. |
| Box score and game grade | `MatchStats.cs`, `CareerRules.Grade` | Reuse for XP. Linemen have no stats, so they need a team-based grade. |
| Career abilities | `CareerStory.cs` | Reuse the idea: an ability adds points to a rating. |
| Career save | `CareerSession.cs` | Copy the write-then-swap and backup method. Fix its handling of saves from newer versions. |
| Roster table, 3D player preview, UI helpers | `RosterScreen.cs`, `PlayerPreview.cs`, `UiKit.cs` | Reuse the helpers, safe-area handling and preview. The My Team screen is new. |
| Online play | `Sim/Net`, `Online` | Extend. It sends two league team numbers today, not rosters. |
| Sign-in | `AccountService.cs` | Reuse. Guest sign-in works; the named providers are off. |

### Findings that shape the design

1. **The base branch matters.** `main` is still the December 8 scaffold. This work starts from `2ca7653` and takes in the difficulty update when it is approved.
2. **The match has no bench.** It uses exactly 14 starters. Reserves are a choice made between games.
3. **There is no tight end or kicker on the field.** Clubs collect eight positions: QB, RB, WR, OL, DL, LB, CB and S.
4. **Some ratings do little or nothing.** Kick power and kick accuracy are never used. Receiver jumping counts only when a person picks the high catch.
5. **Only four of eight player traits do anything,** and no roster assigns any of them. Three are positive: quick release, strong hands and secure ball carrier.
6. **The name generator can produce real NFL names.** Its lists include Chris, Andre and Derrick with Johnson. Club players need a written catalog and a blocked-name check.
7. **Online packets are trusted.** A modified app can send moves for its opponent (`Lockstep.cs`, `Read`). This must be fixed before ranked play.
8. **The app is already locked to landscape** in its project settings.

## Architecture

Four parts are added, and the engine gets none of them. The compiler enforces the split: the Club module cannot reference the engine, and the engine cannot reference the Club module.

*Diagram: The club and the football engine meet only at the link (Code modules and what each one uses)*

An arrow means: uses. Blue parts are new.\
ClubUI: club screens · My Team, player detail, rewards, recruiting · Shows data and sends requests; no rules\
Game: title, match and HUD · Gains one CLUB button and one way to start · a match from a club lineup\
Club: data and rules · Players, lineup, levels, · coins, chests, rewards · Never sees a match\
ClubMatch: the link · Lineup in: 14 players · Report out: score, stats\
Sim: football engine · Unchanged · Never sees levels, rarity · or coins\
Club server (Phase 4) · Runs the same Club rules, so the phone and the server cannot disagree about them · Replays a disputed match with the same engine and the lineups it holds

### Rules that keep the parts separate

- Every change to a club is a request, such as “swap these two players” or “claim this reward”. The Club rules accept or refuse it and return the new state.
- Screens talk to one interface, `IClubService`. Phases 1 to 3 use a version that saves on the phone. Phase 4 swaps in a server version, and the screens stay the same.
- A match receives a fixed lineup at kickoff. Upgrades made later apply to the next game.
- The Club rules never read the clock or roll dice themselves. Time and random seeds are passed in, so results can be tested and repeated.

### Folder structure

```
Assets/_Project/
  Scripts/
    Club/              FootballGame.Club (no Unity, no Sim)
      Model/           PlayerDef, PlayerCard, ClubState, Lineup, Wallet
      Rules/           RatingCalc, LineupRules, LevelRules, RewardRules, ChestRules, RecruitRules
      Catalog/         loading and checking the player list and tuning numbers
      Service/         IClubService, requests, results
    ClubMatch/         FootballGame.ClubMatch (uses Club and Sim; no Unity)
      LineupToTeam.cs  club lineup -> TeamInfo
      MatchReport.cs   finished match -> report
    ClubUI/            FootballGame.ClubUI (uses Club, ClubMatch, Game)
      MyTeam/  PlayerDetail/  Widgets/  LocalClubService.cs
  Resources/Club/      players.json, tuning.json, badges
  Tests/EditMode/Club/ and Tests/PlayMode/Club/
Server/ClubModule/     server project (Phase 4)
Docs/Club/             this proposal and later decisions
```

### Dependencies

Phase 1 adds no packages. The project already includes Unity’s sign-in, Cloud Save and multiplayer packages. Phase 4 adds Cloud Code, and Phase 6 adds Leaderboards. The player list and tuning numbers are JSON files because the server cannot read Unity asset files.

## Data models

A player is stored in two halves: who he is, which never changes and ships with the game, and what this club has done with him. Ratings are always calculated from the two and never saved, so a balance change reaches every club at once.

```
// Ships with the game (players.json)
PlayerDef    Id, First, Last, Position, Archetype, Rarity,
             BaseRatings{SPD:88,...}, HeightIn, WeightLb, Skin, Number, AbilityId

// Belongs to a club
PlayerCard   PlayerId, Level, Xp, SkillPoints, Spent{CTH:3,...}, AbilityOn, AcquiredFrom
ClubState    SchemaVersion, Revision, ClubId, Name, Abbr, Colors, BadgeId,
             Cards[], Lineup, Wallet, Chests[], RecruitBoard, League, Ledger[]
Lineup       14 slots -> PlayerId     (reserves = every card not in a slot)
Wallet       Coins                    (whole numbers, never below zero)
LedgerEntry  RequestId, Kind, CoinsDelta, Source

// Crosses to a match
LineupSheet  ClubId, Name, Colors, 14 x PlayerSheet, Hash
PlayerSheet  PlayerId, Name, Number, Position, final ratings, Weight, Skin, Traits

// Comes back from a match
MatchReport  MatchId, Mode, Score, OpponentPower, StatLine per PlayerId,
             SeedAndLogHash, SimRulesVersion
```

### Rules on the data

- A club holds each player once. A duplicate becomes training XP for that player.
- The roster holds up to 24: 14 starters and 10 reserves. A player fills only his own position. The three line spots are interchangeable, as are the two receivers, tackles, corners and linebackers.
- A lineup can never have an empty spot. A swap is one step, and a starter cannot be released until he is replaced.
- Each request carries an id. Sending it twice pays once.
- Saves carry a version and upgrade step by step. A save from a newer version is never overwritten.

## How attributes reach the simulation

The engine already turns ratings into speed, catching, tackling and the rest. The club only has to hand it finished numbers:

1. `RatingCalc` adds base ratings, level growth, spent skill points and ability boosts, then applies the position’s limits.
2. The result is a `PlayerSheet` of whole numbers from 40 to 99.
3. `LineupToTeam` builds a normal `TeamInfo` with 14 roster spots, fresh for each match because fatigue changes players during play.
4. The match starts exactly as it does today.

No engine file changes, so tackle timing and contact stay as approved and the engine’s rules version stays the same.

### How much a stronger club wins

Both sides were computer-played at Pro, 600 games per row. Win rates are accurate to about 2 points either way.

| Power gap | Stronger club wins | Average winning margin |
| --- | --- | --- |
| 0 | 51% | 0.4 |
| 2 | 61% | 2.5 |
| 4 | 67% | 3.9 |
| 6 | 72% | 5.7 |
| 9 | 83% | 8.6 |
| 12 | 91% | 12.5 |
| 16 | 95% | 15.5 |

The engine also stays stable at every level a club can reach. With two even teams rated anywhere from 58 to 96, scoring stayed between 16 and 18 points a game and completions between 66% and 74%. Interceptions rose from 3% to 6%.

### Which positions win games

This is the most important finding for the card system. Each row raises every rating of one position group by 8 points, again over 600 games.

| Position group | Win rate | Average margin |
| --- | --- | --- |
| Receivers | 65% | +3.9 |
| Running back | 65% | +4.3 |
| Linebackers | 59% | +1.7 |
| Cornerbacks | 56% | +1.4 |
| Safeties | 55% | +1.2 |
| Offensive line | 50% | 0.0 |
| Defensive line | 50% | -0.2 |
| Quarterback | 50% | -0.5 |

**Better quarterbacks and linemen do not win more games in these tests.** A better defensive line does get more sacks, about 1.7 a game against 1.2, but not more wins. People controlling the quarterback may see a different result, which has not been measured.

This does not block the My Team screen. It should be settled before Phase 3 lets owners spend points on those positions. The fix belongs in the engine, so it would be proposed as separate gameplay work, with its own measurements and approval.

### Rules for ratings on cards

- **Never sell a rating that does nothing.** Receiver cards show release (REL) instead of jumping, because jumping counts only when a person picks the high catch.
- The club keeps its own list of card ratings and its own overall formula. The engine’s list stays as it is.
- Every rating on a card gets a test that changing it changes games.

## My Team screen

The whole offense or defense fits on one landscape phone screen with no scrolling: seven cards grouped by position. The mock-up uses fictional players and a placeholder club.

![My Team mock-up](my_team_mockup.webp)

### Player card, top to bottom

- **Overall rating**, the largest thing on the card, with the position under it.
- **Rarity** as one to five stripes down the left edge, like helmet stripes. The count carries the meaning, so it works without color.
- **Portrait** taken from the game’s own 3D player in the club’s uniform, with his number and skin tone. It costs nothing per player and changes with the uniform.
- **Level** beside the portrait.
- **Name and rarity name.**
- **Four or five rating bars**, the same ones that make up his overall. Bars run from 40 to 99, and 90 or higher turns gold.
- **Ability**, or the level that unlocks it.

### Layout and behavior

- Tabs switch between Starters and Reserves. A second pair switches between Offense and Defense.
- Reserves scroll sideways inside their position groups.
- Tapping a card opens player detail: large 3D player, every rating with its meaning, level progress, ability, and SWAP.
- SWAP shows only players who can fill that spot, with the change in each rating and in club power before confirming.
- On iPad the cards grow taller and show the same content.

### Visual identity

The look extends the game’s broadcast style: dark navy, club color, and gold kept for power and top ratings. The striped rarity edge and helmeted portraits are ours. When the reference screenshot arrives, it guides information order and density, not artwork.

### How it is built

| Part | Job |
| --- | --- |
| `MyTeamPresenter` | Turns club data into plain card data. No Unity, so it is fully testable. |
| `MyTeamScreen` | Lays out tabs, groups and cards. Holds no rules. |
| `PlayerCardView` | One reusable card in three sizes: lineup, reserve and swap row. |
| `PlayerDetailView` | Detail and swap. |
| `PortraitCache` | Films each player once and keeps the picture. |

The screen uses the same Unity UI system as every current screen, through `UiKit`. Changing UI systems now would mean maintaining two. It does need one properly licensed display font, because the current screens use Unity’s built-in font.

## Progression and economy

Playing matches drives everything. The numbers below are starting values for tuning, kept in one file, and none has been tested with players.

### Rarity

| Rarity (working names) | Stripes | Typical overall at level 1 | Top level | Typical overall at top level |
| --- | --- | --- | --- | --- |
| Prospect | 1 | 66 | 15 | 72 |
| Starter | 2 | 70 | 20 | 78 |
| Standout | 3 | 74 | 25 | 84 |
| All-League | 4 | 78 | 30 | 90 |
| Legend | 5 | 82 | 30 | 94 |

Individual players vary by about 3 points either way. A top-level Starter beats a new Standout, so developing a player stays worthwhile.

### XP, levels and skill points

- Every starter earns about 100 XP a game: a base amount, plus a bonus for his grade and for winning. Reserves earn a quarter.
- Going from level N to N+1 costs 100 + 40 x (N - 1) XP. A regular starter reaches level 10 in about 23 games, level 20 in 87 and level 30 in 191.
- Each level adds one rating point chosen by the player’s archetype and one skill point the owner spends.
- Skill points go only into ratings that matter at his position, with at most 10 in one rating. Speed also stays inside the position’s current limit, so nobody builds a 95-speed lineman.
- Refunding skill points costs coins.

### Coins, chests and recruiting

| System | Earned from | Spent on or gives |
| --- | --- | --- |
| Coins | Matches, league finishes, daily goal | Recruiting, skill refunds |
| Chests | Every third win, league finishes | Coins, training XP, sometimes a player |
| Recruiting | Coins | One of three visible players; the board refreshes daily |

- **Recruiting is the main way to get players.** The owner sees exactly who he is buying. Chests are a bonus.
- Chests show their odds, open at once with no timers, and guarantee a Standout or better within a fixed number of openings.
- There is one currency. A second would only be needed for real-money sales.
- Before real play, a simulated owner plays 200 games through these rules to catch runaway coins or stalled progress.

If chests or anything that buys them is ever sold, Apple requires the [odds to be shown before purchase, and bought currency may not expire](https://developer.apple.com/app-store/review/guidelines/).

### Abilities

Phase 1 abilities use only effects the engine already has: the three working positive traits, or a boost of 3 to 5 points to one rating. New on-field abilities would change the engine, so each would be proposed and tested as gameplay work.

## Club power and ranked rating

Club power says how strong the roster is. Ranked rating says how well the person wins. They live in different records, are changed by different code, and neither is ever an input to storing the other.

|  | Club power | Ranked rating |
| --- | --- | --- |
| Measures | Average overall of the 14 starters | Results against other people |
| Changes when | A player levels up or the lineup changes | A ranked game ends |
| Never changed by | Winning or losing | Upgrades, coins, chests or solo games |
| Used for | Solo opponents, matchmaking range | Matchmaking, divisions, leaderboard |
| Starts at | About 67 | 1,000 |

### Making them work together fairly

- **Matchmaking** looks for the closest rating among clubs within 3 power points, then widens to 6 as the wait grows. The versus screen shows both numbers.
- **Rating changes** use the expected result, which counts the power gap. In the measured games, one power point was worth about 30 rating points. A 6-point stronger club was expected to win 72%, so it gains little by winning and loses more by losing.
- **Seasons** partly reset ranked rating toward 1,000. They never reset players, levels or coins.
- **Friendly games** use real clubs but move neither number.

The 30-point figure comes from computer-played games. It should be refitted from real ranked games before the first full season.

## Online and server authority

The phone may show and request, but once ranked play exists, only the server decides what a club owns. Phase 1 to 3 clubs live on the phone and can be edited by their owner, so they must not carry into ranked play unchecked.

| Item | Who decides | How |
| --- | --- | --- |
| Cards, levels, coins, chests | Server | Phone sends a request with an id; server applies the Club rules and returns the result |
| Chest contents, recruiting board | Server | Server rolls and records the seed |
| Lineups in a ranked match | Server | Server locks both sheets and gives both phones the same match ticket |
| Moves during a match | The two phones | Current synchronized play, unchanged |
| Match result | Server | Both phones report the result and game fingerprint |
| Ranked rating | Server | Updated once per match ticket |

### Settling a ranked result

1. Both phones agree: the result is accepted.
2. They disagree: the server replays the recorded inputs with the lineups it holds and uses that score.
3. One phone never reports: the other’s record is replayed. Leaving counts as a loss; a dropped line has a short reconnect window.

A full game takes about 0.2 seconds to replay on one processor core here. Unity Cloud Code allows [15 seconds and 512 MB per call](https://docs.unity.com/en-us/cloud-code/modules/reference/limits), so replay should fit.

### Recommended service

Unity Cloud Code and Cloud Save, because the project is already linked to Unity’s services and the rules are C#. Their [free monthly amounts](https://unity.com/products/gaming-services/pricing) are 1 million calls, 20 compute hours and 5 GB of saves. Leaderboards and matchmaking are listed as free under fair use, and relay is free for the first 50 average simultaneous players.

### Work required before ranked play

- Send full lineup sheets when a match starts. Today only league team numbers are sent. The match log and resume file need the same change.
- Refuse moves sent for the wrong side, impossible tick numbers and unknown packets.
- Add reconnect after a dropped connection.
- Test two real phones, which has never been done.
- Prove that an iPhone and the server calculate identical games. If tiny math differences appear, server replay will need a different method, so this is tested early, in Phase 2.

## Phases and testing

Each phase ends with something playable, a report and your approval before the next one starts.

| Phase | What you get | Must pass before moving on |
| --- | --- | --- |
| 1. My Team | Working screen with 24 fictional players, cards, ratings, starters, reserves and swaps, saved on the phone | Acceptance list below |
| 2. Play with your club | Your lineup in solo games, with names, numbers and appearance | Copied-lineup test identical on every tick; replay and resume keep the lineup; same game calculated on iPhone and server |
| 3. Progression | XP, levels, skill points, coins and rewards | 200-game economy simulation; each reward pays once; quarterback and line question settled |
| 4. Server clubs | Clubs stored and changed on the server | Edited phone data rejected; repeated and lost requests handled; phone-only clubs handled by a clear rule |
| 5. Recruiting and chests | Recruiting board, chests with shown odds | 100,000 simulated openings match the shown odds; guarantee always honored |
| 6. Ranked league | Matchmaking, ranked rating, divisions, seasons | Packet checks and reconnect done; disputed results replayed correctly; two real phones play full games |

### Phase 1 acceptance list

- The CLUB button on the title screen opens My Team, and Back returns.
- All 14 starters and 10 reserves appear in the right position groups, on offense and defense.
- Every card shows overall, rarity, level, portrait, rating bars and ability.
- A reserve can replace a starter only at his own position, and club power updates at once.
- The lineup survives closing the app. A damaged save falls back to its backup.
- Text fits and nothing touches the notch on a small iPhone, a large iPhone and an iPad.
- No file under `Sim` changes.

Levels and abilities are shown in Phase 1 but cannot be changed yet. The players don’t enter matches until Phase 2.

### Tests in every phase

- **Existing tests stay unedited and give the same results.** At the base commit, Unity passes 264 of 264 edit-mode tests and 31 of 32 play-mode tests. The one failure is the known Venue capture.
- **Engine fingerprint:** a fixed set of computer-played games must produce the same results as at the base commit.
- **Separation test:** the build fails if the Club module references the engine, or the engine references the Club module.
- **Club rule tests** run without Unity, covering lineups, ratings, repeated requests and save upgrades.
- **Name check:** no catalog player matches a blocked real name.
- **Screen captures** on iPhone and iPad sizes are reviewed before you see a build.

## Risks

| Risk | Effect | Response |
| --- | --- | --- |
| Quarterback and line ratings don’t win games | A rare quarterback card feels worthless | Separate, approved gameplay work before Phase 3 |
| Power decides ranked games | Skill matters less; it feels like pay-to-win even without sales | Matchmaking range, power counted in rating changes, slow growth at the top |
| iPhone and server calculate slightly different games | Server cannot settle disputes by replay | Test in Phase 2, before the server is built around it |
| Code branches drift apart | Later merges get hard; `main` is far behind | Few edits outside the new folders; take in approved gameplay work at the start of each phase |
| Some Unity project files exist only on the laptop | A cloud-only build can miss settings | Every phase gets a full Unity check on the laptop |
| A fictional player matches a real one | Legal exposure | Written catalog, blocked-name check, no real likenesses |
| The economy is too fast or too slow | Owners finish early or give up | One tuning file, simulated seasons, then adjust from play |
| Clubs built before the server can be edited | Unfair ranked start | Do not carry their levels or coins into ranked play without a rule you approve |
| Many cards and portraits slow the phone | Stutter when scrolling | Film portraits once and reuse them; measure on a real iPhone in Phase 1 |
| Service costs grow with players | Monthly bill | Few server calls per match; review usage at each online phase |
| Too much at once | Nothing gets finished | One phase at a time, with approval between |

## Next step

With your approval, Phase 1 starts on `claude/project-thread-8pwal8`, the branch set aside for this work. The reference screenshot is the only other thing it needs.
