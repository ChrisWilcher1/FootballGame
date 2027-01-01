# FootballGame: Franchise Mode and player progression architecture (Phase 0, revised)

Dec 26, 2026. Living version: https://claude.ai/artifact/M9hGpXPSis6UifooKn7SxC

Most of Franchise Mode can be built beside the football engine without changing it. That covers the roster, cards, development, recruiting, offline leagues and championships. **New formations are different: the I-Formation, two-tight-end and spread sets and the defensive packages all need work inside the match simulation.** They are planned here as separate gameplay milestones with their own approval.

This version follows the fuller brief of December 26 and replaces the first draft. The audit covers commit `6518b0b`, which adds the approved difficulty levels. No game code has been changed.

## Decisions for Chris

| Decision | Recommendation | Why |
| --- | --- | --- |
| What happens to the current one-player career? | Keep it playable and unchanged as a second offline mode, My Career. Franchise becomes the main one. | It is finished and tested. It follows one player, so turning it into a 20-player franchise would be a rewrite. |
| Can players developed offline be used in Ranked? | Yes, after the server checks that the roster is legal, with most of the power gap removed for the match. | Offline saves can be edited. This lets Franchise count online while making an edited save worth little. |
| When do the new formations arrive? | In Phase 3, after the first offline season is playable. | A quick trial shows they break the running game until the defense is taught to answer them (section 6). |
| Which rosters does Quick Play use? | Decided: the existing league teams at first. Your own franchise joins once Ranked’s roster checks exist. | League teams already work online today. |

Nothing costs real money in this plan. My Team can start before the open decisions are settled.

**Decided by Chris on December 26:** the architecture stays. Quick Play starts with the existing league teams. Players are upgraded with an UPGRADE button that costs coins. A new owner builds the team in a tutorial, from a very low rating, and picks an offensive and a defensive style.

**The design details now live in [TEAM_DESIGN_SPEC.md](TEAM_DESIGN_SPEC.md).** Where the two differ, the specification wins. This document remains the reference for the architecture.

## 1. Existing architecture

The match simulation is plain C# with no Unity code. It runs 60 fixed steps a second and gives the same game for the same seed and inputs. Unity draws what it reports.

| Area | What exists today |
| --- | --- |
| Player data and identity | `RosterSpot` holds a name, number, position, ratings and overall. There is no permanent player id. Rosters are generated from a seed, never stored. |
| Attributes | 26 ratings, each used only at the positions that need it, plus eight traits. Four traits do something and none is assigned to anyone. |
| Overall and team rating | A player’s overall is the plain average of four or five ratings for the position. A team’s overall is a number written into the team, not calculated from its players. |
| Positions and lineup | Seven fixed offensive spots (C, LG, RG, QB, RB, WR, WR) and seven defensive spots (two DT, OLB, MLB, two CB, S). Exactly 14 players, no bench. |
| Formations and plays | Five alignments (shotgun, twins, empty, pistol, tight) and 26 plays. Each formation places the two receivers, the back and the quarterback. All five use the same seven people. |
| Defensive calls | 13 calls plus six for kicks. A call gives each of the same seven defenders a job: rush, man, zone or spy. |
| Substitutions | None by choice. A cornerback stands in at quarterback on kick returns, and career injuries bring in a generated backup. |
| Models and animation | One 3D body for everyone, posed by code in real time, with physics for hits. Three new body types are finished but not in the game yet. |
| Attributes in the match | `AttributeModel` turns ratings into speed, catching, blocking and tackling, at one point in the code. |
| Offline career | One created player, four leagues of eight teams, a seven-week season, playoffs, promotion, story, abilities and records. |
| Saves | One career file with a backup copy, one resumable game, and small settings. All on the phone. |
| Online | Two phones run the same game together and exchange inputs. No server owns anything. A modified app is trusted today. |
| Statistics and rewards | Full box score per player, a game grade, and career development points. Linemen have no statistics. |
| Screens | Built in code with one shared toolkit. The title screen reloads the scene to start a mode. The app is already locked to landscape. |

## 2. What can be reused

