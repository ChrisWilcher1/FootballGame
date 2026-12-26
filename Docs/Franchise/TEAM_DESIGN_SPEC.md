# FootballGame: revised team design specification

Dec 26, 2026. Living version: https://claude.ai/artifact/4obV8DghtVZ35wtTGviCpJ

**The new direction fits the existing architecture, and nothing has been built.** A 62 team can compete in today’s Local League. Ranked can use real teams, matched by online rating and Team Power. The biggest obstacle is in the current game: better quarterbacks and most linemen don’t win more computer games yet, so those upgrades would not be worth buying.

Tests use code version `6518b0b`, with the computer playing both sides at Pro.

### Decisions for Chris

1. **Quarterbacks and linemen:** may I plan the fix as its own gameplay step, before upgrades go on sale? I recommend yes.
2. **Gold:** cosmetics and convenience only, so it never affects Ranked? I recommend yes. The alternative is a 10% Coin boost.

## 1. Game modes and team identity

The owner has one team: one name, one roster, one coach and one wallet of Coins. It plays offline and online.

| Mode | Team used | Pays Coins | Needs a connection |
| --- | --- | --- | --- |
| Team matches and seasons | Your team | Yes | No |
| Ranked | Your team, at its real strength | No. Pays rating, badges and uniforms. | Yes |
| Friend games | League teams, or your real teams | No | Yes |
| Quick Play | Existing league teams | No | Yes |
| My Career | One created player | Its own points | No |
| Practice | League teams or your team | No | No |

- The team is saved on the phone. Going online sends a checked copy of the roster for that match. Online games change only the rating and cosmetics.
- Quick Play can start paying Coins once a server checks its results.
- Cloud backup stays optional.

**Architecture:** unchanged. The planned `Franchise`, `FranchiseMatch` and `FranchiseUI` modules carry the team. Only the names on screen change to Team and Team Power.

## 2. Tutorial and starter roster

**A 62 team works in today’s Local League, so no easier league is needed.** That league averages 64, and its teams range from 59 to 69.

| Opponent | 62 team wins | What it is |
| --- | --- | --- |
| 54 | 82% | Tutorial opponent |
| 58 | 69% | Near the weakest Local team |
| 61 | 54% |  |
| 64 | 46% | Average Local team |
| 67 | 26% | Strong Local team |
| 71 | 17% | Average Regional team |

These are 600 computer games each, ±2 points. A good player will win more.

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
- Closing the app resumes at the same step.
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

### The styles are not even yet

I built each style at 62 and played it against a balanced 62 team, 600 computer games each (±2 points).

| Style | Strong shape, 2 to 4 points | Mild shape, 1 to 2 points |
| --- | --- | --- |
| Pass Heavy | 57% | 57% |
| Run Heavy | 49% | 44% |
| Pressure | 40% | 46% |
| Coverage | 54% | 52% |
| Physical | 45% | 49% |

Pressure and Run Heavy suffer because they pay for linemen, whose ratings change little in today’s game. Run Heavy also had no tight end in this test.

**Solution:** start with the mild shape, fix the value of quarterbacks and linemen first, then tune each roster until every style wins 47% to 53%.

## 4. Upgrade economy, coaches and Gold

### Upgrading a player

1. Playing matches gives a player XP and levels.
2. Each level opens two upgrades. A new player has four open.
3. The owner picks an attribute and presses **UPGRADE**. It costs Coins and adds 2 points to that attribute.
4. The overall is recalculated with the game’s existing formula for the position. One upgrade is worth about 0.4 overall.

The screen shows the attribute and overall before and after. Attributes outside the overall formula, such as a receiver’s release, are marked “helps on the field, doesn’t raise overall”. Skill points from the first proposal are gone, because Coins now do that job.

### Provisional prices and rewards

| Item | Coins |
| --- | --- |
| Win / loss, Local League | 200 / 120 |
| Season finished | 500 |
| Regional, National, Pro League | 1.3, 1.6 and 2 times those rewards |
| An upgrade | 20, plus 3 for each upgrade that player already has |
| Recruit an Uncommon / Rare / Elite | 300 / 800 / 2,000 |

