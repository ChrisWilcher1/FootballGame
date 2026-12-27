# FootballGame: revised team design specification

Dec 26, 2026. Living version: https://claude.ai/artifact/4obV8DghtVZ35wtTGviCpJ

**Phase 1A, the My Team screen, is approved and written.** It still needs its Unity check. Nothing else has been built.

Ranked uses real teams, matched by online rating and Team Power. The economy follows Chris’s framework of December 26, with the balance Chris approved the same day. The live economy itself is not approved for building yet.

**The numbers are provisional.** They come from the new player ratings build (`ef243ed`), which is built but not yet approved. The computer plays both sides at Pro, 600 games a row, ±2 points. They will be measured again on the approved version.

## 1. Game modes and team identity

The owner has one team: one name, one roster, one coach and one wallet of Coins. It plays offline and online.

**Nothing that improves the team is earned offline (Chris, December 27).** Coins, XP, upgrades, new players and coaches need an internet connection, and a server confirms each one. Without a connection, the owner can still play matches and change the lineup, using the team as the server last confirmed it. Offline results are never paid out later.

| Mode | Team used | Coins | Needs a connection |
| --- | --- | --- | --- |
| Team matches and seasons | Your team | None in the approved balance; nothing at all offline | No |
| Ranked | Your team, at its real strength | Entry fee; the winner takes the payout | Yes |
| Unranked | Your team, with its own rating | 100 for a win, up to 10 paid wins a day | Yes |
| Private matches | Your team | None | Yes |
| Tournaments | Your team | Entry fee and prizes | Online ones |
| Quick Play | Existing league teams | None | Yes |
| My Career | One created player | Its own points | No |
| Practice | League teams or your team | None | No |

- The lineup is saved on the phone. The roster, levels, upgrades, coaches, Coins and XP belong on a server, so an edited save gains nothing. Ranked and Unranked keep separate ratings, and both pay XP and Coins as in the framework.
- Seasons against the computer pay no Coins in the approved balance. Paying for them while connected would need its own simulator run and Chris’s decision.
- Cloud backup stays optional.

**Architecture:** unchanged. The planned `Franchise`, `FranchiseMatch` and `FranchiseUI` modules carry the team. Only the names on screen change to Team and Team Power.

## 2. Tutorial and starter roster

**Correction: a team whose cards average 62 needs an easier first league.** My earlier tests used the game’s internal team strength, which reads about 5 points lower than the cards. An internal 62 shows 67 on its cards. The real starter team was then measured directly:

| Opponent’s card average | Starter team wins | What it is |
| --- | --- | --- |
| 57 | 73% | Below today’s leagues |
| 60 | 56% | Below today’s leagues |
| 64 | 39% | Near the weakest Local team |
| 66 | 22% | Below-average Local team |
| 69 | 14% | Average Local team |

**Solution, for Phase 2:** the first season gets opponents with card averages of about 56 to 64, and today’s Local League follows it. The start stays at 62.

### Tutorial steps

| Step | What happens | Time |
| --- | --- | --- |
| 1. Team identity | Name, colors, badge | 45 s |
| 2. Offensive style | Three choices, each with a short picture of play | 15 s |
| 3. Defensive style | Four choices | 15 s |
| 4. Starting roster | My Team opens with your players and first coach | 20 s |
| 5. Controls | Shortened passing, running and defense lessons | 2 min |
| 6. First upgrade | One free choice, paid with starter Coins | 20 s |
| 7. First team match | One-minute halves against a 54 team | About 3.5 min |
| 8. First reward | Coins and the first season schedule | 15 s |

That is about 7.5 minutes. All times are estimates except the match, which is scaled from computer games. A full match with two-minute halves takes at least 7 minutes alone, so the first one must be shorter. The game already supports shorter halves.

- The existing four lessons stay under Practice. The tutorial reuses their steps for snap, throw, catch, sprint, juke, switch and tackle.
- Closing the app resumes at the same step. The first upgrade and the first reward wait for a connection; the other steps work without one.
- After the first completion, a new team can skip straight from step 4 to step 7. An owner who already finished today’s lessons can skip step 5.
- It works with the network off.

### Starter roster

- 14 starters averaging exactly 62, and 6 reserves around 57.
- Nearly all are Common, with one Uncommon starter who fits the chosen style.
- Players come from the written fictional catalog. Each style draws from its own list, so two owners don’t start with identical teams.

## 3. Starting style effects