| System | How it is used |
| --- | --- |
| Match engine, tackle timing, contact, blocking | As it is |
| The 26 ratings and position overall | As they are. Cards show the same ratings the engine reads. |
| `TeamInfo` and `RosterSpot` | The way a franchise roster enters a match. In 10 test games, copied rosters played identically to the originals on every tick. |
| Four leagues, their clubs, schedules and playoffs | Same teams and season shape. The rules are written again for a franchise, because today’s code expects a one-player career save. |
| Box score and grade | Source of player XP, with a new team-based grade for linemen |
| Career abilities | Same idea: an ability adds points to a rating |
| Save method | Same write-then-swap with a backup, with one fix: a save from a newer version must never be overwritten |
| 3D player preview, uniforms and body types | Card portraits |
| Interface toolkit, practice drills, tutorial | As they are |
| Guest sign-in, friend codes, Quick Match | Base for Quick Play and Ranked |

## 3. What is missing

- Permanent player ids, a written player catalog and owned copies of players
- A roster larger than 14, with reserves
- Fullback as a position. Tight end exists only in the career, where the player lines up as the second receiver.
- Formations that change who is on the field, and defensive packages that answer them
- XP, levels, skill points, rarity, coins, recruiting, packs and duplicates for a whole roster
- A franchise season, tournaments and championships
- Franchise Power, Competitive Rating, leaderboards and attribute normalization
- Any server that can check a roster or a result
- My Team, player comparison and development screens

## 4. Franchise Mode architecture

Three parts are added to the app, and the engine gets none of them. The compiler enforces the split: the Franchise module cannot reference the engine, and the engine cannot reference the Franchise module.

*Diagram: The franchise and the football engine meet only at the link (Code modules and what each one uses)*

An arrow means: uses. Blue parts are new.\
FranchiseUI: screens · Hub, My Team, compare, develop, recruit · Shows data and sends requests; no rules\
Game: title, match and HUD · Gains one FRANCHISE button and one way to start · a match from a franchise roster\
Franchise: data and rules · Players, lineups, levels, · coins, seasons, trophies · Never sees a live match\
FranchiseMatch: the link · In: checked roster snapshot · Out: score and statistics\
Sim: football engine · Changed only by approved · gameplay work. Never sees · levels, rarity or coins\
Server (Phases 5 and 6, for online play only) · Checks rosters with the same Franchise rules, and settles ranked results · Franchise Mode never needs it

### Rules that keep the parts separate

- **Franchise Mode runs entirely on the phone.** It never waits for sign-in, a server or a connection.
- Every change is a request, such as “swap these two players” or “claim this reward”. The rules accept or refuse it and return the new state.
- A match receives a checked snapshot of the roster at kickoff. Nothing in the franchise changes during a match. Rewards are worked out afterward from the match report.
- Rules never read the clock or roll dice themselves. Time and random seeds are passed in, so results can be tested and repeated.

### The offline loop

1. **Found the franchise:** a tutorial sets the name, city, colors, badge and stadium, builds a very low-rated team, and lets the owner pick an offensive style (Pass Heavy, Balanced or Run Heavy) and a defensive style (Pressure, Zone, Man or Balanced). These styles already exist in the game’s play calling and came out about even in tests.
2. **Play a season:** seven league games, then a semifinal and a final, against AI teams.
3. **Earn:** player XP, coins, and rewards for league finishes and achievements.
4. **Build:** upgrade players with coins, recruit, compare, and set the lineup.
5. **Move up:** Local, Regional, National, then the Pro League championship. A cup tournament runs between seasons.

Opponent strength rises by league, never to match the player. Today’s leagues average about 64, 71, 78 and 80. A very low-rated team needs an easier first league: in tests a 50 team won 3% of its games against a 64, and a 55 team won 20%. The game itself plays normally with both teams at 45 to 55. The Pro League would need stronger teams, around 84 to 88, so a fully developed roster still has a title to fight for.

### Game modes

| Mode | Built from | Needs a connection |
| --- | --- | --- |
| Franchise | New, with the existing leagues and stadiums | No |
| My Career | The existing career, unchanged | No |
| Practice | Existing drills, tutorial and the current game against the computer | No |
| Quick Play | Existing Quick Match and friend codes | Yes |
| Ranked | New server work on top of the existing online play | Yes |
| Tournaments | Offline cups first, online events after Ranked | Offline cups: no |

### Folder structure

