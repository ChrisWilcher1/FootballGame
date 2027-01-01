<!-- Copy of https://claude.ai/artifact/Xg17hQekeeotbKN3KnWpMi (design approved December 27; later steps may go on since January 1, 2027). The living version wins. -->
# Master design specification

Dec 27, 2026

My Team becomes a collection game built on real attributes: earn Coins by playing, raise the ratings you choose, collect 128 players, and turn copies into better ones. This follows the design brief of December 27 and the override and names that came after it. The design was approved on December 27 with every recommendation below. Since January 1 the later steps may go on without asking about each one.

## 1. Conflicts and decisions

**The biggest one is in the ratings: today’s overall can’t be trusted once people choose their own upgrades.** I gave every starter the same 10 upgrades in four different ways and played 800 computer games each. All four teams read 66 overall.

| How the 10 upgrades were spent | Team overall | Wins against the starting team |
| --- | --- | --- |
| Lowest rating first | 66 | 58% |
| Spread evenly | 66 | 60% |
| Main specialty first | 66 | 58% |
| Speed first | 66 | 74% |

With 30 upgrades each, all-round players won 69% and specialists won 92.5%, both at 75 overall. Two teams with the same Team OVR could therefore be far apart, and Ranked would pair them as equals. **New position weights fix this.** They are measured and listed under Attributes and overall. With them, buying speed first wins 48% against an even build at the same overall. They must come before upgrades go live.

### Conflicts with earlier decisions

| Subject | Earlier decision | New direction | How this specification handles it |
| --- | --- | --- | --- |
| Currencies | Coins, XP and Cash for cosmetics | Coins, Skill Points, Fragments, Gold, XP, if each is needed | Two balances to earn: Coins and Fragments. One paid currency, called Cash. Skill Points and XP belong to a player and are not money. |
| Premium currency | Cosmetics only | Gold must give no competitive advantage | Cash buys looks only. The economy section shows what paid speed-ups would do. |
| Upgrades | Pick one of two ratings at each level | Attribute-specific upgrades and specialization | Free choice of any rating below its ceiling |
| Resets | None | Permanent for now | Permanent. No reset is designed in. |
| Duplicates and packs | Not in the approved economy; no paid random items | Duplicate collection wanted, with clear odds | Packs are earned or bought with Coins, never with Cash. Odds are always shown. |
| Team strength | Team Power: starters’ overalls weighed by position | Team OVR: real attributes, position overall and lineup | Same formula and new name, once the new overall weights are in |
| Ranked | Real teams, not equalized | The same | No conflict |
| Online team | Nothing for it is earned offline (December 27) | Not mentioned | Still stands. Offline matches are playable but pay nothing. |
| Coaches with perks | Approved | Not mentioned | Kept, opening at Team Level 4 |
| Three-receiver Spread | Last on the list | Not mentioned | Still last |
| Order of work | First season being built | Specification first | First season is finished on its own branch and paused |

### Conflicts with the game as it is

| Conflict | Why it matters | Needs |
| --- | --- | --- |
| Every key rating counts the same in the overall | Speed is the hidden best buy | New weights in one shared table |
| 18 of 74 tested ratings do little or nothing | An upgrade could buy nothing | Each gets a job, or stays off the upgrade screen |
| Tight ends are scored with the safety formula, and none plays on the field | Tight end cards can’t be honest | A tight end row, then the formation work |
| Blocks, pressures, broken tackles, jukes, contested catches and scrambles are not counted | Linemen could never earn mastery | Counters that only watch the play |
| There is no server | Online earning needs one | A team account service before Coins exist |
| Some of the brief’s extra attributes (elusiveness, footwork, press, pursuit) already exist under other names | Adding them would create duplicates | Add only the five that are new: short, medium and deep accuracy, Throw on the Run, Catch in Traffic |
| The approved upgrade prices and XP were tuned to today’s overall | With the new weights, teams grow too fast early and too slowly late | New prices and XP, listed under Raising a player |

### Confirmed

- One My Team, separate from My Career. Quick Play keeps the league teams.
- Team OVR and Competitive Rating are two separate numbers.
- Upgrades are permanent and change single attributes.
- Ranked uses real attributes, and pairing looks at both numbers.
- Copies of a player always have a use and are never required.
- The Night and steel look with poster energy, in landscape.

### Approved on December 27, as recommended

|  | Decision | Recommendation |
| --- | --- | --- |
| 1 | New overall weights | Yes, first. Card numbers will move; play does not change. |
| 2 | Free choice of attribute instead of two options | Yes, after the weights |
| 3 | Packs, or only daily offers and Fragments | Keep packs. They make copies happen and are what the odds rules cover. One purchase a day, odds shown, never for paid currency. |
| 4 | What the paid currency buys | Looks only |
| 5 | What the paid currency is called | Cash. Gold stays the name of a Ranked league and a mastery badge. |
| 6 | Unlock pace, with Ranked at about match 11 | Yes. By then a new owner has upgraded, recruited and seen a first copy. |
| 7 | Reserves count for nothing in Team OVR and show as Depth | Yes |
| 8 | Counters for blocks, pressures, moves and scrambles | Yes. They record play and never affect it. |
| 9 | 128 players at launch, 40 places on a team | Yes |
| 10 | Two ability slots per player | Yes |
| 11 | Coaches stay | Yes |
| 12 | Tight end and fullback formations | One approval each, as agreed before |
| 13 | One-line fix for the few badly timed tackle presses that still pay off | Already approved December 27. Nothing left to decide here. |
| 14 | New upgrade prices and XP in place of those approved December 26 | Yes. They bring growth back to your targets once decision 1 is made. |
| 15 | Five attributes split off or added | Yes. Each starts at the value that decides the play today. |
| 16 | Giving the quiet ratings a job, which changes play | Yes in principle, one at a time, each measured and played before the next |
| 17 | Small blocking and contact changes, so line awareness, footwork and tackle power count | Not now. Blocking and contact stay as they are until tackle timing has been played and approved. |