| Rarity | Starts near | Top level | Ends near |
| --- | --- | --- | --- |
| Common | 62 | 12 | 72 |
| Uncommon | 66 | 15 | 79 |
| Rare | 70 | 18 | 85 |
| Elite | 74 | 20 | 90 |

### Coaches

Every team starts with a coach who has no perks. Better coaches are unlocked by playing, one coach leads the team at a time, and changing between matches is free.

| Example coach | Perk | How it is unlocked |
| --- | --- | --- |
| First coach | None | From the start |
| Passing coach | Receivers +3 catching and routes | Win 10 matches |
| Running coach | Running back +3 carrying and tackle breaking | Win the Local League |
| Coverage coach | Corners and safety +3 man and zone coverage | Reach the Regional Circuit |
| Front coach | Defensive line and linebackers +3 tackling and block shedding | Win the Regional Circuit |
| Head coach | One offensive and one defensive perk, +2 each | Win the National Series |

**A +3 perk is a small edge.** Against an equal team, the passing and running perks won 54% of 600 computer games, and the two defensive perks 50% to 51% (±2 points).

- **In Ranked, perks count.** The coach is part of Team Power, so a perk also brings slightly stronger opponents.
- Coaches are never sold for Gold.
- Perks add to ratings when the match roster is built, the same way abilities do, so they need no engine change. They stay within each position’s limits.
- A coach also brings favorite plays, which appear among the suggested ones. That uses the existing play calling.
- Perks that change play itself, such as faster reactions or an extra timeout, would need engine work. I left them out.
- The career’s coaches are story characters with a trust score and no perks. They stay as they are and are not shared with your team.

### Gold

**Ranked now uses real team strength, so anything that makes a team grow faster is an advantage in Ranked. To keep your rule, Gold can speed up only things that don’t affect strength.**

| Gold can buy | Gold can never buy |
| --- | --- |
| Uniforms, badges, stadium and celebration cosmetics | Coins, or faster Coins |
| Faster progress on a cosmetic reward track | Players, packs, recruits or coaches |
| Extra team save slots | XP, levels, upgrades or a higher limit |

The alternative is a small Coin boost. In the simulation, 10% more Coins puts an owner 0.6 points ahead after 50 matches and 1.4 after 100. Matching by Team Power would hide most of that, but it still breaks the rule as you wrote it, so I don’t recommend it.

