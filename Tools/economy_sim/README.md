# Economy simulator

A standalone model of Coins, XP, upgrades, Ranked leagues and tournaments. It reads nothing from the game and the game
reads nothing from it. `settings/recommended.json` was approved by Chris on Dec 26, 2026. No live economy exists yet; it comes in
its own phase of the team mode.

| File | What |
| --- | --- |
| `economy.js` | The whole model. Runs in Node and in a browser. Seeded, so a run can be repeated exactly. |
| `settings/framework.json` | Chris's framework of Dec 26, 2026, with the gaps filled by the assumptions below. |
| `settings/recommended.json` | The approved balance. |
| `economy-simulator.html` | The simulator as a page. Open it in any browser. |
| `run.js` | 5 player types x 4 play styles, 400 owners each, plus a 1,000-owner player base. Writes `results/`. |
| `exploits.js` | Measures win trading, tournament snowballing, cheap upgrades and other loopholes. |

```
node --test test/economy.test.js
node run.js                      # about 30 s
node exploits.js > results/exploits.txt
node build_page.js               # after changing economy.js, settings/ or page/template.html
```

## Assumptions (the framework leaves these open)

- **XP per level** is fitted so that a 50% player with unlimited Coins lands on the team overall targets. XP therefore sets the
  pace, and any shortfall in the results is caused by Coins. After level 76 a level costs 20,000 XP.
- Every one of the 14 starters earns the full match XP. Each of his levels unlocks one upgrade: two random attributes from his
  position's overall, keep one. Unbought upgrades wait. Reserves are left out.
- Overall is the game's own formula, a plain average of 4 or 5 attributes (`RosterFactory.KeyRatings`, commit 6518b0b).
  Speed stops at the game's own limit for the position, so a finished team is 98.2, not 99.
- Attributes under 60 cost the same as 60 to 69.
- Ranked: a win is +30 points. A loss costs 15, 20, 25, 30, 36, 42 or 48 points from Rookie to Legend. Leagues start at 0, 200,
  400, 600, 900, 1,200 and 1,500 points. Demotion comes 50 points below the line.
- A player keeps 10 entry fees in hand before buying upgrades, and plays Unranked when he cannot pay an entry.
- Play styles: Ranked first 80/20 with Unranked; Unranked first 80/20 with Ranked; Tournaments first 80/20 with Unranked;
  Mix 45% Ranked, 40% Unranked, 15% tournaments. Casual is 45% wins and 3 matches a day, everyone else plays 5.
- Tournaments are knockouts of 16 or 32. A player enters the biggest cup that costs at most a quarter of his Coins. In the
  framework, cups are always open; second place gets 30% and semifinalists 10% of the champion's prize.
- Milestone XP: 200 to 5,000 at 10, 25, 50, 100, 250, 500 and 1,000 matches.
- Fixed win rates hold in every league and cup, as asked. The player base run (`runPopulation`) drops that: owners of different skill
  play each other, and a team 2 overall better wins about 61%. That slope comes from provisional games on ef243ed
  and is on the game's internal strength scale. On the overall shown on cards it is about 63% (`perPoint` 0.276 instead of 0.24).
  Rerun with 0.276, the middle team ends within 0.2 overall and Coins created within 0.2%, so the results stand.
- Offline team seasons, private matches and Cash pay no Coins and are not simulated.
