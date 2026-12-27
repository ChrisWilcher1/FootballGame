<!-- Copy of https://claude.ai/artifact/Xg17hQekeeotbKN3KnWpMi (draft, not approved). The living version wins. -->
# Master design specification

Dec 27, 2026 · @Chris Wilcher

My Team becomes a collection game built on real attributes: earn Coins by playing, raise the ratings you choose, collect 120 players, and turn copies into better ones. This follows the design brief of December 27 and the override and names that came after it. Nothing here is built until it is approved.

## 1. Conflicts and decisions

**The biggest one is in the ratings: today’s overall can’t be trusted once people choose their own upgrades.** I gave every starter the same 10 upgrades in four different ways and played 800 computer games each. All four teams read 66 overall.

| How the 10 upgrades were spent | Team overall | Wins against the starting team |
| --- | --- | --- |
| Lowest rating first | 66 | 58% |
| Spread evenly | 66 | 60% |
| Main specialty first | 66 | 58% |
| Speed first | 66 | 74% |

With 30 upgrades each, all-round players won 69% and specialists won 92.5%, both at 75 overall. Two teams with the same Team OVR could therefore be far apart, and Ranked would pair them as equals. The position weights already proposed in the [player rating report](https://claude.ai/artifact/J4uXcU6nDY2QaJzuesETbv) rank these teams in the right order (72 against 76). **New overall weights must come before upgrades go live.**

### Conflicts with earlier decisions

| Subject | Earlier decision | New direction | How this specification handles it |
| --- | --- | --- | --- |
| Currencies | Coins, XP and Cash for cosmetics | Coins, Skill Points, Fragments, Gold, XP, if each is needed | Two balances to earn: Coins and Fragments. Gold is the one premium currency and replaces Cash. Skill Points and XP belong to a player and are not money. |
| Premium currency | Cosmetics only | Gold must give no competitive advantage | Gold buys looks only. The economy section shows what paid speed-ups would do. |
| Upgrades | Pick one of two ratings at each level | Attribute-specific upgrades and specialization | Free choice of any rating below its ceiling |
| Resets | None | Permanent for now | Permanent. No reset is designed in. |
| Duplicates and packs | Not in the approved economy; no paid random items | Duplicate collection wanted, with clear odds | Packs are earned or bought with Coins, never with Gold. Odds are always shown. |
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
| The brief’s extra attributes (short, medium and deep accuracy, elusiveness, press, pursuit) already exist under other names | Adding them would create duplicates | Keep the present ratings and explain them on the card |

### Confirmed

- One My Team, separate from My Career. Quick Play keeps the league teams.
- Team OVR and Competitive Rating are two separate numbers.
- Upgrades are permanent and change single attributes.
- Ranked uses real attributes, and pairing looks at both numbers.
- Copies of a player always have a use and are never required.
- The Night and steel look with poster energy, in landscape.

### Needs approval

| Decision | Recommendation |
| --- | --- |
| New overall weights | Yes, first. Card numbers will move; play does not change. |
| Free choice of attribute instead of two options | Yes, after the weights |
| Gold buys looks only, and Cash disappears as a name | Yes |
| Recruit Packs for Coins, one a day, odds shown | Yes |
| Reserves count for nothing in Team OVR and show as Depth | Yes |
| Counters for blocks, pressures, moves and scrambles | Yes. They record play and never affect it. |
| 120 players at launch, 40 places on a team | Yes |
| Two ability slots per player | Yes |
| Coaches stay | Yes |
| Tight end and fullback formations | One approval each, as agreed before |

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

| Rarity | Players at launch | Starts at | Ceiling of other ratings | Best possible overall |
| --- | --- | --- | --- | --- |
| Common | 48 | 62 | 88 | about 92 |
| Uncommon | 40 | 63 | 91 | about 94 |
| Rare | 22 | 64 | 95 | about 97 |
| Elite | 10 | 65 | 99 | 99 |

Speed keeps the game’s limit for each position, for example 78 for a pocket quarterback. The best overalls above assume today’s equal weights and will be recalculated with the new ones.

### Ways to get a player

| Way | What you get | Where it comes from |
| --- | --- | --- |
| Recruit Pack | Two players: 70% Common, 23% Uncommon, 6% Rare, 1% Elite each | Every second day of finished goals, reaching a new league, or 750 Coins (one a day) |
| First pack | Two players, one of them Uncommon or better | Team Level 2 |
| Scout Pick | Three players shown, keep one; at least one is Rare or better | A finished week of goals |
| Exchange | See below | Fragments |

- The odds sit on the pack before it is opened. Gold never buys a pack or a player.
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
- Releasing a player you own gives the same as a copy. Starters and locked players can’t be released by accident.
- An owner who never uses a single copy still follows the growth targets: 92 instead of 95 after 1,000 matches in the model.

### The collection book

It shows all 120 players, owned or in silhouette, by position and rarity. A player stays in the book after he is released. Reaching 25, 35, 50, 70 and 100 different players pays 250, 500, 1,000, 2,000 and 4,000 Coins.

### Places on the team

My Team holds 40 players. When it is full, a new player waits until there is room.

| QB | RB and FB | WR | TE | C and G | DT | LB | CB | S |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 3 | 5 | 6 | 4 | 7 | 5 | 5 | 5 | 3 |

These are the most of each. They add up to 43, so an owner chooses where to be deep. The match roster stays 20: 14 starters and 6 reserves.

## 4. Raising a player

1. Every starter earns XP in each online match: 100 for a win, 60 for a loss.
2. XP raises his level. Each level gives him one Skill Point.
3. The owner picks any rating below its ceiling. One Skill Point and some Coins add 2.
4. The screen shows the rating, his overall and Team OVR before and after, then asks to confirm.
5. His overall is worked out again by the position formula. No upgrade ever adds overall directly.

| Rating now | Coins for +2 |
| --- | --- |
| Up to 69 | 10 |
| 70 to 74 | 15 |
| 75 to 79 | 20 |
| 80 to 84 | 50 |
| 85 to 89 | 150 |
| 90 to 94 | 400 |
| 95 to 97 | 1,500 |
| 98 | 4,000 |

Taking one rating from 62 to 98 costs 18 Skill Points and 3,275 Coins. Most of that is the last 8 points, which is what stops endless growth.

| Player level | XP for each level | Reached after about |
| --- | --- | --- |
| 1 to 20 | 215 | 45 matches |
| 21 to 32 | 400 | 90 |
| 33 to 44 | 370 | 145 |
| 45 to 53 | 960 | 240 |
| 54 to 64 | 1,950 | 490 |
| 65 to 76 | 4,500 | over 1,000 |

**A regular owner makes about seven upgrades a match in the first 50 matches.** That is a lot of tapping. The upgrade screen therefore needs a “suggested upgrades” button that shows the whole list first, follows each player’s archetype and asks once.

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

- **Two ability slots:** the first opens at player level 10 (about match 22), the second at level 25 (about match 65).
- **The list is the career’s own.** It has three abilities for each position, each opening when a rating reaches 80, 86 or 92. Glue Hands, for example, needs 86 catching and adds 5 to catching.
- Abilities add 3 to 5 points to one or two ratings, never past 99, and count in Team OVR. There is no hidden bonus.
- An ability can be swapped between matches for free. Abilities are never sold.
- **Four traits work in the match today:** Quick Release, Strong Hands, Excellent Ball Carrier and Fumble Prone. Only those appear on a card. The other four stay hidden until they do something.

## 5. Mastery

**A player masters his job by doing it. An average match is worth about 100 mastery points for every position.** The points below are set from 600 computer games by the starting team.

| Position | An average match today | Earns points for |
| --- | --- | --- |
| QB | 8.3 completions, 122 yards, 0.8 touchdowns | Completions 4, yards 0.25, touchdowns 30, scrambles 15; an interception costs 10 |
| RB | 27 yards, 2.5 catches, 0.15 touchdowns | Yards 1.5, catches 8, touchdowns 40, broken tackles and moves 10 |
| WR and TE | 2.9 catches, 51 yards, 0.3 touchdowns | Catches 12, yards 0.6, touchdowns 40, contested catches 15, tight end blocks 5 |
| C and G | Nothing is counted yet | Blocks held, passes protected, runs opened; to be set once counted |
| DT | 0.4 tackles, 0.2 sacks | Tackles 40, sacks 120, pressures and stuffed runs once counted |
| LB | 2.1 tackles, 0.2 sacks, 0.5 tackles for loss | Tackles 20, sacks 80, tackles for loss 20, breakups 30, interceptions 60 |
| CB | 2 tackles, 1.2 breakups, 0.2 interceptions | Tackles 15, breakups 25, interceptions 80 |
| S | 1.7 tackles, 0.4 breakups, 0.1 interceptions | Tackles 25, breakups 30, interceptions 90 |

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
| Gold | Premium currency | Bought | Uniforms, badges, stadium trim | Store only | When the store exists |
| Skill Point | One upgrade for one player | His levels and mastery | +2 to a rating of his | On that player | Tutorial |
| XP | Progress, never spent | Playing, win or lose | Player levels and Team Level | Bar on the card | First match |

Dropping Fragments would leave copies worthless, or make them pay Coins and speed up inflation. Dropping Skill Points would let a rich owner buy a 95 team without playing. Cash and Gold would do the same job, so only Gold stays.

### What transactions look like

| Action | Pays | Gets |
| --- | --- | --- |
| Raise a receiver’s route running from 68 to 70 | 1 Skill Point, 10 Coins | +2 |
| Raise a corner’s man coverage from 84 to 86 | 1 Skill Point, 50 Coins | +2 |
| Raise accuracy from 90 to 92 | 1 Skill Point, 400 Coins | +2 |
| Win a Casual match | - | 100 Coins, 100 XP for each starter |
| Win a Silver Ranked match | 250 Coins | 1,000 Coins |
| Lose a Silver Ranked match | 250 Coins | 60 XP for each starter |
| Finish today’s three goals | - | 120 Coins, half a Recruit Pack |
| Finish the week’s four goals | - | 500 Coins, 20 Fragments, a Scout Pick |
| Open a Recruit Pack | 750 Coins | Two players |
| Trade in four Uncommon copies | 120 Fragments | Choose one of three Rares |

League fees, payouts and cup prizes stay as approved on December 26.

### What an owner reaches

The approved simulator was run again with packs, copies, goals, mastery and permanent upgrades, 300 owners for each row. A regular owner plays five matches a day and wins half. A casual one plays three and wins 45%.

| Moment | Regular owner | Casual owner |
| --- | --- | --- |
| First upgrade | In the tutorial | In the tutorial |
| First 10 upgrades | Match 3 | Match 3 |
| First new player | Match 3, day 1 | Match 3, day 1 |
| First copy | Match 10, day 2 | Match 6, day 2 |
| Ranked opens | Match 10, day 2 | Match 11, day 4 |
| First Rare | Match 20, day 4 | Match 18, day 6 |
| First specialist (one player with 10 upgrades) and first ability slot | Match 22, day 5 | Match 23, day 8 |
| First exchange | Match 30, day 6 | Match 21, day 7 |
| Team 3 points better | Match 17, day 4 | Match 18, day 6 |
| Team 8 points better | Match 43, day 9 | Match 44, day 15 |

|  | Matches | Team average | Coins earned | Upgrades | Copies found | Rares and Elites |
| --- | --- | --- | --- | --- | --- | --- |
| Regular, day 1 | 5 | 62.6 | 450 | 16 | 0.3 | 0.1 |
| Regular, week 1 | 35 | 68.9 | 7,260 | 251 | 4.6 | 2 |
| Regular, month 1 | 150 | 81.8 | 41,000 | 955 | 29 | 13 |
| Casual, day 1 | 3 | 62.5 | 280 | 11 | 0.2 | 0.1 |
| Casual, week 1 | 21 | 65.7 | 4,750 | 126 | 3.8 | 2 |
| Casual, month 1 | 90 | 75.3 | 19,100 | 601 | 19 | 9 |

**It stays within 1.5 points of the growth targets at every mark.**

| Matches | Target | Regular owner | Casual owner |
| --- | --- | --- | --- |
| 50 | 71 | 71.8 | 71.7 |
| 100 | 76 | 77.0 | 76.9 |
| 150 | 81 | 81.8 | 81.6 |
| 250 | 85 | 86.4 | 86.2 |
| 500 | 90 | 91.4 | 91.2 |
| 1,000 | 94 | 94.6 | 94.3 |

These averages use today’s overall formula. They must be run again with the new weights. A competitive roster, about 76, takes around 100 matches: 20 days for a regular owner.

### Problems found

- **Paid speed-ups would decide Ranked.** An owner who paid for double XP and Coins would stand at 83.6 after 100 matches instead of 77. Measured games put a gap that size above an 80% win rate. That is why Gold buys looks only.
- **Coins no longer pile up as fast.** Packs bought with Coins hold a regular owner’s balance near 5,500 after 1,000 matches. Strong winners still save about 40,000.
- **Waiting Skill Points.** After 500 matches about 20 upgrades wait for Coins. That is the intended brake at 90 and above.
- **The collection runs dry.** A regular owner has about 110 of 120 players after 1,000 matches, so new players must be added over time.
- **Copy chains can’t create value.** Each rarity gives back less than its own exchange costs, so repeated trading always shrinks.
- **Many accounts and arranged losses.** Friend matches pay nothing, repeated opponents stop paying, and quitting counts as a loss without XP.
- **Not modeled yet:** the extra Skill Point for Fragments, events, coaches, and owners who stop and return.

## 7. Team OVR, Competitive Rating and matchmaking

**Team OVR says how good the roster is. Competitive Rating says how well its owner wins online.** They are always shown side by side and never combined.

|  | Team OVR | Competitive Rating |
| --- | --- | --- |
| Made from | The 14 starters’ attributes, abilities and coach | Ranked results and how strong the opponent was |
| Starts at | 62 | 1,000 |
| Changes when | An upgrade, a lineup change, a new player | A Ranked match ends |
| Used for | Comparing rosters, building a team, fair pairing | Pairing, leagues, leaderboards, cup seeding |

### How Team OVR is worked out

1. Each starter’s attributes give his overall, using the weights for the job he is lined up in. The weights add to 100%.
2. Each overall is weighed by how much that position helps win. Measured so far: running back 4.4, two receivers 4.8 together, safety 1.5, corners 1.5, quarterback 1.3, defensive line 1.3, linebackers 1.2 and offensive line 1.0.
3. The result is the weighted average. With several personnel groups, the strongest legal lineup counts, so a strong set can’t be hidden.

Reserves count for nothing, because they don’t play. The roster screen shows them as a separate Depth number.

The server works out Team OVR itself and refuses rosters the rules don’t allow. **Target:** two teams with the same Team OVR win within 45% and 55% of games, whatever their upgrades.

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

Zone corners, coverage linebackers and blocking tight ends gain nothing from their specialty in today’s game. Those archetypes stay out of packs until their ratings have a job.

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

Team Level fills with the XP of confirmed online matches. Everything stays open once it has opened.

| Feature | Opens | About | Before that, the owner sees |
| --- | --- | --- | --- |
| Quick Play, My Career, Practice, Friend match, settings, help | From the start | - | - |
| Team name, playing style, roster, player card, compare | Tutorial, steps 1 to 4 | Minute 2 | - |
| Upgrade, Coins, Skill Points | Tutorial, one guided free upgrade | Minute 4 | “Opens in your first setup” |
| Home, Casual, today’s goals, My Team season | After the first team match | Minute 8 | Locked door with that line |
| Recruit, collection book, first free pack | Team Level 2 | Match 3 | Silhouettes of the players |
| Exchange, Fragments | First copy | Match 10 | A line in the collection: copies will be useful |
| Mastery, weekly goals, Store looks | Team Level 3 | Match 6 | Locked tab with progress |
| Coaches | Team Level 4 | Match 9 | Locked row |
| Other formations, playbook | Team Level 5 and a tight end | Match 10 | Grey formation with what is missing |
| Ranked, season rewards | Team Level 6 | Match 11 | Locked row with matches to go |
| Cups | Team Level 8 | Match 17 | Locked row; bigger cups name the league they need |
| Events | Team Level 10 | Match 22 | Locked row |
| First and second ability | Player level 10 and 25 | Match 22 and 65 | Empty slot with the level on it |

- **Not locked:** anything needed to enjoy the football, changing lineup or style, and playing My Team offline.
- At most one new system opens after a match. If two are due, the second waits for the next one.
- Team Level 5 gives a free tight end once those formations exist, so luck in packs can’t block them.
- The season reward track is free. A paid track, if ever wanted, would hold looks only.

## Reuse and saved data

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
| Owned player | Points added to each rating, XP, Skill Points, mastery points, two abilities, lock | Server, with a copy on the phone |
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

## Tests

| Area | What must pass |
| --- | --- |
| Attributes | Each shown rating at 60, 70, 80, 90 and 95 moves its own result in the right direction |
| Player against player | A 75 specialist beats an 85 all-rounder in his own job |
| Overall | Weights add to 100% at every position; the same formula on card, roster and server |
| Team OVR | Equal teams with different upgrades win between 45% and 55% |
| Skill first | Better timing beats a rating gap at the levels set in the attribute section |
| Upgrades | Right price, right +2, never past a ceiling, never without a point or Coins, never twice from one tap |
| XP and levels | Win, loss, quit and repeated opponent |
| Packs | 1,000,000 seeded openings match the printed odds |
| Copies and exchange | Exact Fragments; no trade gains value; locked players and starters are safe |
| Roster | 40 places, position limits, eligibility, formation warnings |
| Mastery | Match limit of 200, tiers paid once, offline matches ignored |
| Matchmaking | The four cases above, rating changes, wait times with 50, 500 and 5,000 people online |
| Saves | Version 2 to 3, damaged file, newer file, connection lost in the middle of a purchase |
| Economy | 300 owners a row over 1,000 matches, within 2 points of the targets |
| Unlocks | Each opens at its mark, once, with its message |
| Everything else | All present tests stay as they are and pass |

What was run for this specification: the economy above, and about 9,400 computer games for upgrade spending, equalized teams and box scores. They ran on the current My Team branch, not on the newer ratings build, so they must be repeated there.

## Building order

Each step needs its own approval, runs all existing tests, and is played before the next begins.

| Step | What | Needs first |
| --- | --- | --- |
| 1 | The ratings build and tackle timing are played on the phone and approved, then brought together | Playtest |
| 2 | New overall weights; ratings without a job get one or stay hidden | Step 1 |
| 3 | My Team tutorial, styles and first season (written, paused) | Can go earlier, since it earns nothing |
| 4 | Counters for blocks, pressures and moves | Step 1 |
| 5 | Team account on a server | A choice of service and its cost |
| 6 | Coins, XP and upgrades | Steps 2 and 5 |
| 7 | Goals and mastery | Steps 4 and 6 |
| 8 | Packs, collection and exchange, with the other 50 players | Step 6 |
| 9 | One tight end, two tight ends, I-Formation, each with its defense | Step 2, one approval each |
| 10 | Ranked, then cups and events | Steps 5, 6 and the same result on every phone |
| 11 | Store for looks | Step 5 and a paid Apple account |