## 2. The game and its modes

It stays an arcade seven-a-side football game. Cards decide who plays; the match is won by timing, position and choices.

| Mode | Who plays | What it pays | Connection |
| --- | --- | --- | --- |
| Quick Play | League teams | Nothing | No |
| My Career | One created player, own save | Its own points | No |
| Practice | League teams or My Team | Nothing | No |
| My Team season | My Team against clubs | Standings and statistics only | No |
| Casual | My Team | 100 Coins a win (10 paid wins a day), XP, goals, mastery | Yes |
| Ranked | My Team | Entry fee and payout, XP, goals, mastery, Competitive Rating | Yes |
| Cups | My Team | Entry fee and prizes, XP | Yes |
| Events | My Team, special rules | Fixed rewards | Yes |
| Friend match | Either | Nothing | Yes |

Everything borrowed has one job:

- **Madden Ultimate Team:** positions, archetypes, abilities.
- **Clash Royale:** rarity, collection, copies with a use.
- **Brawl Stars:** a clear upgrade path for each player.
- **MLB The Show:** mastery earned by using the player.

## 3. Players, rarity and copies

**Rarity decides how high a player’s weaker ratings can go. It does not decide his specialty.** Every archetype has two specialty ratings that can reach 99 at any rarity, so a Common route runner can run routes with an Elite.

| Rarity | Players at launch | Starts at | Ceiling of other ratings | Best possible overall, average |
| --- | --- | --- | --- | --- |
| Common | 48 | 62 | 88 | 92 |
| Uncommon | 40 | 63 | 91 | 93 |
| Rare | 22 | 64 | 95 | 95 |
| Elite | 10 | 65 | 99 | 97 |

Position speed limits always apply. An Elite receiver or corner can reach 99, while an Elite defensive lineman stops near 90 because speed and acceleration carry more than half of that overall.

### Ways to get a player

| Way | What you get | Where it comes from |
| --- | --- | --- |
| Recruit Pack | Two players: 70% Common, 23% Uncommon, 6% Rare, 1% Elite each | Every second day of finished goals, reaching a new league, or 750 Coins (one a day) |
| First pack | Two players, one of them Uncommon or better | Team Level 2 |
| Scout Pick | Three players shown, keep one; the first is always Rare or better (1% Elite) | A finished week of goals |
| Exchange | See below | Fragments |
| Daily offer | A named player at a fixed price: Common 400, Uncommon 1,000, Rare 3,000. No Elites. | Coins; shares the one purchase a day with the Recruit Pack |

- The book holds 52 Common, 41 Uncommon, 24 Rare and 11 Elite players. Each side’s starting list has three Uncommon players among its ten.
- A full position (or a full team of 40) makes a new player wait until somebody is released.
- The odds sit on the pack before it is opened. Cash never buys a pack or a player.
- A new player joins two levels behind your best player, with his Skill Points waiting. A good recruit is usable at once and costs only Coins to raise.
- What was spent on the player he replaces stays with that player. Nobody has to be thrown away.

### Copies

**A copy turns into Fragments. Four copies of one rarity buy a choice of three players from the next rarity.**

| Rarity | One copy gives | Choice of three of this rarity | One named player |
| --- | --- | --- | --- |
| Common | 10 | - | 15 |
| Uncommon | 30 | 40 | 60 |
| Rare | 90 | 120 | 180 |
| Elite | 270 | 360 | 540 |

- 60 Fragments can instead buy one extra Skill Point for a player, at most three times each.
- Releasing a player you own gives the same as a copy. A starter can’t be released, and the game asks before anybody goes. A team never drops below 20 players.
- An owner who never uses a single copy still follows the growth targets: about 3 points lower after 1,000 matches in the first model run.

### The collection book

It shows all 128 players, owned or in silhouette, by position and rarity. A player stays in the book after he is released. Reaching 25, 35, 50, 70 and 100 different players pays 250, 500, 1,000, 2,000 and 4,000 Coins.

### Places on the team

My Team holds 40 players. When it is full, a new player waits until there is room.

| QB | RB and FB | WR | TE | C and G | DT | LB | CB | S |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 3 | 5 | 6 | 4 | 7 | 5 | 5 | 5 | 3 |

These are the most of each. They add up to 43, so an owner chooses where to be deep. The match roster is 21: 15 starters, with the tight end as the fifteenth, and 6 reserves.

## 4. Raising a player

1. Every starter earns XP in each online match: 100 for a win, 60 for a loss.
2. XP raises his level. Each level gives him one Skill Point.
3. The owner picks any rating below its ceiling. One Skill Point and some Coins add 2.
4. The screen shows the rating, his overall and Team OVR before and after, then asks to confirm.
5. His overall is worked out again by the position formula. No upgrade ever adds overall directly.

| Rating now | Approved December 26, Coins for +2 | Proposed with the new overall |
| --- | --- | --- |
| Up to 69 | 10 | 15 |
| 70 to 74 | 15 | 25 |
| 75 to 79 | 20 | 35 |
| 80 to 84 | 50 | 60 |
| 85 to 89 | 150 | 80 |
| 90 to 94 | 400 | 110 |
| 95 to 97 | 1,500 | 250 |
| 98 | 4,000 | 800 |