```
Assets/_Project/
  Scripts/
    Franchise/           no Unity, no Sim
      Model/             PlayerTemplate, OwnedPlayer, FranchiseState, LineupSet, Wallet
      Rules/             ratings, lineups, levels, rewards, recruiting, packs, season
      Catalog/           loads and checks templates and tuning numbers
      Service/           IFranchiseService, requests, results
    FranchiseMatch/      uses Franchise and Sim; no Unity
      SnapshotToTeam     roster snapshot -> TeamInfo
      MatchReport        finished match -> report
    FranchiseUI/         uses Franchise, FranchiseMatch, Game
      Hub/  MyTeam/  PlayerDetail/  Compare/  LocalFranchiseService
  Resources/Franchise/   players.json, tuning.json, badges
  Tests/EditMode/Franchise/ and Tests/PlayMode/Franchise/
Server/                  roster checks and ranked results (Phases 5 and 6)
Docs/Franchise/          this proposal and later decisions
```

Phases 1 to 4 add no packages. Later phases add Unity Cloud Code and Leaderboards. Sign-in, Cloud Save and multiplayer packages are already in the project.

## 5. Player data and progression

### Four separate kinds of data

```
1. TEMPLATE: ships with the game, same for everyone
PlayerTemplate   Id, First, Last, Side, Position, AlsoPlays[], Archetype, Rarity,
                 BaseRatings{SPD:88,...}, Height, Weight, Body, Skin, Number, AbilityId

2. OWNED PLAYER: this franchise's own version
OwnedPlayer      OwnedId, TemplateId, Level, Xp, SkillPoints, Spent{CTH:3,...}, AcquiredFrom

3. FRANCHISE
FranchiseState   Version, Revision, FranchiseId, Identity, Players[], Lineups,
                 Wallet, Season, Cup, Trophies[], Packs[], RecruitBoard, Ledger[]

4. MATCH DATA: a fixed copy, thrown away afterward
RosterSnapshot   up to 20 x {OwnedId, Name, Number, Position, final ratings,
                 Weight, Body, Skin, Traits}, Lineups, Hash
MatchReport      MatchId, Score, Won, StatLine per OwnedId, Seed, RulesVersion
```

Two people can own the same template and develop it differently. Final ratings are calculated from the template and the owned player and never saved, so a balance change reaches everyone at once.

### Positions and roster

The roster holds 21 players: 15 starters, the tight end last, and 6 reserves. Players belong to offense or defense, never both.

- **Offense positions:** QB, RB, FB, WR, TE, C and G.
- **Defense positions:** DT, OLB, MLB, CB and S.
- **AlsoPlays** lists other jobs on the same side. A fullback may also play tight end, and a linebacker may also rush from the line.
- Playing a second position uses the same ratings, but the overall is recalculated for that job. A pass-rushing linebacker therefore looks weaker in coverage without a hidden penalty.

### Rarity

| Rarity | Typical overall when new | Top level | Typical overall fully developed |
| --- | --- | --- | --- |
| Common | 66 | 15 | 72 |
| Uncommon | 70 | 20 | 78 |
| Rare | 74 | 25 | 84 |
| Elite | 78 | 30 | 89 |

Players vary by about 3 points either way. A fully developed Uncommon matches a new Elite, so development stays worthwhile. All numbers in this section are starting values in one tuning file, not tested with players.

### XP, levels and diminishing returns

- A starter earns about 100 XP a game, with bonuses for grade and winning. Reserves earn half.
- Going from level N to N+1 costs 100 + 25 x (N - 1) XP. A regular starter reaches level 10 in 18 games, level 20 in 62 and level 30 in about 130. A season is seven to nine games.
- A new level makes a player ready to upgrade. The UPGRADE button applies it for coins; prices are still open.
- Each upgrade raises one rating chosen by the archetype and gives one skill point to spend. **In each rating, the first five skill-point upgrades cost 1 point, the next three cost 2 and the last two cost 3.** Ten is the limit.
- Every rating also stays inside its position’s limits, so nobody builds a 95-speed lineman.
- Coins can refund skill points.

### Recruiting, packs and duplicates

| Source | What it gives |
| --- | --- |
| Recruiting board | Three visible players for coins, refreshed after each game week. The main way to build. |
| League finishes and achievements | Specific players, including some found nowhere else |
| Player packs | Earned only, with shown odds and a guaranteed Rare within a fixed number |
| Duplicates | Turned into training XP for any player on the same side of the ball |