A style does two visible things: it shapes the starting roster, and it sets which plays the coach suggests. **Every style starts at the same 62, and none adds a hidden bonus.**

| Style | Stronger at the start | Weaker at the start | Suggested plays |
| --- | --- | --- | --- |
| Pass Heavy | Receivers, quarterback | Running back, line | Deep and short passes |
| Balanced | Even | Even | Even mix |
| Run Heavy | Line, running back, blocking tight end | Receivers, quarterback | Runs and play action |
| Pressure | Defensive line | Corners, safety | More blitzes |
| Coverage | Corners, safety | Defensive line | More zone, with man mixed in |
| Physical | Linebackers, defensive line | Corners, safety | Balanced calls, tighter in short yardage |
| Balanced defense | Even | Even | Even mix |

The owner can change either style between matches, for free. That changes the suggested plays only. The players stay as they are.

### The styles are close to even

I built each style at 62, moving 1 or 2 points between positions, and played it against a balanced 62 team.

| Style | Wins |
| --- | --- |
| Pass Heavy | 49% |
| Run Heavy | 50% |
| Pressure | 44% |
| Coverage | 49% |
| Physical | 48% |

Only Pressure falls short, and its starting roster needs tuning. The target for every style is 47% to 53%. Run Heavy had no tight end in this test, so it must be checked again when tight ends arrive.

## 4. Upgrades, coaches and Cash

### Upgrading a player

1. Playing matches while connected earns XP, even after a loss. XP raises a player’s level.
2. Each level offers two attribute choices that suit his position and role. The owner picks one.
3. **UPGRADE** adds 2 points to that attribute and costs Coins. Higher attributes cost more, from 10 Coins up to 69 to 4,000 at 98.
4. The overall is recalculated with the game’s existing formula for the position.

Upgrades are permanent, with no resets. The screen shows the attribute and overall before and after. An attribute outside the overall formula, such as a receiver’s release, is marked “helps on the field, doesn’t raise overall”.

