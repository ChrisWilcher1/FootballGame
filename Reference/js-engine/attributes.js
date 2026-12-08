/* Sunday Drive '99 - Player Attribute Impact System.
   One place where every rating turns into a gameplay number. Gameplay code asks this module
   "how fast", "how long to read", "how likely" and never does rating math itself.

   - Every formula reads from Attr.CONFIG, so balance is tuned here (or live: Attr.tune('throw.errBase', 0.3)).
   - Pure functions: no DOM, no Three.js, no dice. Callers roll the dice with the probabilities returned.
   - Context modifiers (fatigue, pressure, composure, difficulty) are applied in one consistent order:
       effective rating = rating + difficulty offset - fatigue drop - injury drop
   - Missing ratings fall back to sensible stand-ins (e.g. a QB has no Strength rating).
   Browser: window.Attr. Node: module.exports. */
(function (root) {
  'use strict';
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  /** Map a rating onto a range: r0 -> v0, r1 -> v1 (straight line, optional clamp to the ends). */
  const lin = (r, [r0, v0, r1, v1], clampEnds = true) => { let t = (r - r0) / (r1 - r0); if (clampEnds) t = clamp(t, -0.25, 1.25); return v0 + (v1 - v0) * t; };

  // ======================== CONFIG (tune here) ========================
  const CONFIG = {
    // stand-ins for ratings a position group doesn't carry
    fallback: {
      ACL: R => R.SPD != null ? R.SPD : (R.PBK != null ? 54 : 58), JMP: R => R.AGI != null ? Math.round((R.AGI + (R.SPD || 70)) / 2) - 6 : 66,
      STR: R => R.TAK != null ? Math.round((R.TAK + 60) / 2) : 60, AGI: () => 60, SPD: R => (R.PBK != null ? 54 : 58),  // linemen carry no Speed rating: 54, as before
      AWR: () => 65, RCT: R => R.AWR != null ? Math.round(R.AWR * 0.6 + (R.AGI || 65) * 0.4) : 65,
      CMP: R => R.AWR != null ? R.AWR : 68, CTH: R => R.CAR != null ? R.CAR : R.MCV != null ? Math.round((R.MCV + R.ZCV) / 2) - 10 : 50,  // backs catch with their Carrying rating, as before
      BTK: R => R.STR != null ? Math.round((R.STR + 60) / 2) : 62, TAK: () => 55, CAR: () => 65, VIS: R => R.AWR || 65,
      RTE: R => R.AGI != null ? R.AGI - 15 : 55, REL: R => R.STR != null ? Math.round((R.STR + (R.AGI || 60)) / 2) - 10 : 55,
      PBK: () => 50, RBK: () => 50, PRS: () => 50, BSH: R => R.STR != null ? R.STR - 15 : 50, MCV: () => 40, ZCV: () => 40,
      ACC: () => 48, PWR: () => 62, KPW: () => 60, KAC: () => 60, STA: () => 72
    },
    // Difficulty never changes a player's attributes. It changes CPU decision quality and recognition only:
    // read = awareness points added when recognizing / reading; noise = multiplier on judgment noise.
    difficulty: {
      ROOKIE: { rating: 0, read: -12, react: 1, noise: 1.45 }, PRO: { rating: 0, read: 0, react: 1, noise: 1 }, 'ALL-PRO': { rating: 0, read: 9, react: 1, noise: 0.7 }
    },
    fatigue: { spd: 0.10, acl: 0.12, agi: 0.07, str: 0.05, awr: 0.06 },     // fraction lost when fully gassed (fat 0)
    injury: { spd: 0.18, agi: 0.15, str: 0.1 },
    move: {
      topSpeed: [40, 4.6, 99, 7.255],      // SPD -> yards/sec
      accel: [40, 0.75, 99, 1.281],        // ACL -> acceleration multiplier on the movement blend
      accelYds: [40, 5.5, 99, 10.5],       // ACL -> yards/sec^2 from a standstill
      decelYds: [40, 7, 99, 13],           // (ACL+AGI)/2 -> braking yards/sec^2
      turnLow: [40, 7.5, 99, 13],          // AGI -> radians/sec of turning at jog speed
      turnTopLoss: 0.55,                   // fraction of turn rate lost at full sprint
      cutKeep: [40, 0.45, 99, 0.82],       // AGI -> speed kept through a 90 degree cut
      lateral: [40, 0.55, 99, 0.85],       // AGI -> shuffle speed as a share of top speed
      backpedal: [40, 0.58, 99, 0.78],     // AGI -> backpedal speed as a share of top speed
      carryMult: 0.97                      // carrying the ball costs a little speed
    },
    mind: {
      recognize: [40, 0.62, 99, 0.22],     // AWR -> seconds to diagnose (run/pass, route, play action)
      react: [40, 0.36, 99, 0.12],         // RCT -> seconds from seeing to moving
      zoneReact: [40, 0.5, 99, 0.18],      // ZCV -> seconds to break on a thrown ball in zone
      range: [40, 8, 99, 16],              // ZCV -> yards a zone defender will break to a throw
      biteDur: [50, 1.05, 99, 0.4],        // AWR -> seconds a defender keeps biting on play action
      noBite: { min: 86, chance: 0.45 },   // elite awareness: may not bite at all
      misread: [40, 0.32, 99, 0.03],       // AWR -> chance a read is wrong (run/pass, route)
      noise: [40, 1.25, 99, 0.18],         // AWR -> judgment noise when scoring options (lower = sharper)
      // how fast each kind of event is recognized, relative to a run/pass read
      kinds: { runpass: 1, handoff: 0.55, throw: 0.45, route: 0.6, blitz: 1.0, cover: 1.35, pressure: 0.4, scramble: 0.55, deep: 0.8, leverage: 0.7 }
    },
    throw: {
      velocity: [70, 16, 86, 18.56],       // PWR -> yards/sec (bullet x1.22, touch x1, lob x0.86)
      maxDist: [40, 42, 99, 68],           // PWR -> longest throw in yards
      errBase: 0.28, errSlope: 1 / 70,     // ACC -> yards of miss per 20 yards of throw
      bulletErr: 1.15, pressureErr: 1.2, movingErr: 0.6,
      composure: [40, 1.6, 99, 0.75],      // CMP -> multiplier on the pressure part of the miss
      clutchBonus: 3
    },
    catch: {
      // an average receiver (72) catches ~95% of open, catchable balls (NFL drop rates are ~3-6%); 50 hands ~86%, 90+ hands 98%
      base: 0.95, slope: 1 / 260, pivot: 72, strongHands: 0.02, min: 0.5, max: 0.98,
      possession: 0.02, high: -0.04, bulletClose: -0.02,
      jumpHigh: [50, -0.06, 99, 0.07],     // JMP -> bonus on high/contested balls
      contestStr: 1 / 400,                 // STR edge vs defender in a contested catch
      hitInt: 0.08                         // base INT chance when a defender is on the ball
    },
    route: {
      breakKeep: [40, 0.55, 99, 0.9],      // (RTE+AGI)/2 -> speed kept through a route break
      precision: [40, 0.9, 99, 0.15],      // RTE -> yards the break can wander off the drawn route
      sepVsMan: 1 / 26,                    // (route skill - man coverage) -> step of separation
      pressDelay: [-30, 0.7, 30, 0.05]     // (REL - (MCV+STR)/2) -> seconds jammed at the line
    },
    contact: {
      rushWin: { base: 0.29, slope: 1 / 80, min: 0.08, max: 0.74 },
      shedRate: { slope: 1 / 40, min: 0.4, max: 1.8 },
      passHold: { base: 3.2, slope: 1 / 50, iq: 1 / 60, min: 1.2, max: 4.6 },   // seconds a pass block holds
      runDrive: { base: 0.27, skill: 1 / 50, str: 1 / 80, min: -0.4, max: 1.1 }, // yards/sec a run block moves the man
      tackleRating: 1 / 150,
      fumble: { pivot: 70, slope: 1 / 40, min: 0.4, max: 1.8 }
    },
    vision: { scan: [40, 0.35, 99, 1.0], cutback: [40, 0.15, 99, 0.85], readT: [40, 0.45, 99, 0.12] }
  };

  // ======================== core ========================
  let DIFF = 'PRO';
  /** Raw rating with fallbacks. */
  function raw(p, k) { const R = (p && p.R) || p || {}; if (R[k] != null) return R[k]; const f = CONFIG.fallback[k]; return f ? f(R) : 60; }
  /** Effective rating after difficulty (CPU only), fatigue and injury. ctx.cpu marks a CPU-controlled player. */
  function eff(p, k, ctx) {
    let r = raw(p, k);
    const cpu = ctx ? ctx.cpu : p && p.cpu, D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO;
    if (cpu) r += D.rating;
    const fat = p && p.fat != null ? p.fat : 1, ff = CONFIG.fatigue;
    const fk = { SPD: ff.spd, ACL: ff.acl, AGI: ff.agi, STR: ff.str, AWR: ff.awr, RCT: ff.awr }[k];
    if (fk) r -= (1 - fat) * fk * r;
    if (p && p.hurt) { const ik = { SPD: CONFIG.injury.spd, AGI: CONFIG.injury.agi, STR: CONFIG.injury.str }[k]; if (ik) r -= ik * r; }
    return clamp(r, 20, 99);
  }

  // ======================== movement ========================
  const move = {
    topSpeed: (p, ctx = {}) => lin(eff(p, 'SPD', ctx), CONFIG.move.topSpeed) * (ctx.carrying ? CONFIG.move.carryMult : 1),
    accelMult: (p, ctx) => lin(eff(p, 'ACL', ctx), CONFIG.move.accel),
    accel: (p, ctx) => lin(eff(p, 'ACL', ctx), CONFIG.move.accelYds),
    decel: (p, ctx) => lin((eff(p, 'ACL', ctx) + eff(p, 'AGI', ctx)) / 2, CONFIG.move.decelYds),
    /** Radians/sec a player can turn at a given speed: agile players turn sharper, everyone turns wider at full speed. */
    turnRate: (p, speed, ctx) => { const top = move.topSpeed(p, ctx); return lin(eff(p, 'AGI', ctx), CONFIG.move.turnLow) * (1 - CONFIG.move.turnTopLoss * clamp(speed / top, 0, 1)); },
    /** Share of speed kept through a cut of the given angle (radians). */
    cutKeep: (p, angle, ctx) => { const k90 = lin(eff(p, 'AGI', ctx), CONFIG.move.cutKeep); const a = clamp(Math.abs(angle) / (Math.PI / 2), 0, 2); return clamp(1 - (1 - k90) * a, 0.1, 1); },
    lateral: (p, ctx) => lin(eff(p, 'AGI', ctx), CONFIG.move.lateral),
    backpedal: (p, ctx) => lin(eff(p, 'AGI', ctx), CONFIG.move.backpedal)
  };

  // ======================== mind (awareness / reaction) ========================
  const mind = {
    /** Seconds to recognize what's happening. kind: 'runpass' | 'route' | 'pa' | 'blitz'. CPU difficulty sharpens or dulls it. */
    recognize: (p, ctx = {}) => { const D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO; const r = eff(p, 'AWR', ctx) + (ctx.cpu ? D.read : 0) + (ctx.bonus || 0); return lin(clamp(r, 35, 99), CONFIG.mind.recognize); },
    react: (p, ctx = {}) => { const D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO; return lin(eff(p, 'RCT', ctx), CONFIG.mind.react) * (ctx.cpu ? D.react : 1); },
    zoneReact: (p, ctx = {}) => { const D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO; return lin(clamp(eff(p, 'ZCV', ctx) + (ctx.cpu ? D.read : 0) + (ctx.bonus || 0), 25, 99), CONFIG.mind.zoneReact); },
    zoneRange: (p, ctx = {}) => lin(clamp(eff(p, 'ZCV', ctx) + (ctx.bonus || 0), 25, 99), CONFIG.mind.range),
    /** Play-action: how long the defender bites (0 = doesn't bite). roll: 0-1 supplied by the caller. */
    biteTime: (p, roll, ctx = {}) => { const D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO; const a = eff(p, 'AWR', ctx) + (ctx.cpu ? D.read : 0) + (ctx.bonus || 0); if (a > CONFIG.mind.noBite.min && roll < CONFIG.mind.noBite.chance) return 0; return lin(clamp(a, 50, 99), CONFIG.mind.biteDur); },
    /** Seconds to recognize one kind of event (see CONFIG.mind.kinds). */
    recogKind: (p, kind, ctx = {}) => mind.recognize(p, ctx) * (CONFIG.mind.kinds[kind] || 1),
    /** Judgment noise used when a player scores his options. CPU difficulty sharpens or dulls it. */
    noise: (p, ctx = {}) => { const D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO; return lin(clamp(eff(p, 'AWR', ctx) + (ctx.cpu ? D.read : 0) + (ctx.bonus || 0), 35, 99), CONFIG.mind.noise) * (ctx.cpu ? (D.noise || 1) : 1); },
    misread: (p, ctx = {}) => { const D = CONFIG.difficulty[DIFF] || CONFIG.difficulty.PRO; return clamp(lin(clamp(eff(p, 'AWR', ctx) + (ctx.cpu ? D.read : 0) + (ctx.bonus || 0), 35, 99), CONFIG.mind.misread) * (ctx.disguise || 1), 0.01, 0.6); }
  };

  // ======================== passing ========================
  const pass = {
    velocity: (p, type = 'touch', ctx) => { const v = lin(eff(p, 'PWR', ctx), CONFIG.throw.velocity, false); return v * (type === 'bullet' ? 1.22 : type === 'lob' ? 0.86 : 1); },
    maxDistance: (p, ctx) => lin(eff(p, 'PWR', ctx), CONFIG.throw.maxDist),
    /** Expected miss in yards (1 sigma-ish). ctx: { dist, type, pressure 0-1, moving speed, clutch, fire } */
    error: (p, ctx = {}) => {
      const T = CONFIG.throw, acc = eff(p, 'ACC', ctx) + (ctx.clutch ? T.clutchBonus : 0);
      const comp = lin(eff(p, 'CMP', ctx), T.composure);
      let e = (T.errBase + (99 - acc) * T.errSlope) * ((ctx.dist || 10) / 20) * (ctx.type === 'bullet' ? T.bulletErr : 1);
      e += (ctx.pressure || 0) * T.pressureErr * comp + ((ctx.moving || 0) / 6) * T.movingErr * Math.sqrt(comp);
      // throwing past the arm's comfortable range adds miss
      const md = pass.maxDistance(p, ctx); if ((ctx.dist || 0) > md * 0.85) e *= 1 + ((ctx.dist - md * 0.85) / (md * 0.15)) * 0.6;
      return e * (ctx.fire ? 0.5 : 1);
    }
  };

  // ======================== receiving ========================
  const recv = {
    /** Catch chance. ctx: { mode:'poss'|'high'|'', bulletClose, contested (defender within reach), def (defender) } */
    chance: (p, ctx = {}) => {
      const C = CONFIG.catch, traits = (p && p.traits) || [];
      let pc = clamp(C.base + (eff(p, 'CTH', ctx) - C.pivot) * C.slope + (traits.includes('Strong Hands') ? C.strongHands : 0), C.min, C.max);
      if (ctx.mode === 'poss') pc += C.possession;
      if (ctx.mode === 'high') pc += C.high + lin(eff(p, 'JMP', ctx), C.jumpHigh);
      if (ctx.bulletClose) pc += C.bulletClose;
      if (ctx.contested && ctx.def) { pc += (eff(p, 'STR', ctx) - eff(ctx.def, 'STR')) * C.contestStr; if (ctx.mode === 'high') pc += (eff(p, 'JMP', ctx) - eff(ctx.def, 'JMP')) / 300; }
      return clamp(pc, 0.05, 0.99);
    },
    /** Interception chance for a defender on the ball. */
    intChance: (d, ctx = {}) => CONFIG.catch.hitInt * (ctx.intMult || 1) * (1 + ((eff(d, 'MCV', ctx) + eff(d, 'ZCV', ctx)) / 2 - 70) / 100) + (ctx.mode === 'high' ? (eff(d, 'JMP', ctx) - 70) / 900 : 0),
    /** Separation edge vs a man defender (positive = receiver wins). */
    separation: (w, d, ctx = {}) => ((eff(w, 'RTE', ctx) * 0.6 + eff(w, 'AGI', ctx) * 0.4) - (d ? eff(d, 'MCV', ctx) : 60)) * CONFIG.route.sepVsMan,
    breakKeep: (w, ctx) => lin((eff(w, 'RTE', ctx) + eff(w, 'AGI', ctx)) / 2, CONFIG.route.breakKeep),
    precision: (w, ctx) => lin(eff(w, 'RTE', ctx), CONFIG.route.precision),
    /** Seconds held up by a press corner at the snap. */
    pressDelay: (w, d, ctx = {}) => lin(eff(w, 'REL', ctx) - (eff(d, 'MCV', ctx) + eff(d, 'STR', ctx)) / 2, CONFIG.route.pressDelay)
  };

  // ======================== contact ========================
  const contact = {
    /** Chance a pass-rush move beats the blocker (or a shed attempt on a run block). */
    rushWin: (rusher, blocker, run, ctx) => { const c = CONFIG.contact.rushWin; return clamp(c.base + ((run ? eff(rusher, 'BSH', ctx) : eff(rusher, 'PRS', ctx)) - (run ? eff(blocker, 'RBK', ctx) : eff(blocker, 'PBK', ctx))) * c.slope + (eff(rusher, 'STR', ctx) - eff(blocker, 'STR', ctx)) / 400, c.min, c.max); },
    shedRate: (d, blocker, ctx) => { const c = CONFIG.contact.shedRate; return clamp(1 + (eff(d, 'BSH', ctx) - eff(blocker, 'RBK', ctx)) * c.slope, c.min, c.max); },
    /** Seconds a pass block holds before the rusher can get free. roll 0-1. */
    passHold: (blocker, rusher, roll, ctx) => { const c = CONFIG.contact.passHold; return clamp(c.base + (eff(blocker, 'PBK', ctx) - eff(rusher, 'PRS', ctx)) * c.slope + (eff(blocker, 'AWR', ctx) - eff(rusher, 'AWR', ctx)) * c.iq + roll * 1.1, c.min, c.max); },
    /** Yards/sec a run block drives the defender (negative = defender wins). */
    runDrive: (blocker, d, ctx) => { const c = CONFIG.contact.runDrive; return clamp((eff(blocker, 'RBK', ctx) - eff(d, 'BSH', ctx)) * c.skill + (eff(blocker, 'STR', ctx) - eff(d, 'STR', ctx)) * c.str + c.base, c.min, c.max); },
    /** Tackle inputs for Physics.tackleOdds with every rating already made effective. */
    tackleInputs: (d, car, ctx = {}) => ({ tak: eff(d, 'TAK', ctx), btk: eff(car, 'BTK', ctx), cAgi: eff(car, 'AGI', ctx), cStr: eff(car, 'STR', ctx), tStr: eff(d, 'STR', ctx) }),
    fumbleMult: (car, ctx = {}) => { const c = CONFIG.contact.fumble, t = (car && car.traits) || []; return clamp(1 + (c.pivot - eff(car, 'CAR', ctx)) * c.slope, c.min, c.max) * (t.includes('Fumble Prone') ? 1.5 : 1) * (t.includes('Excellent Ball Carrier') ? 0.6 : 1); }
  };

  // ======================== ball carrier vision ========================
  const vision = {
    scanWeight: (p, ctx) => lin(eff(p, 'VIS', ctx), CONFIG.vision.scan),   // how far ahead he evaluates lanes (0-1)
    cutbackSee: (p, ctx) => lin(eff(p, 'VIS', ctx), CONFIG.vision.cutback), // chance per read he spots the cutback
    readTime: (p, ctx) => lin(eff(p, 'VIS', ctx), CONFIG.vision.readT)
  };

  /** Engine values the movement and contact code uses (kept for existing callers). */
  function engine(group, R) {
    const p = { R };
    return { spd: +move.topSpeed(p).toFixed(3), acc: +move.accelMult(p).toFixed(3), str: Math.round(raw(p, 'STR')), agi: Math.round(raw(p, 'AGI')),
      hnd: group === 'QB' ? raw(p, 'ACC') : R.CTH != null ? R.CTH : R.CAR != null ? R.CAR : R.MCV != null ? Math.round((R.MCV + R.ZCV) / 2) : 55 };
  }

  /** Tune any CONFIG value by path: tune('throw.errBase', 0.3). */
  function tune(path, v) { const ks = path.split('.'); let o = CONFIG; for (let i = 0; i < ks.length - 1; i++) o = o[ks[i]]; o[ks[ks.length - 1]] = v; }
  function setDifficulty(d) { if (CONFIG.difficulty[d]) DIFF = d; }

  const Attr = { CONFIG, lin, raw, eff, move, mind, pass, recv, contact, vision, engine, tune, setDifficulty, get difficulty() { return DIFF; }, onCalc: null };
  // Trace hook for the scenario framework and debug overlay: when Attr.onCalc is set, every
  // calculation reports (name, result, player, opponent). Off by default, so it costs nothing in play.
  for (const [grp, obj] of Object.entries({ move, mind, pass, recv, contact, vision })) for (const k of Object.keys(obj)) {
    const f = obj[k]; obj[k] = function (...a) { const r = f.apply(this, a); if (Attr.onCalc) Attr.onCalc(grp + '.' + k, r, a[0], a[1]); return r; };
  }
  if (typeof module !== 'undefined' && module.exports) module.exports = Attr;
  else root.Attr = Attr;
})(typeof window !== 'undefined' ? window : globalThis);
