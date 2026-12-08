/* Generates Assets/_Project/Tests/EditMode/Golden/GoldenData.cs from the reference JavaScript engine.
   Run: node Reference/golden/make_golden.js   (reads Reference/js-engine, a read-only copy of the original game's files)
   The C# simulation must reproduce these numbers. Nothing here changes the original JavaScript project. */
'use strict';
const fs = require('fs'), path = require('path'), vm = require('vm');
const ENG = path.join(__dirname, '..', 'js-engine');
const Physics = require(path.join(ENG, 'physics.js'));
const Attr = require(path.join(ENG, 'attributes.js'));
const OUT = path.join(__dirname, '..', '..', 'Assets', '_Project', 'Tests', 'EditMode', 'Golden', 'GoldenData.cs');

const f = v => { if (!isFinite(v)) throw new Error('non-finite ' + v); return Number(v).toPrecision(17); };
const arr = a => '{ ' + a.map(f).join(', ') + ' }';

// ---------- RNG (same algorithm as the game's GameRNG) ----------
function rng(seed) { let s = seed >>> 0; return () => { let a = s = (s + 0x6D2B79F5) | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const seeds = [1, 12345, 3735928559, 42];
const rngVals = seeds.map(s => { const r = rng(s); return Array.from({ length: 16 }, r); });

// ---------- athletes ----------
const ATH = [
  { name: 'QB', R: { ACC: 80, PWR: 82, SPD: 70, AGI: 68, AWR: 78 } },
  { name: 'RB', R: { SPD: 88, ACL: 88, AGI: 86, STR: 72, CAR: 80, BTK: 80, VIS: 78, AWR: 72 }, traits: ['Excellent Ball Carrier'] },
  { name: 'WR', R: { SPD: 90, ACL: 89, AGI: 87, CTH: 80, RTE: 79, REL: 77, JMP: 82, AWR: 72 }, traits: ['Strong Hands'] },
  { name: 'OL', R: { STR: 86, RBK: 78, PBK: 78, AWR: 74, AGI: 58 } },
  { name: 'DL', R: { SPD: 72, ACL: 78, AGI: 68, STR: 88, TAK: 76, AWR: 72, MCV: 30, ZCV: 34, PRS: 78, BSH: 78 } },
  { name: 'LB', R: { SPD: 80, ACL: 82, AGI: 76, STR: 76, TAK: 84, AWR: 76, MCV: 58, ZCV: 64, PRS: 58, BSH: 68 }, traits: ['Big Hitter'] },
  { name: 'CB', R: { MCV: 76, ZCV: 72, SPD: 88, AWR: 72, TAK: 60, AGI: 88 } },
  { name: 'S_tired', R: { MCV: 62, ZCV: 76, SPD: 85, AWR: 76, TAK: 76, AGI: 82 }, fat: 0.55 },
  { name: 'WR_hurt', R: { SPD: 84, ACL: 85, AGI: 80, CTH: 66, RTE: 70, REL: 64, JMP: 74, AWR: 60 }, hurt: true, traits: ['Fumble Prone'] },
  { name: 'Slow', R: { SPD: 42, AGI: 45, AWR: 40, STR: 50 }, fat: 0.8 },
  { name: 'Elite', R: { SPD: 99, ACL: 99, AGI: 99, AWR: 99, STR: 95, TAK: 95, BTK: 95, CAR: 95, CTH: 95 } }
];
const P = a => ({ R: a.R, fat: a.fat == null ? 1 : a.fat, hurt: !!a.hurt, traits: a.traits || [] });
const KEYS = ['ACC','PWR','SPD','ACL','AGI','AWR','STR','CAR','BTK','VIS','CTH','RTE','REL','JMP','RBK','PBK','MCV','ZCV','TAK','PRS','BSH','KPW','KAC','STA','RCT','CMP'];
const TRAIT = { 'Clutch': 'Clutch', 'High Motor': 'HighMotor', 'Strong Hands': 'StrongHands', 'Quick Release': 'QuickRelease', 'Big Hitter': 'BigHitter', 'Injury Prone': 'InjuryProne', 'Fumble Prone': 'FumbleProne', 'Excellent Ball Carrier': 'ExcellentBallCarrier' };

// Metric list. The C# test computes the same list in the same order (GoldenTests.AttributeMetrics).
function metrics(a, opp) {
  const p = P(a), o = P(opp), cpu = { cpu: true };
  const m = [];
  for (const k of KEYS) m.push(Attr.raw(p, k));
  for (const k of KEYS) m.push(Attr.eff(p, k, {}));
  m.push(Attr.move.topSpeed(p), Attr.move.topSpeed(p, { carrying: true }), Attr.move.accelMult(p), Attr.move.accel(p), Attr.move.decel(p));
  m.push(Attr.move.turnRate(p, 0), Attr.move.turnRate(p, 5), Attr.move.cutKeep(p, Math.PI / 2), Attr.move.cutKeep(p, Math.PI / 4), Attr.move.lateral(p), Attr.move.backpedal(p));
  m.push(Attr.mind.recognize(p, {}), Attr.mind.recognize(p, cpu), Attr.mind.react(p, {}), Attr.mind.zoneReact(p, {}), Attr.mind.zoneRange(p, {}));
  m.push(Attr.mind.biteTime(p, 0.3, {}), Attr.mind.biteTime(p, 0.9, cpu), Attr.mind.noise(p, {}), Attr.mind.noise(p, cpu), Attr.mind.misread(p, {}));
  m.push(Attr.pass.velocity(p, 'touch'), Attr.pass.velocity(p, 'bullet'), Attr.pass.velocity(p, 'lob'), Attr.pass.maxDistance(p));
  m.push(Attr.pass.error(p, { dist: 20, type: 'touch', pressure: 0, moving: 0 }), Attr.pass.error(p, { dist: 45, type: 'bullet', pressure: 0.7, moving: 4 }), Attr.pass.error(p, { dist: 65, type: 'lob', pressure: 0.2, moving: 0, clutch: true }));
  m.push(Attr.recv.chance(p, {}), Attr.recv.chance(p, { mode: 'poss' }), Attr.recv.chance(p, { mode: 'high', contested: true, def: o }), Attr.recv.chance(p, { bulletClose: true }));
  m.push(Attr.recv.intChance(p, {}), Attr.recv.intChance(p, { mode: 'high' }), Attr.recv.separation(p, o), Attr.recv.separation(p, null), Attr.recv.breakKeep(p), Attr.recv.precision(p), Attr.recv.pressDelay(p, o));
  m.push(Attr.contact.rushWin(p, o, false), Attr.contact.rushWin(p, o, true), Attr.contact.shedRate(p, o), Attr.contact.passHold(p, o, 0.5), Attr.contact.runDrive(p, o), Attr.contact.fumbleMult(p));
  m.push(Attr.vision.scanWeight(p), Attr.vision.cutbackSee(p), Attr.vision.readTime(p));
  return m;
}
const attrRows = ATH.map((a, i) => metrics(a, ATH[(i + 4) % ATH.length]));

// ---------- steering steps ----------
const steerCases = [];
{ const r = rng(777);
  for (let i = 0; i < 400; i++) {
    const s = [0, 0.5, 2, 4.5, 6.8][i % 5] * (0.6 + 0.8 * r()), h = r() * 2 * Math.PI, ws = [0, 0.03, 1.5, 5, 7.5][(i >> 2) % 5] * (0.5 + r()), wh = r() * 2 * Math.PI;
    const cap = { top: 6 + r() * 1.4, accel: 6 + r() * 4, decel: 8 + r() * 5, turn: 3 + r() * 9, cutKeep: 0.45 + r() * 0.4 };
    const vx = Math.sin(h) * s, vz = Math.cos(h) * s, wx = Math.sin(wh) * ws, wz = Math.cos(wh) * ws, dt = 1 / 60;
    const n = Physics.steer(vx, vz, wx, wz, cap, dt);
    steerCases.push([vx, vz, wx, wz, cap.top, cap.accel, cap.decel, cap.turn, cap.cutKeep, dt, n.vx, n.vz, n.cut]);
  } }

// ---------- tackle contest ----------
const TYPES = ['wrap', 'hit', 'dive'], MOVES = [null, 'juke', 'spin', 'stiff', 'truck'], KINDS = ['WRAP', 'ARM', 'HIT', 'DIVE', 'ANKLE', 'GANG'], WHYS = ['move', 'nopress', 'early', 'angle', 'ratings'];
const tackleCases = [];
{ const r = rng(2026);
  for (let i = 0; i < 300; i++) {
    const o = { qt: r(), passive: r() < 0.2, approach: r() * 2 - 1, squared: r() < 0.3, type: TYPES[i % 3], tak: 45 + r() * 54, btk: 45 + r() * 54, tWt: 0.85 + r() * 0.4, cWt: 0.85 + r() * 0.4, tSpd: r() * 8, cSpd: r() * 8, helpers: Math.floor(r() * 4), move: MOVES[Math.floor(i / 3) % 5], moveTired: r() < 0.25, cAgi: 50 + r() * 49, cStr: 50 + r() * 49, tStr: 50 + r() * 49, tSmall: r() < 0.3 };
    const t = Physics.tackleContest(o);
    tackleCases.push([o.qt, o.passive ? 1 : 0, o.approach, o.squared ? 1 : 0, TYPES.indexOf(o.type), o.tak, o.btk, o.tWt, o.cWt, o.tSpd, o.cSpd, o.helpers, MOVES.indexOf(o.move), o.moveTired ? 1 : 0, o.cAgi, o.cStr, o.tStr, o.tSmall ? 1 : 0,
      t.p, KINDS.indexOf(t.kind), WHYS.indexOf(t.why), t.moveE, t.wrongMove ? 1 : 0, t.skill,
      Physics.tackleWindow(o.tak, o.btk), Physics.bigHitOdds(o).p, Physics.hitPower(o), Physics.bigHitFumble(o.tSpd / 5, o.squared), Physics.stumbleTime(o.cAgi, o.cStr), Physics.fallForward(o.cWt, o.cSpd, o.tWt, o.tSpd, o.approach)]);
  } }

// ---------- collisions ----------
const collideCases = [];
{ const r = rng(99);
  for (let i = 0; i < 200; i++) {
    const a = { x: 0, z: 0, vx: r() * 14 - 7, vz: r() * 14 - 7, wt: 0.85 + r() * 0.4, str: 50 + r() * 49, face: r() < 0.2 ? null : r() * 6.2 - 3.1 };
    const d = r() * 0.9, ang = r() * 6.283;
    const b = { x: Math.sin(ang) * d, z: Math.cos(ang) * d, vx: r() * 14 - 7, vz: r() * 14 - 7, wt: 0.85 + r() * 0.4, str: 50 + r() * 49, face: r() < 0.2 ? null : r() * 6.2 - 3.1 };
    const c = Physics.collide(a, b);
    collideCases.push([a.x, a.z, a.vx, a.vz, a.wt, a.str, a.face == null ? 1 : 0, a.face == null ? 0 : a.face, b.x, b.z, b.vx, b.vz, b.wt, b.str, b.face == null ? 1 : 0, b.face == null ? 0 : b.face,
      c ? 1 : 0, ...(c ? [c.ax, c.az, c.bx, c.bz, c.avx, c.avz, c.bvx, c.bvz] : [0, 0, 0, 0, 0, 0, 0, 0])]);
  } }

// ---------- intercept point ----------
const interceptCases = [];
{ const r = rng(5);
  for (let i = 0; i < 120; i++) {
    const a = [r() * 40 - 20, r() * 40, r() * 14 - 7, r() * 14 - 7, r() * 40 - 20, r() * 40, 3 + r() * 5, 0.5 + r() * 2.5];
    const p = Physics.interceptPoint(...a);
    interceptCases.push([...a, p.x, p.z, p.t]);
  } }

// ---------- full drive() trajectories from movement.js (free steering, backpedal, turbo) ----------
function loadMovement() {
  const ctx = { Math, Object, Physics, Attr, console };
  ctx.window = {}; ctx.PI = Math.PI;
  ctx.clamp = (v, a, b) => Math.max(a, Math.min(b, v)); ctx.lerp = (a, b, t) => a + (b - a) * t;
  ctx.G = { phase: 'live', playT: 0 }; ctx.isAct = () => false; ctx.OFF = { QB: { x: 0, z: 25 } };
  ctx.feelTop = e => e.tbOn ? 1 + Physics.turboBoost(Attr.eff(e, 'SPD')) : 1;
  ctx.feelAcc = e => (e.tbOn ? 1 + Physics.TURBO.accel : 1) * (e.brk ? 1.3 : 1);
  vm.createContext(ctx);
  vm.runInContext(fs.readFileSync(path.join(ENG, 'movement.js'), 'utf8'), ctx);
  return ctx;
}
const MV = loadMovement();
const trajCases = []; // per scenario: athlete index, flags, then sampled states
const SCEN = [
  { ath: 1, name: 'RB sprint then hard cut', pedal: false, turboFrom: -1, z0: 20, inp: t => t < 1.2 ? [0, 1] : t < 2.0 ? [1, 0.2] : [-1, -0.3] },
  { ath: 2, name: 'WR weave with turbo', pedal: false, turboFrom: 0.5, z0: 20, inp: t => [Math.sin(t * 3), 1] },
  { ath: 6, name: 'CB backpedal then turn and run', pedal: true, turboFrom: -1, z0: 32, inp: t => t < 1.0 ? [0, 1] : t < 1.6 ? [0.8, 0.7] : [0, 1] },
  { ath: 4, name: 'DL start stop reverse', pedal: false, turboFrom: 1.0, z0: 26, inp: t => t < 0.8 ? [0, -1] : t < 1.3 ? [0, 0] : [0, 1] },
  { ath: 9, name: 'Slow lateral shuffle', pedal: true, turboFrom: -1, z0: 30, inp: t => [t < 1.5 ? 1 : -1, 0] },
  { ath: 10, name: 'Elite 360', pedal: false, turboFrom: 0.2, z0: 10, inp: t => [Math.sin(t * 2), Math.cos(t * 2)] }
];
for (const sc of SCEN) {
  const a = ATH[sc.ath];
  const e = Object.assign({ x: 0, z: sc.z0, vx: 0, vz: 0, face: 0, R: a.R, fat: a.fat == null ? 1 : a.fat, hurt: !!a.hurt, traits: a.traits || [], side: 'def' }, {});
  MV.resetEnt(e); e.x = 0; e.z = sc.z0; e.face = 0; e.pedal = sc.pedal; e.hipsOpen = false;
  MV.bodyCaps(e);
  const dt = 1 / 60, samples = [];
  for (let i = 0; i < 180; i++) {
    const t = i * dt; const [ix, iz] = sc.inp(t); const m = Math.hypot(ix, iz);
    e.tbOn = sc.turboFrom >= 0 && t >= sc.turboFrom;
    const top = e.cap.top, wx = m > 0 ? ix / Math.max(1, m) * top : 0, wz = m > 0 ? iz / Math.max(1, m) * top : 0;
    MV.drive(e, wx, wz, dt);
    e.x += e.vx * dt; e.z += e.vz * dt;
    if (e.faceAt != null) e.face = e.face + (((e.faceAt - e.face + Math.PI) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI) - Math.PI) * Math.min(1, dt * 9);
    if (i % 15 === 14) samples.push(e.x, e.z, e.vx, e.vz, e.hipsOpen ? 1 : 0);
  }
  trajCases.push({ sc, samples });
}

// ---------- write C# ----------
const athCs = ATH.map(a => {
  const sets = Object.entries(a.R).map(([k, v]) => `.Set(Rating.${k}, ${v})`).join('');
  const tr = (a.traits || []).map(t => 'Traits.' + TRAIT[t]).join(' | ') || 'Traits.None';
  return `            new Athlete { Ratings = new PlayerRatings()${sets}, Traits = ${tr}, Fatigue = ${f(a.fat == null ? 1 : a.fat)}, Injured = ${a.hurt ? 'true' : 'false'} }, // ${a.name}`;
}).join('\n');
const rows = (name, data) => `        public static readonly double[][] ${name} =\n        {\n${data.map(r => '            new double[] ' + arr(r) + ',').join('\n')}\n        };\n`;
const out = `// <auto-generated>
// Generated by Reference/golden/make_golden.js from the reference JavaScript engine. Do not edit by hand.
// </auto-generated>
using FootballGame.Sim.Players;

namespace FootballGame.Tests.Golden
{
    public static class GoldenData
    {
        public static readonly uint[] RngSeeds = { ${seeds.map(s => s + 'u').join(', ')} };
${rows('RngValues', rngVals)}
        public static Athlete[] Athletes() => new[]
        {
${athCs}
        };

        /// <summary>Index of the opponent used with athlete i in AttributeRows: (i + 4) % count.</summary>
        public const int OpponentOffset = 4;
${rows('AttributeRows', attrRows)}
        /// <summary>vx, vz, wx, wz, top, accel, decel, turn, cutKeep, dt, then expected vx, vz, cut.</summary>
${rows('SteerCases', steerCases)}
        /// <summary>18 inputs (see GoldenTests), then p, kind, why, moveE, wrongMove, skill, window, bigHitP, hitPower, bigHitFumble(tSpd/5, squared), stumble, fallForward.</summary>
${rows('TackleCases', tackleCases)}
        /// <summary>a(x, z, vx, vz, wt, str, faceNull, face), b(same), hit, then ax, az, bx, bz, avx, avz, bvx, bvz.</summary>
${rows('CollideCases', collideCases)}
        /// <summary>px, pz, vx, vz, dx, dz, sp, maxT, then x, z, t.</summary>
${rows('InterceptCases', interceptCases)}
        /// <summary>Scenario: athlete index, pedal, turbo start time (-1 = none), start z. Input functions live in GoldenTests.</summary>
        public static readonly double[][] TrajectorySetup =
        {
${trajCases.map(c => `            new double[] { ${c.sc.ath}, ${c.sc.pedal ? 1 : 0}, ${f(c.sc.turboFrom)}, ${c.sc.z0} }, // ${c.sc.name}`).join('\n')}
        };
        /// <summary>Every 15th tick (0.25 s) over 3 s: x, z, vx, vz, hipsOpen.</summary>
${rows('TrajectorySamples', trajCases.map(c => c.samples))}    }
}
`;
fs.mkdirSync(path.dirname(OUT), { recursive: true });
fs.writeFileSync(OUT, out);
console.log('wrote', OUT, out.length, 'bytes;', attrRows[0].length, 'attribute metrics per athlete');