**Approved balance.** A new owner starts with 1,000 Coins. Every starter earns the full XP: 100 for a win, 60 for a loss. The [economy report](https://claude.ai/artifact/3w6rNtEgyh18RVfWP89572) has the XP levels, cups and test results.

| Attribute now | Price of +2 |
| --- | --- |
| Up to 69 | 10 |
| 70 to 74 | 15 |
| 75 to 79 | 20 |
| 80 to 84 | 50 |
| 85 to 89 | 150 |
| 90 to 94 | 400 |
| 95 to 97 | 1,500 |
| 98 | 4,000 |

| Ranked league | Entry | Winner’s payout |
| --- | --- | --- |
| Rookie | 50 | 250 |
| Bronze | 100 | 500 |
| Silver | 250 | 1,000 |
| Gold | 500 | 1,500 |
| Platinum | 750 | 1,900 |
| Diamond | 1,000 | 2,300 |
| Legend | 1,500 | 3,200 |

Still open: Coins pile up after about 2,000 matches, and rarity limits are not set.

### Coaches

Every team starts with a coach who has no perks. Better coaches are unlocked by playing while connected, one coach leads the team at a time, and changing between matches is free.

| Example coach | Perk | How it is unlocked |
| --- | --- | --- |
| First coach | None | From the start |
| Passing coach | Receivers +3 catching and routes | Win 10 matches |
| Running coach | Running back +3 carrying and tackle breaking | Win the Local League |
| Coverage coach | Corners and safety +3 man and zone coverage | Reach the Regional Circuit |
| Front coach | Defensive line and linebackers +3 tackling and block shedding | Win the Regional Circuit |
| Head coach | One offensive and one defensive perk, +2 each | Win the National Series |

**A +3 perk is a small edge.** Against an equal team, each of the four +3 perks won 53% to 55%. All four at once won 56%.

- **In Ranked, perks count.** The coach is part of Team Power, so a perk also brings slightly stronger opponents.
- Coaches are never sold for Cash.
- Perks add to ratings when the match roster is built, the same way abilities do, so they need no engine change. They stay within each position’s limits.
- A coach also brings favorite plays, which appear among the suggested ones. That uses the existing play calling.
- Perks that change play itself, such as faster reactions or an extra timeout, would need engine work. I left them out.
- The career’s coaches are story characters with a trust score and no perks. They stay as they are and are not shared with your team.

### Cash

**Cash is the premium currency, and it buys cosmetics only.** It replaces Gold. It never buys Coins, XP, players, coaches, attributes or any competitive advantage.

- A purchase needs a connection, and the Cash balance lives on a server. A balance in an offline save could be edited.
- Cash arrives after the online foundation.
- Apple requires that bought currency never expires, and that odds are shown for paid random items ([guideline 3.1.1](https://developer.apple.com/app-store/review/guidelines/)). This plan sells no random items. Selling anything needs a paid Apple developer account.

## 5. Progression pacing

These are Chris’s targets. The approved balance was tuned toward them in the economy simulator.

| Matches played | Target team overall |
| --- | --- |
| Start | 62 |
| 50 | 71 |
| 100 | 76 |
| 150 | 81 |
| 250 | 85 |
| 500 | 90 |
| 1,000 | 94 |

Reaching 99 should be possible but exceptional. The first upgrade still comes during the tutorial, and the first Rare recruit within the first few matches.

## 6. Ranked matchmaking

**Ranked uses your real team, upgrades and coach included. Fairness comes from pairing similar online ratings first, then the closest Team Power.** This follows your latest direction and replaces the shared baseline.

### Finding an opponent

| Time waiting | Online rating within | Team Power within | Stronger team wins about |
| --- | --- | --- | --- |
| 0 to 15 s | 100 | 2 | 61% at most |
| 15 to 30 s | 200 | 3 | 66% at most |
| 30 to 60 s | 300 | 4 | 71% at most |
| After 60 s | Ask the player: keep waiting, accept a wider match, or play Quick Play |  |  |

The percentages assume two equally good players; the middle one is read between measured gaps. A 6-point gap already means 83% on the new ratings build, so the search never goes that wide without asking. The times and limits are starting values.

- Both players see both ratings and both Team Powers before kickoff.
- **A mismatch pays by difficulty.** The rating change counts the Team Power gap, so a stronger team gains little for winning, and a weaker team loses little for losing.
- A new team starts at a rating of 1,000 and plays five placement matches with larger rating changes.
- With few players online, waits will be long. The game never hides a computer opponent behind a player’s name.

### Team Power has to tell the truth

Two teams with the same average overall are not always even. In my tests, a 78 team that moved strength from quarterback, lines and safety into receivers, backs, linebackers and corners won 62% to 74% against a plain 78 team.

**Solution:** Team Power weighs each position by how much it helps win, instead of taking a plain average. Every position now helps:

| Position group raised by 8 | Wins | Points a game |
| --- | --- | --- |
| Receivers | 69% | +4.8 |
| Running back | 68% | +4.4 |
| Defensive line | 58% | +1.3 |
| Cornerbacks | 57% | +1.5 |
| Linebackers | 56% | +1.2 |
| Offensive line | 56% | +1.0 |
| Safety | 56% | +1.5 |
| Quarterback | 56% | +1.3 |

Weights taken from this table predicted margins of 3.4 and 6.7 points for the two lopsided teams above. They won by 3.2 and 6.3, so the method works. Receivers and running backs are still worth about three times as much as anyone else, so their upgrades add the most Team Power.

### Edited saves

Real ratings count again, so an offline save edited by its owner matters more than it would with a baseline.

- The server calculates Team Power from the roster itself, so an edited strong team meets other strong teams.
- It refuses players, levels, upgrades or coaches that the rules don’t allow.
- It compares each team with its last ranked visit and flags growth that no amount of play could explain.
- The team used online is the one kept on the server, so a save edited on the phone never reaches an online match.

**Friend games** (Private Matches) use league teams or real teams. They pay no Coins and change no rating.

## 7. Formations and player eligibility

Seven players stay on the field. The center, two guards, quarterback and running back stay the same, and two flexible spots change:

| Personnel | Spot X | Spot Z | Built from today’s | Best use |
| --- | --- | --- | --- | --- |
| 2 WR, 0 TE | WR | WR | Shotgun, twins, pistol | Passing |
| 1 WR, 1 TE | WR | TE | Pistol and tight, joined | Balanced |
| 0 WR, 2 TE | TE | TE | Tight | Running |

**The I-Formation stays in, as you confirmed.** It uses one receiver at spot X and a fullback at spot Z, lined up ahead of the running back. It comes after the tight end sets, because it also needs a lead-blocking job and new plays.

All of this is gameplay work. Today the engine cannot swap players between plays or let a tight end or fullback block the front.

**Two tight ends need a defensive answer first.** In an earlier trial, the same power run gained 5.2 yards a carry with receivers and 8.6 with two tight ends. Each personnel group ships together with a defensive call that stops it, and gets its own approval.

### Specializations

A specialization is a label and a set of favored ratings on the player’s card. It is not a hidden bonus.

| Position | Specializations | Ratings that show it |
| --- | --- | --- |
| Tight end | Receiving, Blocking | Catching and routes, or run block and strength |
| Receiver | Deep threat, Route runner, Blocking | Speed, routes, or strength and run block |
| Defensive line and linebacker | Pass rusher, Run stopper | Pass rush, or block shedding and tackling |
| Cornerback and safety | Coverage, Physical | Man and zone coverage, or tackling |

### Eligibility and familiarity

| Familiarity | Example | Effect |
| --- | --- | --- |
| Natural | Tight end at tight end | Plays at his full ratings |
| Trained | Blocking receiver at tight end | Same ratings, with the overall recalculated for the new job |
| Not eligible | Guard at receiver | The lineup refuses it |

- The overall drops by itself when a player does a job his ratings don’t suit. No second penalty is needed.
- Playing 10 matches at an eligible second position while connected makes a player Trained there. Until then he plays with 3 fewer awareness points.
- Players never cross between offense and defense.
- The owner sets one lineup per personnel group. The 2 WR lineup counts for Team Power until the other sets arrive. After that, the strongest lineup counts, so nobody can hide a strong set from matchmaking.
- Six reserves cover it: two tight ends, one fullback, one defensive lineman, one linebacker and one defensive back. Your team has no injuries, so backups at quarterback and guard are optional.

The three-receiver Spread from the earlier brief is not in the new direction. It stays on the list as the last set to build.

## 8. Keeping the existing career

- The career keeps its save file, story, seasons, abilities and ratings. Your team never writes to that file.
- It appears on the title screen as **MY CAREER**, beside **MY TEAM**.
- All existing career tests stay unedited and must still pass.
- Later, a career achievement such as a championship can unlock a team cosmetic: a badge, uniform trim or stadium banner. The career records the achievement as it does today, and the team side only looks at it. Nothing with ratings, Coins, coaches or players ever crosses over.

Your team plays in the same four leagues against the same opponents, but keeps its own standings and results. An owner can win the Local League in both modes.

## 9. Conflicts with the current game

Every solution fits the existing architecture. The last column says when the match engine must change, and each of those changes needs its own approval.

| Conflict | Solution | Engine change |
| --- | --- | --- |
| Quarterback upgrades didn’t help win games | Fixed in the player ratings build: 8 points better now wins 56%. Upgrades go on sale only after that build is approved. | Yes |
| Line ratings mattered little | Fixed in the same build: 56% for the offensive line, 58% for the defensive line. Tackle timing and contact were not touched. | Yes |
| Tight end has no overall formula in the team code. A tight end would be rated as a safety. | Add a tight end row, using ratings the career already lists for the position | One shared table |
| Fullback is not a position | Add it at the end of the position list, so old saves still read correctly | One shared table |
| The team code and the career calculate overall separately | Your team uses the team code’s formula. No third one is written, and the career keeps its own. | No |
| Receiver overall counts jumping, which matters only when a person picks the high catch | Keep the formula, and label jumping “high catches” | No |
| Coverage and Physical are not styles in the play calling, which knows Balanced, Pressure, Zone and Man | Coverage uses Zone at first; Physical uses Balanced calls with physical players. Add proper versions later. | Later, small |
| No one can be swapped during a match, and exactly seven play each side | Swap between plays by personnel group | Yes, Phase 3 |
| Phones trust each other’s rosters | A server checks the roster, calculates Team Power and checks the result (section 6) | Network code |
| No server, shop or paid Apple account exists | Cash waits until after the online foundation | No |

### Order of work

The phases stay the same, with two additions:

1. **1A:** My Team, with the UPGRADE button shown but not active.
2. **1B:** one offline match with your roster.
3. **New step:** the player ratings build, already made in separate work, is approved and taken in.
4. **New step:** a team account on a server, moved up from the online foundation. Coins, upgrades, recruiting and coach unlocks in phase 2 depend on it. The tutorial, styles and season schedule don’t.
5. **2:** tutorial, styles, Coins, upgrades, recruiting, coaches and the team season.
6. **3:** one tight end, two tight ends, I-Formation, then Spread.
7. **4 to 6:** cups, the online foundation, Cash, Ranked and Unranked.