The board refreshes by games played, not by real time, so offline play never has to wait. There is no trading, no market and nothing to buy.

### How ratings reach the match

The link hands the engine finished whole numbers from 40 to 99, and `AttributeModel` does the rest as it does today. Three rules protect the owner:

- **Never sell a rating that does nothing.** Receiver cards show release (REL) instead of jumping, which counts only when a person picks the high catch.
- Abilities use effects the engine already has: three working traits (quick release, strong hands, secure ball carrier), or 3 to 5 points on one rating.
- Every rating on a card gets a test that changing it changes games.

### Which positions win games

The computer played both sides at Pro. Each row raises every rating of one group by 8 points over 600 games, accurate to about 2 points either way.

| Position group | Win rate | Average margin |
| --- | --- | --- |
| Receivers | 65% | +3.9 |
| Running back | 65% | +4.3 |
| Linebackers | 59% | +1.7 |
| Cornerbacks | 56% | +1.4 |
| Safety | 55% | +1.2 |
| Offensive line | 50% | 0.0 |
| Defensive line | 50% | -0.2 |
| Quarterback | 50% | -0.5 |

**Better quarterbacks and linemen do not win more games in these tests.** A person at quarterback may see a different result, which has not been measured. The cause should be found before owners can spend points on those positions in Phase 2. Any fix is separate gameplay work with its own approval.

## 6. Formations and lineups

### The idea

The engine keeps its seven spots on each side. A formation decides **who stands in the flexible spots and where they line up**. Four of the seven offensive spots never change: the center, both guards and the quarterback.

| Formation | Flexible spot 1 | Flexible spot 2 | Flexible spot 3 |
| --- | --- | --- | --- |
| Standard | WR | WR | RB |
| I-Formation | WR | FB, ahead of the back | RB |
| Two tight ends | TE | TE | RB |
| Spread | WR | WR | Third WR |

Defensive packages work the same way, with one change from the standard seven:

| Package | Comes out | Comes in |
| --- | --- | --- |
| Extra defensive back | OLB | CB or S |
| Extra linebacker | One DT | LB |
| Heavy pass rush | OLB | Pass rusher |
| Run defense | One CB | LB |

**Six reserves cover all of it:** a fullback, a tight end and a third receiver on offense; a lineman, a linebacker and a defensive back on defense. In the two-tight-end set the fullback can take the second tight end spot, or the owner can carry a second tight end instead of another reserve.

### What cannot be done without simulation changes

| Request | What exists | What the engine needs |
| --- | --- | --- |
| Changing players by formation | One stand-in rule for kick returns | A rule that swaps players between plays |
| Spread with a third receiver | The empty alignment, with the back split wide | The swap, plus plays that use a real third receiver |
| Two tight ends | The tight alignment, with receivers | The swap, tight ends lined up beside the guards, and permission for them to block the front |
| I-Formation and fullback | Nothing | A fullback position, a spot ahead of the back, a lead-blocking job, and new runs, fakes and passes |
| Defensive packages | 13 calls for one group of seven | The swap, plus a choice of package for each call |
| The computer using any of it | It picks plays by down, distance and team style | Rules for picking formations and answering them |

Multiple capabilities within one side of the ball need no engine change beyond the swap.

### Trial result

I added the I-Formation and two-tight-end sets to a throwaway copy of the engine. One team used one power run for all its running calls, over 300 computer-played games per row. The defense had no new answer.

| Running play | Yards per carry | Runs of 10 or more yards |
| --- | --- | --- |
| Today’s running plays | 4.4 | 8% |
| Same power run, today’s tight formation | 5.2 | 15% |
| Same run, I-Formation with fullback | 8.7 | 25% |
| Same run, two tight ends | 8.6 | 32% |

With fullbacks and tight ends also allowed to block the defensive front, both rose to about 9 yards. **Formations alone would break the running game,** so each one ships together with the defense’s answer. Spread and the defensive packages were not tried.

### Rules

- Players change only between plays. An audible may move to another formation only if the same seven people are already on the field.
- The owner sets one lineup for each formation. Standard decides 14 starters; the tight end comes in for his own plays.
- Replays, resumed games and online matches carry all 21 players and the formation of every play.
- Each new formation raises the engine’s rules version, as every gameplay change does today.

## 7. Saves and persistence

