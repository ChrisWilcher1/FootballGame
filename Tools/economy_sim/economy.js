/*
 * FootballGame economy simulator. Standalone: it reads nothing from the game and the game reads nothing from it.
 * Runs the same in Node and in a browser page. All tunable numbers live in settings/*.json.
 */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.Economy = factory();
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  const CHECKPOINTS = [25, 50, 100, 250, 500, 1000];
  const TARGETS = [[0, 62], [50, 71], [100, 76], [150, 81], [250, 85], [500, 90], [1000, 94]];

  // The attributes behind each position's overall (RosterFactory.KeyRatings, commit 6518b0b), with a new
  // player's values at team strength 62 and each attribute's ceiling (speed uses RosterFactory.SpeedBand).
  const POSITIONS = {
    QB: { count: 1, attrs: { ACC: [66, 99], PWR: [67, 99], AWR: [64, 99], CMP: [62, 99], SPD: [59, 78] } },
    RB: { count: 1, attrs: { SPD: [80, 96], ACL: [81, 99], AGI: [79, 99], BTK: [64, 99], CAR: [68, 99] } },
    WR: { count: 2, attrs: { SPD: [81, 98], CTH: [68, 99], RTE: [66, 99], AGI: [79, 99], JMP: [72, 99] } },
    OL: { count: 3, attrs: { STR: [72, 99], PBK: [66, 99], RBK: [64, 99], AWR: [60, 99] } },
    DL: { count: 2, attrs: { STR: [72, 99], PRS: [64, 99], BSH: [64, 99], TAK: [64, 99], ACL: [66, 99] } },
    LB: { count: 2, attrs: { TAK: [68, 99], SPD: [72, 89], ZCV: [58, 99], AWR: [62, 99], BSH: [58, 99] } },
    CB: { count: 2, attrs: { SPD: [82, 97], MCV: [66, 99], ZCV: [62, 99], AGI: [80, 99], CTH: [44, 99] } },
    S: { count: 1, attrs: { SPD: [78, 93], ZCV: [66, 99], TAK: [62, 99], AWR: [62, 99], MCV: [56, 99] } }
  };

  const STYLES = {
    ranked: { label: 'Ranked first', ranked: 0.8, unranked: 0.2, cup: 0 },
    unranked: { label: 'Unranked first', ranked: 0.2, unranked: 0.8, cup: 0 },
    cups: { label: 'Tournaments first', ranked: 0, unranked: 0.2, cup: 0.8 },
    mix: { label: 'Mix of all three', ranked: 0.45, unranked: 0.4, cup: 0.15 }
  };

  const PROFILES = {
    casual: { label: 'Casual (45%)', winRate: 0.45, perDay: 3 },
    w50: { label: '50% wins', winRate: 0.5, perDay: 5 },
    w60: { label: '60% wins', winRate: 0.6, perDay: 5 },
    w70: { label: '70% wins', winRate: 0.7, perDay: 5 },
    w80: { label: '80% wins', winRate: 0.8, perDay: 5 }
  };

  /** Seeded random numbers (mulberry32), so every run can be repeated exactly. */
  function makeRandom(seed) {
    let a = seed >>> 0;
    return function () {
      a = (a + 0x6D2B79F5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }

  function targetAt(match) {
    for (let i = 1; i < TARGETS.length; i++) {
      const [m1, o1] = TARGETS[i], [m0, o0] = TARGETS[i - 1];
      if (match <= m1) return o0 + (o1 - o0) * (match - m0) / (m1 - m0);
    }
    return TARGETS[TARGETS.length - 1][1];
  }

  /** Price of one upgrade on an attribute at this value. Values under 60 use the lowest band. */
  function priceOf(cfg, value) {
    for (const [top, price] of cfg.upgradePrices) if (value <= top) return price;
    return Infinity;
  }

  function xpForLevel(cfg, level) {
    for (const [top, xp] of cfg.xpPerLevel) if (level <= top) return xp;
    return Infinity;
  }

  function newRoster(cfg, rng) {
    const players = [];
    for (const [position, def] of Object.entries(POSITIONS)) {
      for (let n = 0; n < def.count; n++) {
        const names = Object.keys(def.attrs);
        players.push({
          position, names,
          values: names.map(k => def.attrs[k][0] + Math.round(rng() * 6 - 3)),
          caps: names.map(k => def.attrs[k][1]),
          used: 0, wanted: -1
        });
      }
    }
    // Shift the whole roster to the starting overall, keeping whole numbers: everyone moves by the same amount,
    // then single points come off random attributes until the team is on the mark.
    const shift = Math.ceil(cfg.startOverall - teamOverall(players));
    for (const p of players) p.values = p.values.map((v, i) => Math.min(p.caps[i], v + shift));
    while (teamOverall(players) > cfg.startOverall + 0.005) {
      const p = players[Math.floor(rng() * players.length)];
      p.values[Math.floor(rng() * p.values.length)]--;
    }
    return players;
  }

  function playerOverall(p) {
    let s = 0;
    for (const v of p.values) s += v;
    return s / p.values.length;
  }

  function teamOverall(players) {
    let s = 0;
    for (const p of players) s += playerOverall(p);
    return s / players.length;
  }

  function newAccount(cfg, rng, options) {
    const o = options || {};
    return {
      rng, perDay: o.perDay || 5, picks: o.picks || 'random', reserveCups: !!o.reserveCups, reserveRanked: o.reserveRanked !== false, savings: 0,
      reserveFees: o.reserveFees === undefined ? 10 : o.reserveFees, saveUntil: o.saveUntil || 0,
      roster: newRoster(cfg, rng), coins: cfg.startCoins,
      earned: 0, fees: 0, upgradeSpend: 0, cupPrizes: 0, cupFees: 0, cupsPlayed: 0, cupsWon: 0,
      upgrades: 0, attributePoints: 0, xp: 0, xpInLevel: 0, level: 1,
      points: 0, league: 0, bestLeague: 0, promotions: 0, demotions: 0,
      matches: 0, wins: 0, day: 0, coinWinsToday: 0, blocked: 0, lastCupDay: cfg.cups.map(() => -1e9), nextUpgrade: -1
    };
  }

  function earn(a, coins) { a.coins += coins; a.earned += coins; }
  function payFee(a, coins) { a.coins -= coins; a.fees += coins; }

  function gainXp(cfg, a, xp) {
    a.xp += xp; a.xpInLevel += xp;
    while (a.xpInLevel >= xpForLevel(cfg, a.level)) { a.xpInLevel -= xpForLevel(cfg, a.level); a.level++; }
  }

  /** Records one finished match: win count, day, match XP and career milestones. */
  function finishMatch(cfg, a, won) {
    a.matches++;
    if (won) a.wins++;
    gainXp(cfg, a, won ? cfg.xp.win : cfg.xp.loss);
    for (const [at, xp] of cfg.milestoneXp) if (at === a.matches) gainXp(cfg, a, xp);
    const day = Math.floor(a.matches / a.perDay);
    if (day !== a.day) { a.day = day; a.coinWinsToday = 0; }
  }

  function settleUnranked(cfg, a, won) {
    if (won && a.coinWinsToday < cfg.unranked.dailyWinCap) { a.coinWinsToday++; earn(a, cfg.unranked.win); }
    finishMatch(cfg, a, won);
  }

  /** Both sides pay the entry first; the winner gets the listed payout, which includes his own entry. */
  function settleRanked(cfg, a, won) {
    const league = cfg.leagues[a.league];
    payFee(a, league.entry);
    if (won) earn(a, league.payout);
    a.points = Math.max(0, a.points + (won ? cfg.winPoints : -league.lossPoints));
    const up = cfg.leagues[a.league + 1];
    if (up && a.points >= up.at) { a.league++; a.promotions++; a.bestLeague = Math.max(a.bestLeague, a.league); }
    else if (a.league > 0 && a.points < league.at - cfg.demotionBuffer) { a.league--; a.demotions++; }
    finishMatch(cfg, a, won);
  }

  /** Prize for a cup: place 0 champion, 1 runner-up, 2 semifinalist, 3 quarterfinalist. */
  function cupPrize(cup, place) { return cup.prizes[place] || 0; }

  function enterCup(cfg, a, index) {
    const cup = cfg.cups[index];
    payFee(a, cup.entry); a.cupFees += cup.entry; a.cupsPlayed++;
    a.lastCupDay[index] = a.day;
    gainXp(cfg, a, cfg.xp.cupEntry);
  }

  function finishCup(cfg, a, index, place) {
    const prize = cupPrize(cfg.cups[index], place);
    earn(a, prize); a.cupPrizes += prize;
    if (a.reserveCups && prize > 0) a.savings = a.coins / 2;
    if (place === 0) { a.cupsWon++; gainXp(cfg, a, cfg.xp.cupChampion); }
  }

  /** The dearest cup that is open to him and costs no more than a quarter of his balance; -1 for none. */
  function pickCup(cfg, a) {
    for (let i = cfg.cups.length - 1; i >= 0; i--) {
      const cup = cfg.cups[i];
      if (a.league < cup.minLeague || cup.entry > a.coins * 0.25) continue;
      if (a.day - a.lastCupDay[i] < cup.everyDays) continue;
      return i;
    }
    return -1;
  }

  /** Spends Coins on unlocked upgrades, cheapest first, keeping enough back to go on playing. */
  function spend(cfg, a) {
    let reserve = a.reserveRanked ? a.reserveFees * cfg.leagues[a.league].entry : 0;
    // A tournament player always keeps four Weekend entries, and half of each prize for bigger cups.
    a.savings = Math.min(a.savings, a.coins);
    if (a.reserveCups) reserve = Math.max(reserve, 4 * cfg.cups[0].entry, a.savings);
    reserve = Math.max(reserve, a.saveUntil);
    let sharedLeft = cfg.xpMode === 'shared' ? a.level - 1 - a.upgrades : Infinity;
    for (;;) {
      let best = null, bestPrice = Infinity;
      for (const p of a.roster) {
        if (cfg.xpMode === 'shared' ? sharedLeft <= 0 : p.used >= a.level - 1) continue;
        if (p.wanted < 0) p.wanted = chooseUpgrade(cfg, a, p);
        if (p.wanted < 0) continue;
        const price = priceOf(cfg, p.values[p.wanted]);
        if (price < bestPrice) { bestPrice = price; best = p; }
      }
      a.nextUpgrade = best ? bestPrice : -1;
      if (!best || a.coins - bestPrice < reserve) return;
      const before = best.values[best.wanted];
      best.values[best.wanted] = Math.min(best.caps[best.wanted], before + cfg.upgradeStep);
      a.attributePoints += best.values[best.wanted] - before;
      best.wanted = -1; best.used++; a.upgrades++; sharedLeft--;
      a.coins -= bestPrice; a.upgradeSpend += bestPrice;
    }
  }

  /** A level offers two different attributes below their ceiling; the player keeps one. */
  function chooseUpgrade(cfg, a, p) {
    const open = [];
    for (let i = 0; i < p.values.length; i++) if (p.values[i] < p.caps[i]) open.push(i);
    if (!open.length) return -1;
    const first = open.splice(Math.floor(a.rng() * open.length), 1)[0];
    if (!open.length) return first;
    const second = open[Math.floor(a.rng() * open.length)];
    if (a.picks === 'cheapest') return priceOf(cfg, p.values[second]) < priceOf(cfg, p.values[first]) ? second : first;
    return first; // two random offers and a free choice between them is one random pick
  }

  function snapshot(a) {
    return {
      earned: a.earned, spent: a.fees + a.upgradeSpend, fees: a.fees, upgradeSpend: a.upgradeSpend, balance: a.coins,
      xp: a.xp, level: a.level, upgrades: a.upgrades, attributePoints: a.attributePoints, overall: teamOverall(a.roster),
      league: a.league, promotions: a.promotions, demotions: a.demotions,
      cupsPlayed: a.cupsPlayed, cupsWon: a.cupsWon, cupNet: a.cupPrizes - a.cupFees, cupPrizes: a.cupPrizes,
      wins: a.wins, blocked: a.blocked, waiting: 14 * (a.level - 1) - a.upgrades
    };
  }

  /** One owner who wins at a fixed rate, for `matches` matches. Returns a snapshot after every match. */
  function runCareer(cfg, options, seed) {
    const rng = makeRandom(seed), style = STYLES[options.style];
    const a = newAccount(cfg, rng, {
      perDay: options.perDay, picks: options.picks, reserveFees: options.reserveFees, saveUntil: options.saveUntil, reserveCups: style.cup > 0.5, reserveRanked: style.ranked > 0
    });
    const total = options.matches || 1000, played = { ranked: 0, unranked: 0, cup: 0 }, history = [];
    const note = () => { if (a.matches <= total) history.push(snapshot(a)); };
    spend(cfg, a);
    while (a.matches < total) {
      // Play whichever mode is furthest behind its share of matches.
      let mode = 'unranked', most = -Infinity;
      for (const m of ['ranked', 'unranked', 'cup']) {
        const behind = style[m] * (a.matches + 1) - played[m];
        if (style[m] > 0 && behind > most) { most = behind; mode = m; }
      }
      if (mode === 'cup') {
        const c = pickCup(cfg, a);
        if (c < 0) mode = style.ranked > 0 ? 'ranked' : 'unranked';
        else {
          enterCup(cfg, a, c);
          const rounds = Math.log2(cfg.cups[c].field);
          let place = 0;
          for (let r = 0; r < rounds; r++) {
            const won = rng() < options.winRate;
            finishMatch(cfg, a, won); played.cup++;
            if (!won || r === rounds - 1) { place = won ? 0 : rounds - r; finishCup(cfg, a, c, place); }
            spend(cfg, a); note();
            if (!won) break;
          }
          continue;
        }
      }
      if (mode === 'ranked' && a.coins < cfg.leagues[a.league].entry) { a.blocked++; mode = 'unranked'; }
      const won = rng() < options.winRate;
      if (mode === 'ranked') settleRanked(cfg, a, won); else settleUnranked(cfg, a, won);
      played[mode]++;
      spend(cfg, a); note();
    }
    return history;
  }

  function quantile(sorted, q) {
    const i = (sorted.length - 1) * q, lo = Math.floor(i), hi = Math.ceil(i);
    return sorted[lo] + (sorted[hi] - sorted[lo]) * (i - lo);
  }

  /** Many owners of one kind: average, 10th and 90th percentile of every number at the asked-for matches. */
  function runGroup(cfg, options, runs, at, seed) {
    const points = at || CHECKPOINTS, sums = points.map(() => []);
    for (let r = 0; r < runs; r++) {
      const h = runCareer(cfg, options, (seed || 1) * 100003 + r * 7919);
      points.forEach((m, i) => sums[i].push(h[m - 1]));
    }
    return points.map((m, i) => {
      const row = { matches: m, leagues: cfg.leagues.map(() => 0) };
      for (const k of Object.keys(sums[i][0])) {
        const v = sums[i].map(s => s[k]).sort((x, y) => x - y);
        row[k] = v.reduce((x, y) => x + y, 0) / v.length;
        row[k + 'Low'] = quantile(v, 0.1); row[k + 'Mid'] = quantile(v, 0.5); row[k + 'High'] = quantile(v, 0.9);
      }
      for (const s of sums[i]) row.leagues[s.league] += 1 / runs;
      return row;
    });
  }

  /**
   * A closed player base that plays itself, so win rates come from skill, upgrades and matchmaking instead of being
   * fixed. Chance to win follows the measured games: about 61% with a 2-point better team, 71% with 4.
   */
  function runPopulation(cfg, options, seed) {
    const o = Object.assign({ players: 1000, rounds: 1000, skillSpread: 4, perPoint: 0.24 }, options), rng = makeRandom(seed || 1);
    const gauss = () => Math.sqrt(-2 * Math.log(1 - rng())) * Math.cos(2 * Math.PI * rng());
    const all = [];
    for (let i = 0; i < o.players; i++) {
      const a = newAccount(cfg, rng, { perDay: 5 });
      a.skill = gauss() * o.skillSpread; a.rankedShare = rng() * 0.9; a.cupFan = rng() < 0.4;
      a.rating = 1000; a.casualRating = 1000; a.power = teamOverall(a.roster); a.rankedPlayed = 0; a.rankedWins = 0;
      all.push(a); spend(cfg, a);
    }
    const flow = { minted: 0, burned: 0 }, history = [];
    const wins = (x, y) => rng() < 1 / (1 + Math.exp(-o.perPoint * (x.power + x.skill - y.power - y.skill)));
    const pairUp = (list, key) => {
      const s = list.map(a => [a[key] + rng() * 60, a]).sort((x, y) => x[0] - y[0]).map(x => x[1]);
      return s;
    };
    const elo = (x, y, key) => {
      const e = 1 / (1 + Math.pow(10, (y[key] - x[key]) / 400)); x[key] += 24 * (1 - e); y[key] -= 24 * (1 - e);
    };
    for (let round = 1; round <= o.rounds; round++) {
      const before = all.map(a => a.earned), spentBefore = all.map(a => a.fees + a.upgradeSpend);
      let free = [];
      const byLeague = cfg.leagues.map(() => []);
      for (const a of all) {
        if (rng() < a.rankedShare && a.coins >= cfg.leagues[a.league].entry) byLeague[a.league].push(a); else free.push(a);
      }
      for (const list of byLeague) {
        const s = pairUp(list, 'rating');
        if (s.length % 2) free.push(s.pop());
        for (let i = 0; i < s.length; i += 2) {
          const [w, l] = wins(s[i], s[i + 1]) ? [s[i], s[i + 1]] : [s[i + 1], s[i]];
          settleRanked(cfg, w, true); settleRanked(cfg, l, false); elo(w, l, 'rating');
          w.rankedPlayed++; l.rankedPlayed++; w.rankedWins++;
        }
      }
      free = pairUp(free, 'casualRating');
      for (let i = 0; i + 1 < free.length; i += 2) {
        const [w, l] = wins(free[i], free[i + 1]) ? [free[i], free[i + 1]] : [free[i + 1], free[i]];
        settleUnranked(cfg, w, true); settleUnranked(cfg, l, false); elo(w, l, 'casualRating');
      }
      if (round % 10 === 0) {
        const entries = cfg.cups.map(() => []);
        for (const a of all) if (a.cupFan) { const c = pickCup(cfg, a); if (c >= 0) entries[c].push(a); }
        entries.forEach((list, c) => {
          const field = cfg.cups[c].field;
          list.sort((x, y) => x.rating - y.rating);
          for (let i = 0; i + field <= list.length; i += field) {
            let left = list.slice(i, i + field);
            for (const a of left) enterCup(cfg, a, c);
            for (let place = Math.log2(field); left.length > 1; place--) {
              const next = [];
              for (let j = 0; j < left.length / 2; j++) {
                const x = left[j], y = left[left.length - 1 - j], [w, l] = wins(x, y) ? [x, y] : [y, x];
                finishMatch(cfg, w, true); finishMatch(cfg, l, false); finishCup(cfg, l, c, place); next.push(w);
              }
              left = next;
            }
            finishCup(cfg, left[0], c, 0);
          }
        });
      }
      all.forEach((a, i) => {
        spend(cfg, a); a.power = teamOverall(a.roster);
        flow.minted += a.earned - before[i]; flow.burned += a.fees + a.upgradeSpend - spentBefore[i];
      });
      if (round % 25 === 0 || round === 1) {
        const coins = all.map(a => a.coins).sort((x, y) => x - y), power = all.map(a => a.power).sort((x, y) => x - y);
        const sum = coins.reduce((x, y) => x + y, 0);
        history.push({
          round, minted: flow.minted / o.players, burned: flow.burned / o.players, balance: sum / o.players,
          coinsMedian: quantile(coins, 0.5), coinsTop10Share: coins.slice(-Math.ceil(coins.length / 10)).reduce((x, y) => x + y, 0) / Math.max(1, sum),
          overallLow: quantile(power, 0.1), overall: quantile(power, 0.5), overallHigh: quantile(power, 0.9),
          leagues: cfg.leagues.map((_, i) => all.filter(a => a.league === i).length / o.players)
        });
      }
    }
    return { history, players: all };
  }

  /** Coins one Ranked match creates (positive) or destroys (negative) across both players. */
  function mintedPerRanked(league) { return league.payout - 2 * league.entry; }
  function breakEvenWinRate(league) { return league.entry / league.payout; }
  function rankedNet(league, winRate) { return winRate * league.payout - league.entry; }

  /** Expected cup prize money minus entry for a fixed win rate, and the matches it takes on average. */
  function cupExpectation(cup, winRate) {
    const rounds = Math.log2(cup.field);
    let value = -cup.entry, matches = 0;
    for (let r = 0; r < rounds; r++) {
      const reach = Math.pow(winRate, r); matches += reach;
      value += reach * (1 - winRate) * cupPrize(cup, rounds - r);
    }
    return { net: value + Math.pow(winRate, rounds) * cupPrize(cup, 0), matches };
  }

  /** All prize money of a full field, compared with the entries it collects. */
  function cupPool(cup) {
    let paid = cupPrize(cup, 0);
    for (let place = 1; place <= Math.log2(cup.field); place++) paid += cupPrize(cup, place) * Math.pow(2, place - 1);
    return { collected: cup.field * cup.entry, paid };
  }

  return {
    CHECKPOINTS, TARGETS, POSITIONS, STYLES, PROFILES, makeRandom, targetAt, priceOf, xpForLevel, newRoster, playerOverall, teamOverall,
    newAccount, settleRanked, settleUnranked, enterCup, finishCup, finishMatch, gainXp, spend, runCareer, runGroup, runPopulation,
    mintedPerRanked, breakEvenWinRate, rankedNet, cupExpectation, cupPool
  };
});
