const test = require('node:test'), assert = require('node:assert');
const E = require('../economy.js');
const files = { framework: require('../settings/framework.json'), recommended: require('../settings/recommended.json') };
const fw = files.framework;
const account = (cfg) => E.newAccount(cfg, E.makeRandom(1), { perDay: 5 });

test('Ranked: the winner nets payout minus entry, the loser loses the entry, both get XP', () => {
  const w = account(fw), l = account(fw);
  E.settleRanked(fw, w, true); E.settleRanked(fw, l, false);
  assert.equal(w.coins, 500 - 50 + 250); assert.equal(l.coins, 500 - 50);
  assert.equal(w.xp, 100); assert.equal(l.xp, 60);
});

test('The framework numbers are the ones Chris wrote', () => {
  assert.deepEqual(fw.leagues.map(l => [l.entry, l.payout]), [[50, 250], [100, 500], [250, 1000], [500, 2000], [1000, 4000], [1500, 6000], [2500, 10000]]);
  assert.deepEqual([60, 69, 70, 74, 75, 79, 80, 84, 85, 89, 90, 94, 95, 97, 98].map(v => E.priceOf(fw, v)),
    [150, 150, 300, 300, 500, 500, 850, 850, 1500, 1500, 2500, 2500, 4000, 4000, 6000]);
  assert.deepEqual(fw.cups.map(c => [c.entry, c.prizes[0]]), [[250, 2500], [1000, 12000], [2500, 35000], [5000, 100000]]);
  assert.equal(E.mintedPerRanked(fw.leagues[0]), 150); assert.equal(E.mintedPerRanked(fw.leagues[6]), 5000);
});

test('Unranked: free, pays wins only, stops paying after ten wins in a day but keeps giving XP', () => {
  const a = E.newAccount(fw, E.makeRandom(1), { perDay: 100 });
  for (let i = 0; i < 12; i++) E.settleUnranked(fw, a, true);
  E.settleUnranked(fw, a, false);
  assert.equal(a.coins, 500 + 10 * 50); assert.equal(a.fees, 0);
  assert.equal(a.xp, 12 * 100 + 60 + 200); // plus the 10-match milestone
});

test('Promotion at the line, demotion only below the buffer', () => {
  const a = account(fw); a.coins = 1e6;
  for (let i = 0; i < 7; i++) E.settleRanked(fw, a, true); // 210 points
  assert.equal(a.league, 1); assert.equal(a.promotions, 1);
  for (let i = 0; i < 3; i++) E.settleRanked(fw, a, false); // 150 points: on the buffer
  assert.equal(a.league, 1);
  E.settleRanked(fw, a, false);
  assert.equal(a.league, 0); assert.equal(a.demotions, 1);
});

test('Cup expectation matches a count of every bracket result', () => {
  const cup = fw.cups[0]; // 16 teams: 4 wins for 2,500, lose the final 750, lose the semifinal 250
  const p = 0.5, hand = p ** 4 * 2500 + p ** 3 * (1 - p) * 750 + p ** 2 * (1 - p) * 250 - 250;
  assert.ok(Math.abs(E.cupExpectation(cup, p).net - hand) < 1e-9);
  assert.deepEqual(E.cupPool(cup), { collected: 4000, paid: 2500 + 750 + 2 * 250 });
});

test('Recommended cups never pay out more than they collect', () => {
  for (const c of files.recommended.cups) { const p = E.cupPool(c); assert.ok(p.paid <= p.collected, c.name); }
});

test('Recommended cups pay the same or more for a better place', () => {
  for (const c of files.recommended.cups) assert.deepEqual([...c.prizes].sort((a, b) => b - a), c.prizes);
});

for (const [name, cfg] of Object.entries(files)) {
  test(`${name}: every Coin is accounted for after every match`, () => {
    for (const style of Object.keys(E.STYLES)) for (const winRate of [0.45, 0.8]) for (let seed = 0; seed < 5; seed++) {
      const h = E.runCareer(cfg, { winRate, style, perDay: 5 }, seed);
      assert.equal(h.length, 1000);
      for (const s of h) {
        assert.equal(cfg.startCoins + s.earned - s.spent, s.balance);
        assert.ok(s.balance >= 0); assert.ok(s.upgrades <= 14 * (s.level - 1)); assert.ok(s.cupNet === s.cupPrizes || s.cupsPlayed > 0);
      }
    }
  });

  test(`${name}: attributes stay whole, never fall, never pass their ceiling, and teams start at 62`, () => {
    const rng = E.makeRandom(9), rich = Object.assign({}, cfg, { startCoins: 1e9 }), a = E.newAccount(rich, rng);
    assert.ok(Math.abs(E.teamOverall(a.roster) - 62) < 0.02);
    const before = a.roster.map(p => p.values.slice());
    a.level = 200; E.spend(rich, a);
    a.roster.forEach((p, i) => p.values.forEach((v, j) => {
      assert.equal(v, p.caps[j]); assert.ok(Number.isInteger(before[i][j]) && before[i][j] <= v);
    }));
    assert.ok(Math.abs(E.teamOverall(a.roster) - 98.2) < 0.1);
  });

  test(`${name}: fixed win rates come out at the rate asked for`, () => {
    for (const w of [0.5, 0.8]) {
      const r = E.runGroup(cfg, { winRate: w, style: 'ranked', perDay: 5 }, 40, [1000], 3)[0];
      assert.ok(Math.abs(r.wins / 1000 - w) < 0.01, `${r.wins}`);
    }
  });

  test(`${name}: same seed, same result`, () => {
    const o = { winRate: 0.6, style: 'mix', perDay: 5 };
    assert.deepEqual(E.runCareer(cfg, o, 4), E.runCareer(cfg, o, 4));
  });

  test(`${name}: player base conserves Coins and splits wins evenly`, () => {
    const r = E.runPopulation(cfg, { players: 200, rounds: 100 }, 2), last = r.history[r.history.length - 1];
    assert.ok(Math.abs(cfg.startCoins + last.minted - last.burned - last.balance - 0) < 1e-6 + startSpend(cfg, r));
    let wins = 0, played = 0;
    for (const p of r.players) { wins += p.wins; played += p.matches; assert.ok(p.coins >= 0); }
    assert.equal(wins * 2, played);
  });
}
// Upgrades bought before the first round are not part of the round flow.
function startSpend(cfg, r) { return Math.abs(r.players.reduce((s, p) => s + cfg.startCoins + p.earned - p.fees - p.upgradeSpend - p.coins, 0)); }