- **One franchise file on the phone,** separate from the career file. The previous save stays as a backup.
- It is written after every accepted request and before a match starts.
- A match records its reward once, by match id. Closing the app at the final whistle cannot lose it or pay it twice.
- Saves carry a version and upgrade step by step. A save from a newer app version is left untouched, with a message.
- Leaving a franchise game early keeps it as the resumable game, with the roster it started with.
- **Cloud backup is optional and arrives in Phase 5.** If the phone and cloud copies differ, both are shown with their dates and the owner picks. They are never merged.
- Three save slots, so a family can share a phone.

## Ratings, Ranked and fairness

|  | Franchise Power | Competitive Rating |
| --- | --- | --- |
| Measures | Strength of the roster | Results in ranked games |
| Calculated from | Starters’ average overall (85%) and reserves’ (15%) | Wins and losses against rated opponents |
| Changed by | Development, recruiting, lineup | Ranked games only |
| Starts at | About 67 | 1,000 |
| Stored | In the franchise | On the server |

### What a power gap is worth

Measured over 600 computer-played games per row.

| Power gap | Stronger team wins | Average margin |
| --- | --- | --- |
| 0 | 51% | 0.4 |
| 2 | 61% | 2.5 |
| 4 | 67% | 3.9 |
| 6 | 72% | 5.7 |
| 9 | 83% | 8.6 |
| 12 | 91% | 12.5 |
| 16 | 95% | 15.5 |

The engine stayed stable with both teams anywhere from 58 to 96: scoring stayed between 16 and 18 points a game.

### Attribute normalization

I recommend that Ranked **keeps one third of the power gap** and removes the rest by moving both teams toward the same level. A 12-point gap would play like a 4-point gap, so the stronger roster would win about 67% instead of 91%. Each player keeps their strengths and weaknesses. This share is worked out from the table and needs its own test.

Matchmaking looks for the closest Competitive Rating first, then the closest Franchise Power. Whatever gap remains counts when ratings change, so beating a weaker roster earns less.

### Offline progress and cheating

**Replaced on December 27.** Chris decided that nothing that improves the team is earned offline. The server owns the roster and confirms every change; TEAM_DESIGN_SPEC.md, section 1, has the rule.

An offline save can be edited by its owner. No check on the phone prevents that. The server therefore checks every ranked roster against the same rules: real templates, legal levels, legal upgrades and 20 players. An edited save can at best look like a fully developed legal franchise.

Normalization limits what that is worth, but does not remove it. A maximum roster of about 89 against a new one of 67 would still win roughly three games in four. If that proves too much, the fallback is a ranked roster that the server owns.

### Who decides what online

| Item | Who decides |
| --- | --- |
| Franchise players, coins and seasons | The phone |
| Legal roster and normalized ratings for Ranked | Server |
| Moves during a match | The two phones, as today |
| Ranked result and Competitive Rating | Server. If the phones disagree, it replays the recorded inputs. |
| Leaderboards, ranked rewards, online tournaments | Server |