**The approved prices were tuned to today’s overall.** With the new one, teams would run about 3 points ahead at match 50 and 4 behind the target at match 1,000. The proposed prices and XP put that right. Taking one rating from 62 to 98 costs 18 Skill Points and 1,125 Coins.

Prices follow the rating, not the overall gained. I tried the second as well: it slowed every kind of owner and wasn’t needed once the weights were right.

| Player level | XP for each level, approved | Proposed | Reached after about |
| --- | --- | --- | --- |
| 1 to 20 | 215 | 290 | 60 matches |
| 21 to 32 | 400 | 460 | 115 |
| 33 to 44 | 370 | 360 | 175 |
| 45 to 53 | 960 | 700 | 240 |
| 54 to 64 | 1,950 | 1,200 | 410 |
| 65 to 76 | 4,500 | 2,300 | 800 |

**A regular owner makes about five upgrades a match in the first 50 matches.** That is still a lot of tapping. The upgrade screen therefore needs a “suggested upgrades” button that shows the whole list first, follows each player’s archetype and asks once.

### As built on January 1, 2027

- Prices, XP and ceilings are the proposed ones above. A new owner, and every team that exists already, gets 1,000 Coins and one free upgrade.
- Only the server changes Coins, XP, levels and ratings. The phone shows what an upgrade would do, and its team changes when the answer arrives. Without a connection nothing is bought.
- Routes, high catches, vision, a passer's and a lineman's awareness and a defender's catching are not for sale, because they change next to nothing in a match today.
- **Online My Team matches pay.** A win brings 100 Coins and 100 XP for each starter, a loss or a tie 60 XP. Ten wins a day pay Coins, and three matches a day against the same opponent count. Leaving is a loss without XP. A lost connection counts for nobody.
- Both phones report each match, and it counts when the two reports agree and each side had the team it showed.
- **Growth is slower until Ranked exists.** With goals, mastery and packs as built, a regular owner reaches 70.5 at 50 matches, 75.0 at 100, 78.0 at 150, 81.8 at 250, 85.4 at 500 and 88.4 at 1,000. The table in section 6 also has Ranked income. Measure again with step 10.
- Suggested upgrades cover the starters only, so reserves don’t use up the Coins.

### Archetypes

An archetype sets the two specialty ratings, the starting shape and the suggested upgrades. It never forbids another rating.

| Position | Archetypes |
| --- | --- |
| QB | Pocket Passer, Dual Threat, Field General |
| RB | Elusive, Power, Receiving |
| WR | Deep Threat, Route Technician, Possession |
| TE | Receiving, Balanced, Blocking |
| C and G | Pass Protector, Run Blocker, Balanced |
| DT | Speed Rusher, Power Rusher, Run Stopper |
| LB | Coverage, Pass Rush, Run Stopper |
| CB | Man, Zone, Press |
| S | Ball Hawk, Coverage, Physical |

The 70 fictional players already written keep their people and ratings. Their archetype names change to these.

### Abilities and traits

- **Two ability slots:** the first opens at player level 10 (about match 28), the second at level 25 (about match 80).
- **The list is the career’s own.** It has three abilities for each position, each opening when a rating reaches 80, 86 or 92. Glue Hands, for example, needs 86 catching and adds 5 to catching.
- Abilities add 3 to 5 points to one or two ratings, never past 99, and count in Team OVR. There is no hidden bonus.
- An ability can be swapped between matches for free. Abilities are never sold.
- **Four traits work in the match today:** Quick Release, Strong Hands, Excellent Ball Carrier and Fumble Prone. Only those appear on a card. The other four stay hidden until they do something.

## 5. Mastery

**A player masters his job by doing it. An average match is worth about 100 mastery points for every position.** The points below were set on January 1 from 210 computer games by the starting team; they give every position between 87 and 119 points a match.

| Position | An average match today | Earns points for |
| --- | --- | --- |
| QB | 7.1 completions, 68 yards, 0.3 touchdowns | Completions 6, yards 0.4, touchdowns 40, scrambles 15; an interception costs 10 |
| RB | 11 rushing yards, 2.7 catches | Yards 1.5, catches 8, touchdowns 40, broken tackles and moves 10, blocks held 5 |
| WR | 2.2 catches, 26 yards, 0.1 touchdowns | Catches 15, yards 1, touchdowns 40, contested catches 15, run blocks held 5 |
| C and G | 5 to 10 pass blocks held, 3 to 4 run blocks held, 1 run opened | Pass blocks held 6, run blocks held 7, runs opened 15 |
| DT | 0.5 tackles, 0.1 sacks, 2 pressures, 0.2 stuffed runs | Tackles 40, sacks 120, pressures 18, stuffed runs 40 |
| LB | 2.1 tackles, 0.2 sacks, 0.5 tackles for loss | Tackles 20, sacks 80, tackles for loss 20, breakups 30, interceptions 60, pressures 10 |
| CB | 1.6 tackles, 1.1 breakups, 0.3 interceptions | Tackles 15, breakups 30, interceptions 80 |
| S | 1.7 tackles, 0.4 breakups, 0.1 interceptions | Tackles 28, breakups 30, interceptions 90, pressures 10 |

Tight ends get their own row when they arrive (step 9). The Gold card frame and the Master card come with the looks (step 11); until then the card says the tier.