- Upgrades have no waiting timers, so there is no wait to sell.
- A purchase needs a connection, and the Gold balance lives on a server. A balance in an offline save could be edited.
- Gold arrives after the online foundation. Everything before it is earned only.
- Apple requires that bought currency never expires, and that odds are shown for paid random items ([guideline 3.1.1](https://developer.apple.com/app-store/review/guidelines/)). This plan sells no random items. Selling anything needs a paid Apple developer account.

## 5. Progression pacing

**A 62 team reaches about 67 in the first week and 77 after 100 matches.** I ran the prices above through 300 simulated owners who play as well as the computer. A week is assumed to be 21 matches, three a day.

| Matches played | Average overall | What happens |
| --- | --- | --- |
| Tutorial | 62 | First upgrade |
| 3 | 63.5 | A free Rare recruit, about 70 overall |
| 8 | 64.6 | First season ends; level with the Local League |
| 21, one week | 66.6 | Third season under way |
| 50 | 71.4 | Level with the Regional Circuit |
| 100 | 77.0 | Close to the National Series |
| 150 | 83.1 | Ready for the Pro League |

- The first match pays for several early upgrades. After that an owner makes about two or three a match.
- The first Rare arrives after match 3, win or lose, at the position where the team is weakest.
- Growth slows because each upgrade on the same player costs more, and rarity sets a top level.
- The simulation covers Coins and results only, without coaches. It does not know whether this feels fun, so every number stays in one tuning file until people have played it.

## 6. Ranked matchmaking

**Ranked uses your real team, upgrades and coach included. Fairness comes from pairing similar online ratings first, then the closest Team Power.** This follows your latest direction and replaces the shared baseline.

### Finding an opponent

| Time waiting | Online rating within | Team Power within | Stronger team wins about |
| --- | --- | --- | --- |
| 0 to 15 s | 100 | 2 | 61% at most |
| 15 to 30 s | 200 | 4 | 67% at most |
| 30 to 60 s | 300 | 6 | 72% at most |
| After 60 s | Ask the player: keep waiting, accept a wider match, or play Quick Play |  |  |

The percentages come from equal computer opponents. The times and limits are starting values.

- Both players see both ratings and both Team Powers before kickoff.
- **A mismatch pays by difficulty.** The rating change counts the Team Power gap, so a stronger team gains little for winning, and a weaker team loses little for losing.
- A new team starts at a rating of 1,000 and plays five placement matches with larger rating changes.
- With few players online, waits will be long. The game never hides a computer opponent behind a player’s name.

### Team Power has to tell the truth

Two teams with the same average overall are not always even. In my tests, a 78 team that moved strength from quarterback, lines and safety into receivers, backs, linebackers and corners won 71% to 81% against a plain 78 team.

**Solution:** Team Power weighs each position by how much it helps win, instead of taking a plain average. Weights taken from my position tests predicted a 5.4-point margin for the milder of those teams, and it won by 5.4. They overestimated the extreme one: 10.8 points predicted, 8.2 measured. The weights must be measured again after the quarterback and line work.

### Edited saves

Real ratings count again, so an offline save edited by its owner matters more than it would with a baseline.

- The server calculates Team Power from the roster itself, so an edited strong team meets other strong teams.
- It refuses players, levels, upgrades or coaches that the rules don’t allow.
- It compares each team with its last ranked visit and flags growth that no amount of play could explain.
- If this isn’t enough, the fallback is a ranked team kept on the server.

**Friend games** use league teams or real teams, with no rating at stake.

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
- Playing 10 matches at an eligible second position makes a player Trained there. Until then he plays with 3 fewer awareness points.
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
| Quarterback upgrades don’t help. With the quarterback raised 16 points, a team won 44% of 1,200 computer games. | Find the cause and fix it before quarterback upgrades are sold | Yes |
| Line ratings matter little. A defensive line 16 points better wins 57%; an offensive line 16 better wins 50%, and one 20 worse wins 42%. | Same work, without touching tackle timing or contact | Yes |
| Tight end has no overall formula in the team code. A tight end would be rated as a safety. | Add a tight end row, using ratings the career already lists for the position | One shared table |
| Fullback is not a position | Add it at the end of the position list, so old saves still read correctly | One shared table |
| The team code and the career calculate overall separately | Your team uses the team code’s formula. No third one is written, and the career keeps its own. | No |
| Receiver overall counts jumping, which matters only when a person picks the high catch | Keep the formula, and label jumping “high catches” | No |
| Coverage and Physical are not styles in the play calling, which knows Balanced, Pressure, Zone and Man | Coverage uses Zone at first; Physical uses Balanced calls with physical players. Add proper versions later. | Later, small |
| No one can be swapped during a match, and exactly seven play each side | Swap between plays by personnel group | Yes, Phase 3 |
| Phones trust each other’s rosters | A server checks the roster, calculates Team Power and checks the result (section 6) | Network code |
| No server, shop or paid Apple account exists | Gold waits until after the online foundation | No |

Better quarterbacks losing is a computer-game result. It has not been measured with a person playing quarterback.

### Order of work

The phases stay the same, with one addition:

1. **1A:** My Team, with the UPGRADE button shown but not active.
2. **1B:** one offline match with your roster.
3. **New step:** make quarterback and line ratings count, as separate gameplay work.
4. **2:** tutorial, styles, Coins, upgrades, recruiting, coaches and the team season.
5. **3:** one tight end, two tight ends, I-Formation, then Spread.
6. **4 to 6:** cups, the online foundation, Gold and Ranked.
