#!/usr/bin/env node
/*
 * Runs every player type and play style through 1,000 matches and writes the tables in results/.
 *   node run.js                    both settings files, 400 owners each
 *   node run.js --runs 50          quicker
 *   node run.js --settings my.json one settings file of your own
 */
const fs = require('fs'), path = require('path'), { spawn } = require('child_process'), E = require('./economy.js');
const args = process.argv.slice(2), opt = (k, d) => { const i = args.indexOf('--' + k); return i < 0 ? d : args[i + 1]; };
const runs = +opt('runs', 400), own = opt('settings', '');
const files = own ? [own] : ['settings/framework.json', 'settings/recommended.json'].map(f => path.join(__dirname, f));
const out = path.join(__dirname, 'results');
fs.mkdirSync(out, { recursive: true });

const COLUMNS = [
  ['Coins earned', 'earned'], ['Coins spent', 'spent'], ['Entry fees', 'fees'], ['Spent on upgrades', 'upgradeSpend'],
  ['Balance (average)', 'balance'], ['Balance low 10%', 'balanceLow'], ['Balance middle', 'balanceMid'], ['Balance high 10%', 'balanceHigh'],
  ['XP each starter', 'xp'], ['Player level', 'level'], ['Upgrades bought', 'upgrades'], ['Attribute points gained', 'attributePoints'],
  ['Upgrades unlocked, not bought', 'waiting'], ['Team overall', 'overall'], ['Overall low 10%', 'overallLow'], ['Overall high 10%', 'overallHigh'],
  ['Promotions', 'promotions'], ['Demotions', 'demotions'], ['Cups entered', 'cupsPlayed'], ['Cups won', 'cupsWon'],
  ['Cup prizes', 'cupPrizes'], ['Cup profit', 'cupNet'], ['Could not afford Ranked', 'blocked']
];
const round = v => Math.abs(v) >= 1000 ? Math.round(v) : Math.round(v * 10) / 10;

// Each settings file runs in its own process, side by side.
if (files.length > 1) {
  for (const f of files) spawn(process.execPath, [__filename, '--runs', runs, '--settings', f], { stdio: 'inherit' })
    .on('exit', code => { if (code) process.exitCode = code; });
} else for (const file of files) {
  const cfg = JSON.parse(fs.readFileSync(file, 'utf8')), tag = path.basename(file, '.json'), rows = [];
  const all = { groups: {}, population: null };
  for (const [pk, profile] of Object.entries(E.PROFILES)) for (const [sk, style] of Object.entries(E.STYLES)) {
    const at = [...new Set([1, 10, ...E.CHECKPOINTS, 150, 200, 300, 400, 600, 700, 800, 900])].sort((a, b) => a - b);
    const g = E.runGroup(cfg, { winRate: profile.winRate, perDay: profile.perDay, style: sk }, runs, at, 1);
    all.groups[pk + '/' + sk] = g;
    for (const r of g.filter(r => E.CHECKPOINTS.includes(r.matches))) {
      const league = r.leagues.indexOf(Math.max(...r.leagues));
      rows.push([profile.label, style.label, r.matches, Math.round(E.targetAt(r.matches) * 10) / 10,
        ...COLUMNS.map(c => round(r[c[1]])), cfg.leagues[league].name]);
    }
  }
  const head = ['Player', 'Plays', 'Matches', 'Target overall', ...COLUMNS.map(c => c[0]), 'Most common league'];
  fs.writeFileSync(path.join(out, tag + '.csv'), [head, ...rows].map(r => r.map(v => /,/.test(v) ? `"${v}"` : v).join(',')).join('\n') + '\n');

  const pop = E.runPopulation(cfg, { players: 1000, rounds: 1000 }, 1);
  const rates = pop.players.filter(p => p.rankedPlayed > 100).map(p => p.rankedWins / p.rankedPlayed).sort((a, b) => a - b);
  all.population = { history: pop.history, rankedWinRates: rates.map(x => +x.toFixed(3)) };
  const h2 = ['Round', 'Coins created per player', 'Coins removed per player', 'Average balance', 'Middle balance', 'Share held by richest 10%',
    'Overall low 10%', 'Overall middle', 'Overall high 10%', ...cfg.leagues.map(l => l.name + ' share')];
  fs.writeFileSync(path.join(out, tag + '_population.csv'), [h2, ...pop.history.map(h => [h.round, round(h.minted), round(h.burned), round(h.balance),
    round(h.coinsMedian), h.coinsTop10Share.toFixed(3), h.overallLow.toFixed(1), h.overall.toFixed(1), h.overallHigh.toFixed(1),
    ...h.leagues.map(x => x.toFixed(3))])].map(r => r.join(',')).join('\n') + '\n');
  fs.writeFileSync(path.join(out, tag + '.json'), JSON.stringify(all, (k, v) => typeof v === 'number' ? Math.round(v * 1000) / 1000 : v));
  console.log(`${cfg.name}: ${rows.length} rows, ${runs} owners each -> results/${tag}.csv`);
}