Every player also gets 15 for finishing the match.

| Tier | Points | About | Reward |
| --- | --- | --- | --- |
| Bronze | 1,000 | 10 matches | 100 Coins |
| Silver | 3,000 | 30 | 1 Skill Point |
| Gold | 7,500 | 75 | 25 Fragments and a card frame |
| Platinum | 15,000 | 150 | 1 Skill Point |
| Master | 30,000 | 300 | 1 Skill Point and a Master card |

**Guards against farming**

- Only finished online matches confirmed by the server count.
- A player earns at most 200 points a match, so forcing the ball to one man soon stops paying.
- Friend matches give nothing. Repeated opponents stop paying after three matches in a day.
- Mastery adds three Skill Points per player in total, about 4% of what a player earns over 1,000 matches. Skipping it costs little.

## 6. Currencies and economy

**Two balances are enough to play the whole game: Coins and Fragments.** Skill Points and XP sit on the player they belong to, so they can’t be mixed up with money.

|  | What it is | Earned by | Used for | Shown | First seen |
| --- | --- | --- | --- | --- | --- |
| Coins | Main currency | Wins, goals, cups, milestones | Upgrades, entry fees, Recruit Packs | Top bar | First upgrade in the tutorial |
| Fragments | Collection currency | Copies, released players, weekly goals, mastery | Exchange, extra Skill Point | Collection and Exchange | First copy, about match 10 |
| Cash | Premium currency | Bought | Uniforms, badges, stadium trim | Store only | When the store exists |
| Skill Point | One upgrade for one player | His levels and mastery | +2 to a rating of his | On that player | Tutorial |
| XP | Progress, never spent | Playing, win or lose | Player levels and Team Level | Bar on the card | First match |

Dropping Fragments would leave copies worthless, or make them pay Coins and speed up inflation. Dropping Skill Points would let a rich owner buy a 95 team without playing. Cash and Gold would do the same job, so only Cash stays.

### What transactions look like

| Action | Pays | Gets |
| --- | --- | --- |
| Raise a receiver’s catching from 68 to 70 | 1 Skill Point, 15 Coins | +2 |
| Raise a corner’s man coverage from 84 to 86 | 1 Skill Point, 60 Coins | +2 |
| Raise accuracy from 90 to 92 | 1 Skill Point, 110 Coins | +2 |
| Win a Casual match | - | 100 Coins, 100 XP for each starter |
| Win a Silver Ranked match | 250 Coins | 1,000 Coins, 100 XP for each starter |
| Lose a Silver Ranked match | 250 Coins | 60 XP for each starter |
| Finish today’s three goals | - | 120 Coins, half a Recruit Pack |
| Finish the week’s four goals | - | 500 Coins, 20 Fragments, a Scout Pick |
| Open a Recruit Pack | 750 Coins | Two players |
| Trade in four Uncommon copies | 120 Fragments | Choose one of three Rares |

**The goals.** Everybody has the same three a day and four a week. One is about playing, one about the offense and one about the defense, and the week adds one for winning. They change at midnight UTC, the weekly ones on Monday; the weekly ones open at Team Level 3. In computer games a day's goals take two or three matches and a week's about 12. They count only when both phones sent the same statistics. Every second finished day brings a Recruit Pack, and every finished week a Scout Pick.

League fees, payouts and cup prizes stay as approved on December 26.

### What an owner reaches

The approved simulator was run again with the new overall weights, the proposed prices and XP, packs, copies, goals, mastery and permanent upgrades. Each row is the average of 70 owners. A regular owner plays five matches a day and wins half. A casual one plays three and wins 45%.

| Moment | Regular owner | Casual owner |
| --- | --- | --- |
| First upgrade | In the tutorial | In the tutorial |
| First 10 upgrades | Match 4, day 1 | Match 4, day 2 |
| First new player | Match 3, day 1 | Match 3, day 1 |
| First copy | Match 10, day 2 | Match 6, day 2 |
| Ranked opens | Match 11, day 3 | Match 11, day 4 |
| Team 3 points better | Match 16, day 4 | Match 17, day 6 |
| First Rare | About match 20, day 4 | About match 18, day 6 |
| First specialist (10 upgrades on one player) | Match 27, day 6 | Match 28, day 10 |
| First exchange | Match 30, day 6 | Match 21, day 7 |
| Team 8 points better | Match 42, day 9 | Match 43, day 15 |

|  | Matches | Team average | Coins earned | Upgrades | Copies found | Rares and Elites |
| --- | --- | --- | --- | --- | --- | --- |
| Regular, day 1 | 5 | 62.8 | 480 | 14 | 0.4 | 0.1 |
| Regular, week 1 | 35 | 69.2 | 7,360 | 181 | 4 | 2 |
| Regular, month 1 | 150 | 81.1 | 43,700 | 732 | 24 | 12 |
| Casual, day 1 | 3 | 62.2 | 320 | 2 | 0.2 | 0.1 |
| Casual, week 1 | 21 | 65.9 | 4,680 | 88 | 4 | 2 |
| Casual, month 1 | 90 | 75.9 | 18,000 | 432 | 15 | 9 |

**It stays within 2 points of the growth targets up to 500 matches, and about 2.5 below at 1,000.** The balance approved on December 26 also ended near 91.

| Matches | Target | Regular owner | Casual owner |
| --- | --- | --- | --- |
| 50 | 71 | 71.7 | 71.5 |
| 100 | 76 | 77.1 | 77.0 |
| 150 | 81 | 81.1 | 80.9 |
| 250 | 85 | 86.8 | 86.5 |
| 500 | 90 | 89.7 | 89.3 |
| 1,000 | 94 | 91.7 | 91.2 |