A full game replays in about 0.2 seconds here, far below [Unity Cloud Code’s 15-second limit](https://docs.unity.com/en-us/cloud-code/modules/reference/limits). Its [free monthly amounts](https://unity.com/products/gaming-services/pricing) include 1 million calls.

## My Team screen

This is a mock-up of the finished screen with fictional players. The portraits are real renders of the three new body types.

![My Team mock-up](my_team_mockup.webp)

- **Seven cards on one landscape screen,** grouped by position, with no scrolling.
- Tabs switch offense and defense, starters and reserves. Formation buttons rearrange the seven.
- Each card shows overall, position, rarity stripes, level, portrait, rating bars and ability. The number of stripes shows rarity, so it works without color.
- Selecting a card offers **Compare, Swap and Upgrade**. Compare puts two players side by side, rating by rating, with the change in Franchise Power.
- Colors stay navy and charcoal, with yellow kept for power, top ratings and the main action.
- Portraits are filmed once from the in-game 3D player in the franchise’s uniform, then stored.

A formation button appears only when that formation is playable. Until the new bodies are in the game, portraits use the current body. The reference screenshot has not arrived, so this follows the written description.

## 8. Roadmap

Every phase ends with something playable, a report and an approval before the next one starts.

| Phase | What you get | Engine changes | Size |
| --- | --- | --- | --- |
| 1A. My Team | 20 fictional players, cards, ratings, starters, reserves, swap, compare, saved on the phone | None | Medium |
| 1B. Play your roster | One offline game with your lineup, identity and player looks | None | Medium |
| 2. Franchise season | Founding tutorial with style choice, an easier first league, leagues, playoffs, XP, coin upgrades, recruiting, duplicates, trophies | None, apart from the quarterback and line question | Large |
| 3. Formations | Spread, then two tight ends, then I-Formation with fullback, each with a defensive answer | Yes, one approval each | Large |
| 4. Cups and packs | Offline tournaments, achievements, earned packs | None | Medium |
| 5. Online foundation | Packet checks, reconnect, full rosters in matches, cloud backup, Quick Play with your roster | Network code only | Large |
| 6. Ranked | Matchmaking, normalization, Competitive Rating, leaderboards, then online tournaments | None | Large |

Fullbacks and tight ends join the recruiting list in Phase 3, so nobody owns a player who cannot take the field. Until then, the six reserves are backups at existing positions.

### Tests in every phase

- **Existing tests stay unedited and give the same results.** On the audited version, Unity passed 270 of 270 edit-mode tests and 31 of 32 play-mode tests. The one failure is the known Venue capture.
- **Engine fingerprint:** computer-played games match the base version exactly in every phase that promises no engine change.
- **Separation test:** the build fails if the Franchise module references the engine, or the reverse.
- **Rule tests** cover lineups, ratings, repeated requests, rewards paid once and save upgrades.
- **Offline test:** a whole season completes with the network off.
- **Economy test:** a simulated owner plays 200 games, to catch runaway coins or stalled progress.
- **Formation tests:** running, passing, sacks and scoring stay inside agreed limits, and each formation is filmed.
- **Screen captures** on small iPhone, large iPhone and iPad sizes.

## 9. Risks and dependencies

| Risk | Effect | Response |
| --- | --- | --- |
| Formations unbalance the running game | Every game becomes the same run | One at a time, each with its defensive answer and measured limits |
| Quarterback and line ratings don’t win games | A rare quarterback card feels worthless | Find the cause before Phase 2 upgrades; fix as separate gameplay work |
| Edited offline saves reach Ranked | Unfair games | Server roster checks, normalization, and a server-owned roster as fallback |
| Phones and server calculate slightly different games | Disputed results cannot be replayed | Test an iPhone against server code in Phase 1B, long before Ranked depends on it |
| Code branches drift apart | Hard merges; `main` is still the December 8 version | Few edits outside the new folders; take in approved gameplay work at each phase start |
| Some Unity project files exist only on the laptop | A cloud build can miss settings | A full Unity check on the laptop in every phase |
| A fictional player matches a real one | Legal exposure | Written catalog and a blocked-name check. Today’s random generator can produce real names, so it is not used. |
| Up to 40 player models instead of 28 | Memory and loading time on older iPhones | Load reserves only when a formation needs them; measure on a real iPhone in 1B |
| The economy is too fast or slow | Owners finish early or give up | One tuning file, simulated seasons, then adjust from play |
| Too much at once | Nothing gets finished | One phase at a time |

**Dependencies:** the new body types need their own approved work to enter the game. Online phases need two real phones, which has never been tested. App Store release and Game Center need a paid Apple developer account.

## 10. Scope and first playable milestone

This is larger than the whole recent blocking, contact and coverage project, which took five milestones. Phases 1A and 1B are each about the size of one of those. Phases 2, 3, 5 and 6 each contain several.

**Recommended first playable milestone: Phase 1A, then 1B.** You open My Team, choose your 14 starters from 20 players, and play one offline game with them. It proves the whole path from card to field before any economy is built on it.

It is accepted when:

- FRANCHISE on the title screen opens My Team, and Back returns.
- All 14 starters and 6 reserves appear in the right groups, with every card complete.
- A reserve can replace a starter only at a position they can play. Compare shows the difference first, and Franchise Power updates at once.
- The lineup survives closing the app, and a damaged save falls back to its backup.
- The match uses exactly the chosen players, with their names, numbers, ratings and looks.
- Box score lines come back to the right players. No XP or coins are paid yet.
- Everything works with the network off, and no file under `Sim` changes.

The work continues on `claude/project-thread-8pwal8`, and nothing is merged without approval.