The model’s owner always buys the most overall for each Coin. One who only buys the cheapest upgrade is about 1 to 4 points behind at every mark. A competitive roster, about 76, takes around 100 matches: 20 days for a regular owner, 33 for a casual one.

### Problems found

- **Paid speed-ups would decide Ranked.** An owner who paid for double XP and Coins would stand at 84 after 100 matches instead of 77. Measured games put a gap that size above an 80% win rate. That is why Cash buys looks only.
- **Strong winners still pile up Coins.** Packs hold a regular owner’s balance near 15,000 after 1,000 matches, but someone who wins 60% has about 100,000. Looks bought with Coins and higher cup fees are the next things to try.
- **Waiting Skill Points.** After 500 matches about 60 are unused, mostly on players at their ceiling. New recruits are the use for that stage.
- **The collection runs dry.** A regular owner has about 110 of 128 players after 1,000 matches, so new players must be added over time.
- **Copy chains can’t create value.** Each rarity gives back less than its own exchange costs, so repeated trading always shrinks.
- **Many accounts and arranged losses.** Friend matches pay nothing, repeated opponents stop paying, and quitting counts as a loss without XP.
- **Not modeled yet:** the split accuracy ratings, tight ends, season track, cup and event rewards beyond Coins, the extra Skill Point for Fragments, coaches, looks bought with Coins, and owners who stop and return.

## 7. Team OVR, Competitive Rating and matchmaking

**Team OVR says how good the roster is. Competitive Rating says how well its owner wins online.** They are always shown side by side and never combined.

|  | Team OVR | Competitive Rating |
| --- | --- | --- |
| Made from | The 15 starters’ attributes, abilities and coach | Ranked results and how strong the opponent was |
| Starts at | 62 | 1,000 |
| Changes when | An upgrade, a lineup change, a new player | A Ranked match ends |
| Used for | Comparing rosters, building a team, fair pairing | Pairing, leagues, leaderboards, cup seeding |

### How Team OVR is worked out

1. Each starter’s attributes give his overall, using the weights for the job he is lined up in. The weights add to 100%.
2. Each overall is weighed by how much that position helps win. Points a game for raising the whole group by 10: two corners 3.3, two receivers 2.8, running back 2.0, two linebackers 2.0, safety 1.1, quarterback 1.0, three linemen 0.7, two defensive linemen 0.5.
3. The result is the weighted average. With several personnel groups, the strongest legal lineup counts, so a strong set can’t be hidden.

Reserves count for nothing, because they don’t play. The roster screen shows them as a separate Depth number.

The server works out Team OVR itself and refuses rosters the rules don’t allow. **Target:** of 20 teams with the same Team OVR and different upgrades, at least 17 win between 45% and 55% of games.

### Finding a Ranked opponent

| Time waiting | Competitive Rating within | Team OVR within | Stronger roster wins about |
| --- | --- | --- | --- |
| 0 to 15 s | 100 | 2 | 61% at most |
| 15 to 30 s | 200 | 3 | 66% |
| 30 to 60 s | 300 | 4 | 71% |
| After 60 s | Ask: keep waiting, accept a wider match, or play Casual |  |  |

**Points follow the difficulty.** One Team OVR point is worth 40 rating points when the expected result is worked out. Between two owners with equal ratings, a roster 4 points stronger gains about 7 for a win and loses 17 for a loss. The weaker one gains 17 or loses 7.

| Case | What happens |
| --- | --- |
| Skilled owner, weaker roster | Their rating climbs, since wins over stronger rosters pay more. They meet similar rosters first, and never one more than 4 points stronger without agreeing. |
| New owner, very strong roster | The Team OVR limit keeps them away from beginners’ teams. Beating weaker rosters pays little, so the roster alone doesn’t lift their rating. |
| Same rating, different Team OVR | Up to 2 points apart they simply play. Wider gaps only appear after waiting and move the points as above. |
| New to Ranked | Opens at Team Level 6, then five placement matches count double. Other new teams are looked for first. |

Both owners see both numbers before kickoff. If nobody suitable is online, the game says so. It never dresses up a computer team as a person. With few players online, waits will be long at first.

### If ratings were equalized

They won’t be. For the record, lowering every rating by the same amount until Team OVR matched was tested, and it kept specialties but made both teams weaker than the one they matched: 13% and 20% wins. It would also need the new weights.

## 8. Formations and roster rules

Seven play on each side. The center, two guards, quarterback and running back stay; two spots change.

| Personnel | Needs | Best for | Defense that answers it | State |
| --- | --- | --- | --- | --- |
| 2 WR | 2 receivers | Passing | Zone, Man | In the game |
| 1 WR, 1 TE | 1 receiver, 1 tight end | Either | Balanced | Needs gameplay work |
| 2 TE | 2 tight ends | Running | A heavy front, still to be made | Needs gameplay work |
| I-Formation | 1 receiver, 1 fullback | Power runs | The same heavy front | Needs gameplay work |

- **Two tight ends can’t ship alone.** In an earlier trial, one run gained 5.2 yards against today’s defense with receivers and 8.6 with two tight ends. Each set comes with its answer and its own approval.
- The defense chooses Balanced, Pressure, Zone or Man, as it does today.
- The owner keeps one lineup for each personnel group. A formation the roster can’t fill is grey and says what is missing, for example “Needs one more tight end”.
- A playbook holds the plays for the personnel an owner has. The offensive style only decides which are suggested first.

| Fit | Example | Effect |
| --- | --- | --- |
| Natural | Tight end at tight end | His full ratings |
| Trained | Blocking receiver at tight end | Same ratings, overall worked out for the new job |
| Not eligible | Guard at receiver, or anyone on both offense and defense | The lineup refuses him |

Ten matches at an eligible second position make a player Trained there. Until then he has 3 less awareness in that job.

### Roles

| Role | Ratings that make it |
| --- | --- |
| Receiving or blocking tight end | Catching and routes, or run blocking and strength |
| Blocking receiver | Strength and run blocking |
| Elusive or power back | Agility, or break tackle and strength |
| Pass-rushing or run-stopping lineman | Pass rush, or block shedding and tackling |
| Coverage or pass-rushing linebacker | Zone and speed, or pass rush |
| Man or zone corner | Man coverage, or zone coverage and awareness |
| Ball-hawk safety | Zone coverage, awareness and catching |

Zone corners, coverage linebackers and blocking tight ends gain nothing from their specialty in today’s game. Zone corners and coverage linebackers stay out of packs, trades for three and daily offers until their ratings have a job.

## 9. Screens and unlocks

The main menu stays as it is. MY TEAM opens Home, and Home has five doors. Everything is at most three taps away.

| Door | Screens |
| --- | --- |
| Home | Team OVR and Competitive Rating, key players, today’s goals, one “next step” button; road ahead; new feature moment; team name, style and coach |
| Play | Choose a match; season; Ranked; opponent found; cup bracket; event; rewards after the match |
| Roster | Offense and defense, starters and reserves; player; compare; upgrade with confirm; mastery and abilities; formations and playbook |
| Collection | Collection book; recruit; pack odds; new player and copy reveal; exchange |
| Goals | Today and this week; season rewards; milestones; rewards waiting |
| Store | Looks; what each currency is for |
| Elsewhere | Statistics, profile, help, settings, no-connection message |

Left out on purpose: a daily login screen, clans, chat, a separate notification screen and a separate upgrade door. Rewards waiting does the work of notifications.

### What opens when

Team Level fills with the XP of confirmed online matches, 215 for each level. Everything stays open once it has opened.

| Feature | Opens | About | Before that, the owner sees |
| --- | --- | --- | --- |
| Quick Play, My Career, Practice, Friend match, settings, help | From the start | - | - |
| Team name, playing style, roster, player card, compare | Tutorial, steps 1 to 4 | Minute 2 | - |
| Upgrade, Coins, Skill Points | Tutorial, one guided free upgrade | Minute 4 | “Opens in your first setup” |
| Home, Casual, today’s goals, My Team season | After the first team match | Minute 8 | Locked door with that line |
| Recruit, collection book, first free pack | Team Level 2 | Match 3 | Silhouettes of the players |
| Exchange, Fragments | First copy | Match 10 | A line in the collection: copies will be useful |
| Weekly goals, Store looks (mastery counts from the first match) | Team Level 3 | Match 6 | Locked tab with progress |
| Coaches | Team Level 4 | Match 9 | Locked row |
| Other formations, playbook | Team Level 5 and a tight end | Match 10 | Grey formation with what is missing |
| Ranked, season rewards | Team Level 6 | Match 11 | Locked row with matches to go |
| Cups | Team Level 8 | Match 17 | Locked row; bigger cups name the league they need |
| Events | Team Level 10 | Match 22 | Locked row |
| First and second ability | Player level 10 and 25 | Match 28 and 80 | Empty slot with the level on it |

- **Not locked:** anything needed to enjoy the football, changing lineup or style, and playing My Team offline.
- At most one new system opens after a match. If two are due, the second waits for the next one.
- Team Level 5 gives a free tight end once those formations exist, so luck in packs can’t block them.
- The season reward track is free. A paid track, if ever wanted, would hold looks only.

### Pictures

All 39 screens are drawn in the [My Team picture set](https://claude.ai/artifact/NDsw48EcofBpcGhM6srD5n). They are pictures only, and the numbers on them are examples.

*Image: Screen map: My Team home and its five doors*

*Image: My Team home for a team that is under way*

*Image: The first day: locked doors say what opens them*

*Image: Roster, starters on offense, grouped by position*

*Image: Four copies combine into a choice of three*

*Image: Ranked, with Team OVR and Competitive Rating apart*

## 10. Attributes and overall

**Every play compares single attributes. Overall never decides anything.** Timing and angle come first: in a tackle they make up the base, and a 30-point rating gap moves the odds by about 23 points, or 33 when a person is involved. The [ratings specification](https://claude.ai/artifact/HXfnRBkUSD19Fdi2DVf8hh) has every formula, test and target in full.

| Attribute | Who | What it does and how | Against | Test today |
| --- | --- | --- | --- | --- |
| Speed | All | Top speed, 5.75 yards a second at 40 to 9.6 at 99 | Speed, angle | Yes |
| Acceleration | All | 5.0 to 9.4 yards a second squared | Acceleration | Partly |
| Agility | All | Speed kept in cuts, 40% of reaction, jukes and spins | Tackling, man coverage | Yes |
| Strength | All | 25% of every block, tackles, contested catches | Strength | Yes |
| Awareness | All | 60% of reaction, coverage cushion, reading runs | Fakes, routes | Yes |
| Stamina | All | Slows a runner after 25 yards; everyone has 72 | - | No; off the card until set |
| Accuracy: short, medium, deep | QB | Miss in yards = (0.22 + (99 - accuracy) / 45) × distance / 20 | Coverage | Yes |
| Arm power | QB | Ball speed; longest throw 42 to 68 yards | Closing defender | No |
| Throw Under Pressure | QB | Extra miss under pressure, up to 0.65 yard | Pass rush | No |
| Throw on the Run | QB | Extra miss while moving, 0.6 yard × 1.2 down to 0.4 | Pursuit | No |
| Decision Making | QB | Time to the next receiver, feeling the rush | Disguise, blitz | Yes |
| Break Tackle | RB, WR, TE | (tackling - break tackle + 4) / 180 on the tackle odds | Tackling | Yes |
| Carrying | RB | Fumble odds × (1 + (70 - carrying) / 40) | Weight, gang tackles | No |
| Vision | RB | Weighing defenders in a lane; no effect yet | Defense shape | No |
| Catching | RB, WR, TE | 97% at 88 when open, 1 point for each 3 | Ball placement | Yes |
| Catch in Traffic | WR, TE | Lowers the break-up chance 1 point for each 1.8 | Corner | No |
| Spectacular Catch | WR, TE | High catches; the computer doesn’t use it yet | Jumping | No |
| Route Running | WR, TE | Time the defender loses at a break | Man coverage | No |
| Release | WR, TE | Beats a jam | (Man + strength) / 2 | No |
| Pass Blocking | OL, RB | Block lasts 1.6 s, doubled for each 15 points of edge | Pass rush, strength | Yes |
| Run Blocking | OL, TE, WR | Block lasts 2.6 s, doubled for each 21 points | Block shedding | Yes |
| Pass Rush | DL, LB | The same formula from the other side | Pass blocking | Yes |
| Block Shedding | DL, LB | The same, on runs | Run blocking | Yes |
| Tackling | Defense | See break tackle | Break tackle | Yes |
| Man Coverage | CB, S, LB | Time lost at a break and room given; press | Routes, release | Partly |
| Zone Coverage | CB, S, LB | Area of 8 to 16 yards; half of it is used today | Route depth | Partly |
| Catching (defender) | CB, S, LB | Share of contested balls kept; almost no effect yet | Catching | No |

- **Five attributes are split off or added:** three accuracies instead of one, Throw on the Run, and Catch in Traffic. Each starts at the value that decides the play today, so nothing changes on that day.
- **Elusiveness, footwork, pursuit and press are not added.** They would copy agility, speed, awareness and man coverage.
- **An attribute with no effect stays off the card** until it has a job. Line awareness and footwork need small blocking changes, which is a separate approval.
- **Caps:** skills stop at 99. Speed stops at the position limit: WR 98, CB 97, RB 96, S 93, LB 89, TE 86, DL 80, QB 78 (90 for a dual threat), OL 64. Acceleration and agility stop 5 above that.

### Overall for each position

These weights are in the game since December 29. They come from 41,500 computer games with random ratings, on the gameplay with timeouts and stamina (rules 34). Each row adds to 100%.

| Position | Weights, % |
| --- | --- |
| QB | Deep accuracy 48, arm power 13, throw on the run 12, under pressure 10, medium accuracy 9, speed 5, short accuracy 3 |
| RB | Speed 43, acceleration 16, break tackle 14, agility 11, strength 6, stamina 6, carrying 4 |
| WR | Speed 22, break tackle 20, catch in traffic 16, acceleration 11, catching 10, agility 7, stamina 7, release 7 |
| TE, not measured | Catching 30, run blocking 20, strength 15, route running 15, speed 10, break tackle 10 |
| OL | Pass blocking 52, run blocking 26, strength 22 |
| DL | Pass rush 29, acceleration 20, strength 19, speed 16, block shedding 10, awareness 6 |
| LB | Speed 30, acceleration 15, awareness 13, man 9, pass rush 7, agility 7, block shedding 6, zone 5, tackling 4, stamina 4 |
| CB | Speed 23, strength 19, tackling 16, agility 11, awareness 11, acceleration 10, man 5, stamina 5 |
| S | Speed 44, agility 14, tackling 14, acceleration 11, awareness 8, man 5, zone 4 |

Each position also has a fixed step (from -8 to +2) so that an average man rates about the same at every position. Until players differ in the five split-off ratings, accuracy, agility and catching stand in for them and the card shows those.

**They make Team OVR more honest.** Buying speed first now wins 46% against an even build at the same overall, where a flat average gave 63% on the earlier gameplay. Six lopsided test teams win 43 to 50%: extremes give a little less than they cost.

Routes, high catches, line and passer awareness, and defenders’ catching have no measurable effect in computer games today, so they don’t count until they get a job. The weights are measured again after that, and that must happen before upgrades go live.

**Specialists:** in 7 of 13 roles, a 75 specialist matches or beats an 85 all-rounder in his own job, for example contested catches or blitzing. Speed backs, man corners and interior linemen still fall short.

## 11. Tackle timing

**The tackle fixes are in the build on the iPhone 16 Pro, 1226.1358. They count as approved only after that build has been played.** The free signing on it ends on December 31 (UTC). The full answers are in the [tackle timing report](https://claude.ai/artifact/CCDtxdkHqaQQxfRdeWQkTf).

| Item | State |
| --- | --- |
| Repeated tapping, hit stick, switching at the last moment | Fixed and tested in simulation |
| Miss messages | Correct, except that a lunge which never reaches the runner shows none. “Too far” is suggested for later. |
| Smaller iPhones | Only filmed at iPhone SE and 13 mini size. On an SE, SWITCH and TURBO overlap the scoreboard. A real small phone is still needed. |
| Diving from behind | Fixed in the approved contact work. Keep it and judge it by playing. If it still feels weak, change reach first and odds last. |
| Badly timed presses | Fixed on its own branch: 0 of about 23,400 do better than not pressing, down from 52 of about 21,900. All 260 simulation tests pass. Unity has not been run on it, and it is not in the build on the phone. |

**Bringing it together safely**

1. The base is `a0cff2f` on `claude/project-thread-u8th0k`. It already holds all eight tackle commits.
2. The approved timing fix goes in (`d286810` on `claude/project-thread-crusj8`, one commit on top of that base), and the ratings build (`fd8e912`) only with its own approval.
3. A trial with the earlier ratings build joined without conflicts, and all 264 simulation tests passed. Unity has not been run on it.
4. Nothing is merged into the old main branch (`953f1d1`).

## 12. Reuse and saved data

The architecture stays. The match engine never learns about Coins, levels or packs; it receives 14 players and their ratings at kickoff, as it does now.

| Exists and is reused | For |
| --- | --- |
| The match engine’s ratings and its one overall formula | Player and team overalls |
| Player catalog (70 written) and owned-player records | Collection |
| Lineup and eligibility rules | Roster and formations |
| Box score for each player | Goals, mastery, statistics |
| Career ability list | Abilities |
| Season, schedule and clubs from the paused build | My Team season |
| Menu look, cards and compare screen | All new screens |
| Approved economy simulator | Every balance change |

### New data

| Record | Added | Kept where |
| --- | --- | --- |
| Owned player | Points added to each rating, XP, Skill Points, mastery points, two abilities | Server, with a copy on the phone |
| Team | Coins, Fragments, Team Level, collection book, goals, packs waiting, limits | Server |
| Online record | Competitive Rating, league, placement matches, season | Server |
| Player catalog | Archetype names, 50 more players, tight ends and fullbacks | In the game |
| Box score | Blocks held, pressures, broken tackles, moves, contested catches, scrambles | Match result |

Overalls and Team OVR are never saved. They are always worked out, so a new formula reaches every team at once.

### Existing saves

- **My Career is not touched:** same file, same version, same tests.
- **My Team moves from version 2 to 3.** Name, colors, style, players, lineup and season carry over. Missing fields start at zero, and every player keeps his level.
- The old file is kept beside the new one. A newer save opened by an older game is refused and never overwritten, as today.
- On the first connection, the server creates the team from the owner’s chosen style. It doesn’t trust levels or Coins from the phone.
- Replays and unfinished games keep the ratings they started with.

## 13. Tests

| Area | What must pass |
| --- | --- |
| Attributes | Each shown rating at 60, 70, 80, 90 and 95 moves its own result in the right direction |
| Player against player | A 75 specialist matches or beats an 85 all-rounder in his own job; 7 of 13 roles do today |
| Overall | Weights add to 100% at every position; the same formula on card, roster and server |
| Team OVR | At least 17 of 20 equal teams with different upgrades win between 45% and 55% |
| Skill first | Better timing beats a rating gap at the levels set in the ratings specification |
| Upgrades | Right price, right +2, never past a ceiling, never without a point or Coins, never twice from one tap |
| XP and levels | Win, loss, quit and repeated opponent |
| Packs | 1,000,000 seeded openings match the printed odds |
| Copies and exchange | Exact Fragments; no trade gains value; starters are safe |
| Roster | 40 places, position limits, eligibility, formation warnings |
| Mastery | Match limit of 200, tiers paid once, offline matches ignored |
| Matchmaking | The four cases above, rating changes, wait times with 50, 500 and 5,000 people online |
| Saves | Version 2 to 3, damaged file, newer file, connection lost in the middle of a purchase |
| Economy | 300 owners a row: within 2 points of the targets up to 500 matches, within 3 at 1,000 |
| Unlocks | Each opens at its mark, once, with its message |
| Everything else | All present tests stay as they are and pass |

What was run for this specification: the economy above, and about 9,400 computer games for upgrade spending, equalized teams and box scores. Those games ran on the current My Team branch. The overall weights and the 48% result come from the newer ratings build. Both must be repeated once the two are together.

## 14. Building order

Since January 1 the later steps may go on without asking about each one. Each still runs all existing tests. Merging into main, installing on the phone, spending money, and putting the server where players are each need their own yes.

| Step | What | Needs first |
| --- | --- | --- |
| 1 | The ratings build and tackle timing are played on the phone and approved, then brought together | Playtest |
| 2 | New overall weights and the five attributes; quiet ratings get a job one at a time or stay hidden; then the weights are measured again | Step 1 |
| 3 | My Team tutorial, styles and first season (written, paused) | Can go earlier, since it earns nothing |
| 4 | Counters for blocks, pressures and moves (built January 1) | Step 1 |
| 5 | Team account on a server | A choice of service and its cost |
| 6 | Coins, XP and upgrades (built January 1, in the test area) | Steps 2 and 5 |
| 7 | Goals, milestones and mastery (built January 1) | Steps 4 and 6 |
| 8 | Packs, collection and exchange, with the other 50 players (built January 1) | Step 6 |
| 9 | One tight end, two tight ends, I-Formation, each with its defense | Step 2, one approval each |
| 10 | Ranked, then cups and events | Steps 5, 6 and the same result on every phone |
| 11 | Store for looks | Step 5 and a paid Apple account |
