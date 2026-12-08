/* Sunday Drive '99 - Contact and movement physics.
   Pure math (no DOM, no Three.js, no randomness): the game rolls the dice,
   this module decides the odds from ratings, weight, speed, angle and help.
   Browser: window.Physics. Node: module.exports. */
(function (root) {
  'use strict';
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));

  /** Chance a tackle attempt brings the carrier down, and what kind of tackle it is.
      o = { tak, btk, tWt, cWt, tSpd, cSpd, approach (cos of the angle between the
      carrier's running direction and the direction to the tackler: 1 head-on, -1 from behind),
      type: 'wrap'|'hit'|'dive', move: null|'juke'|'spin'|'stiff'|'truck', helpers, cAgi, cStr, tStr } */
  function tackleOdds(o) {
    const head = o.approach > 0.4, behind = o.approach < -0.3;
    let p = 0.76;
    p += ((o.tak ?? 70) - (o.btk ?? 65) + 4) / 95;                    // tackling vs break tackle: the biggest single factor (Dec 5: was /150)
    const mt = (o.tWt ?? 1) * Math.max(0.5, o.tSpd ?? 0), mc = (o.cWt ?? 1) * Math.max(0.5, o.cSpd ?? 0);
    p += 0.12 * clamp(Math.log2(mt / mc), -0.5, 1);                     // momentum: who is hitting whom (a set tackler in the way gets driven back more than he misses)
    if (head) p += 0.05;
    let kind = 'WRAP';
    if (behind) { p -= 0.08; kind = 'ARM'; }
    if (o.type === 'hit') { p -= 0.12; kind = 'HIT'; }
    if (o.type === 'dive') { p -= behind ? 0.05 : 0.1; kind = behind ? 'ANKLE' : 'DIVE'; }
    const help = Math.min(3, o.helpers || 0);
    p += 0.12 * help; if (help) kind = 'GANG';                          // second and third man in
    if (o.move === 'juke' && head) p *= (o.squared ? 0.55 : 0.3) + (99 - (o.cAgi ?? 70)) / 220;   // a squared-up tackler is much harder to juke
    else if (o.move === 'spin' && !head) p *= 0.32 + (99 - (o.cAgi ?? 70)) / 160;
    else if (o.move === 'stiff' || o.move === 'truck') { // power moves: carrier's strength + break tackle vs tackler's strength + tackling
      const pw = (((o.cStr ?? 70) + (o.btk ?? 65)) - ((o.tStr ?? 70) + (o.tak ?? 70))) / 2;
      p *= o.move === 'stiff' ? 0.42 - pw / 140 : (o.tSmall ? 0.35 : 0.7) - pw / 150; }
    return { p: clamp(p, 0.05, 0.97), kind };
  }

  /* Phase 11 tackle contest: skill first (about 70%), ratings second (about 25%), luck last.
     o = { qt: timing quality 0..1, approach (cos: 1 head-on, -1 from behind), squared, type 'wrap'|'dive'|'hit',
           tak, btk, tWt, cWt, tSpd, cSpd, helpers, move: null|'juke'|'spin'|'stiff'|'truck', moveTired, cAgi, cStr, tStr, tSmall }
     Returns { p (tackle made), kind, why, moveE (how well the move fits this tackle, 0..1), wrongMove }. */
  function tackleWindow(tak, btk) { // seconds of timing slack: 0.18 for a poor tackler, 0.32 for an elite one; a strong runner shrinks it
    return clamp(0.18 + 0.14 * clamp(((tak ?? 70) - 55) / 40, 0, 1), 0.18, 0.32) * clamp(1 - ((btk ?? 70) - 75) / 250, 0.85, 1.1);
  }
  function tackleContest(o) {
    const a = o.approach ?? 0, head = a > 0.4, behind = a < -0.3;
    const qa = o.squared ? 1 : head ? 0.85 : behind ? 0.45 : 0.65;          // angle: squared up beats everything
    const qt = clamp(o.qt ?? 0.75, 0, 1);
    const S = 0.55 * qt + 0.45 * qa;                                          // skill
    let p = -0.05 + 1.0 * S;
    p += ((o.tak ?? 70) - (o.btk ?? 65) + 4) / 180;                          // ratings: about +-0.2 across real spreads
    const mt = (o.tWt ?? 1) * Math.max(0.5, o.tSpd ?? 0), mc = (o.cWt ?? 1) * Math.max(0.5, o.cSpd ?? 0);
    p += 0.08 * clamp(Math.log2(mt / mc), -0.5, 1);                         // momentum
    let kind = behind ? 'ARM' : 'WRAP';
    if (o.type === 'dive') { p += behind ? 0.04 : -0.08; kind = behind ? 'ANKLE' : 'DIVE'; } // the dive is the tool from behind
    if (o.type === 'hit') { p -= 0.1; kind = 'HIT'; }
    const help = Math.min(3, o.helpers || 0); p += 0.12 * help; if (help) kind = 'GANG';
    // the runner's move: each move beats some tackles and loses to others
    let E = 0, wrong = false;
    if (o.move) {
      const sm = (o.tStr ?? 70) >= (o.cStr ?? 70) + 4, light = o.tSmall || (o.tStr ?? 70) < (o.cStr ?? 70);
      if (o.move === 'juke') E = behind ? 0.1 : head ? (o.squared ? 0.3 : 1) : 0.6;              // beats a tackler flying in, not a squared one
      else if (o.move === 'spin') E = head ? 0.3 : 1;                                             // beats contact from the side or behind
      else if (o.move === 'stiff') E = o.type === 'dive' ? 0.2 : (!head || light) ? 0.9 : 0.4;    // beats arm tackles and smaller men, not a dive at the legs
      else if (o.move === 'truck') E = head ? (light && !o.squared ? 1 : o.squared && sm ? 0.15 : 0.5) : 0.4; // run through a lighter man; a set, stronger one stops you
      const agile = o.move === 'juke' || o.move === 'spin';
      const rv = agile ? ((o.cAgi ?? 70) + (o.btk ?? 65)) / 2 : ((o.cStr ?? 70) + (o.btk ?? 65)) / 2, tv = agile ? (o.tak ?? 70) : ((o.tak ?? 70) + (o.tStr ?? 70)) / 2;
      const rb = clamp(0.5 + (rv - tv) / 60, 0, 1);                           // Break Tackle (with agility or strength) vs Tackling
      wrong = E < 0.35;
      if (wrong) p = p * 1.12 + 0.04;                                          // the wrong move: easier to bring down
      else p *= 1 - E * (0.2 + 0.36 * rb) * (o.moveTired ? 0.6 : 1);
    }
    p = clamp(0.5 + (p - 0.5) * 1.4, 0.03, 0.97);                            // less luck: a well-played tackle is close to sure, a bad one close to a miss
    const why = o.move && !wrong ? 'move' : qt < 0.6 ? (o.passive ? 'nopress' : 'early') : qa < 0.6 ? 'angle' : 'ratings';
    return { p, kind, why, moveE: E, wrongMove: wrong, skill: S };
  }

  /** Point where a pursuer running at speed sp meets a carrier at (px,pz) moving (vx,vz).
      Smart pursuers take this angle; maxT caps how far ahead they aim. */
  function interceptPoint(px, pz, vx, vz, dx, dz, sp, maxT = 2) {
    const rx = px - dx, rz = pz - dz, a = vx * vx + vz * vz - sp * sp, b = 2 * (rx * vx + rz * vz), c = rx * rx + rz * rz;
    let t;
    if (Math.abs(a) < 1e-6) t = b < 0 ? -c / b : maxT;
    else { const disc = b * b - 4 * a * c; if (disc < 0) t = maxT; else { const s = Math.sqrt(disc), t1 = (-b - s) / (2 * a), t2 = (-b + s) / (2 * a); t = Math.min(...[t1, t2].filter(x => x > 0), maxT); } }
    t = clamp(isFinite(t) ? t : maxT, 0, maxT);
    return { x: px + vx * t, z: pz + vz * t, t };
  }

  /** How sharply a player can change direction this frame (0-1 blend). Hard cuts at speed
      need a plant step; agile players plant faster. cosTurn: cos of the turn angle. */
  function cutBlend(cosTurn, speed, agi, base) {
    if (speed < 3.5 || cosTurn > 0.5) return base;
    const sharp = (0.5 - cosTurn) / 1.5;                                 // 0 (mild) .. 1 (reverse)
    return base * clamp(1 - sharp * (1.1 - (agi - 50) / 100), 0.25, 1);
  }

  /** Seconds a carrier stumbles after breaking a tackle; better balance (agility, strength) recovers faster. */
  const stumbleTime = (agi, str) => clamp(0.55 - ((agi ?? 70) - 60) / 250 - ((str ?? 70) - 60) / 400, 0.2, 0.7);

  /** Extra yards the pile moves after contact: who wins the collision. Positive = carrier falls forward. */
  function fallForward(cWt, cSpd, tWt, tSpd, approach) {
    const net = (cWt * cSpd - tWt * tSpd * Math.max(0, approach)) / 12;
    return clamp(net, -1.5, 2);
  }

  const wrapA = a => { while (a > Math.PI) a -= 2 * Math.PI; while (a < -Math.PI) a += 2 * Math.PI; return a; };

  /** One movement step toward a wanted velocity, inside the body's limits. No teleports, no instant reversals.
      v = {vx, vz} current; w = {vx, vz} wanted; cap = { top, accel, decel (yd/s^2), turn (rad/s at this speed),
      cutKeep (share of speed kept through a 90-degree cut) }.
      - From a near standstill a player can set his feet in any direction.
      - At speed, heading turns at most cap.turn * dt per step; a cut sharper than that forces him to brake
        (plant) first, so a reversal at full speed means slowing almost to a stop.
      - Acceleration tapers near top speed; braking is stronger than acceleration. */
  function steer(vx, vz, wx, wz, cap, dt) {
    const s = Math.hypot(vx, vz), ws = Math.min(Math.hypot(wx, wz), cap.top);
    if (ws < 0.05) { const ns = Math.max(0, s - cap.decel * dt); return s > 0 ? { vx: vx * ns / s, vz: vz * ns / s, cut: 0 } : { vx: 0, vz: 0, cut: 0 }; }
    const wh = Math.atan2(wx, wz);
    if (s < 0.9) { const ns = Math.min(ws, s + cap.accel * dt); return { vx: Math.sin(wh) * ns, vz: Math.cos(wh) * ns, cut: 0 }; }
    const h = Math.atan2(vx, vz), d = wrapA(wh - h), maxT = cap.turn * dt;
    let target = ws, cut = 0;
    // only a real cut (well past what he can turn this step, and over ~35 degrees) makes him plant and lose speed;
    // weaving and gradual bends just turn at the body's rate
    const PLANT = 0.6;
    if (Math.abs(d) > maxT && Math.abs(d) > PLANT) { cut = Math.min(2, (Math.abs(d) - PLANT * 0.6) / (Math.PI / 2 - PLANT * 0.6)); target = Math.min(ws, Math.max(0, s * (1 - (1 - cap.cutKeep) * cut))); }
    const nh = h + clamp(d, -maxT, maxT);
    const ns = target > s ? Math.min(target, s + cap.accel * dt * (1 - 0.35 * s / cap.top)) : Math.max(target, s - cap.decel * dt);
    return { vx: Math.sin(nh) * ns, vz: Math.cos(nh) * ns, cut };
  }

  /** Two bodies overlapping: push apart gently (never more than maxCorr yards a step) and trade momentum
      along the line between them. Bracing (facing the contact) adds effective mass; being hit from the side
      or behind takes it away. Returns the position and velocity changes for a and b. */
  function collide(a, b, minD = 0.75, maxCorr = 0.035, restitution = 0.1) {
    const dx = b.x - a.x, dz = b.z - a.z, m = Math.hypot(dx, dz);
    if (m >= minD || m <= 1e-6) return null;
    const nx = dx / m, nz = dz / m, over = minD - m, corr = Math.min(over / 2, maxCorr);
    const brace = (p, sx, sz) => { const f = p.face != null ? Math.cos(wrapA(Math.atan2(sx, sz) - p.face)) : 0; return f > 0.5 ? 1.2 : f < -0.3 ? 0.75 : 0.9; };
    const ma = (a.wt || 1) * brace(a, nx, nz) * (0.85 + (a.str || 70) / 466), mb = (b.wt || 1) * brace(b, -nx, -nz) * (0.85 + (b.str || 70) / 466);
    const rv = ((b.vx || 0) - (a.vx || 0)) * nx + ((b.vz || 0) - (a.vz || 0)) * nz;
    let ja = 0, jb = 0;
    if (rv < 0) { const j = -(1 + restitution) * rv / (1 / ma + 1 / mb); ja = j / ma; jb = j / mb; }
    return { ax: -nx * corr, az: -nz * corr, bx: nx * corr, bz: nz * corr, avx: -nx * ja, avz: -nz * ja, bvx: nx * jb, bvz: nz * jb };
  }

  /** Height of a thrown ball's arc above the straight line, from gravity and hang time (yards). */
  const G_YD = 10.73;
  const arcHeight = T => G_YD * T * T / 8;

  // ---------- arcade feel (Phase 3, A7 rules) ----------
  /** Turbo energy: drains in drainSec of use, refills in refillSec of rest (per play; the bar is full at the snap). */
  const TURBO = { drainSec: 3.0, refillSec: 5.0, speed: 0.12, accel: 0.20, ratingSwing: 0.03, minStart: 0.15 };
  function turboTick(tb, on, dt, T = TURBO) { return on ? Math.max(0, tb - dt / T.drainSec) : Math.min(1, tb + dt / T.refillSec); }
  /** Top-speed boost: 12%, moved up to +/-3% by speed rating (SPD 55 -> 9%, 95 -> 15%). */
  const turboBoost = (spd, T = TURBO) => T.speed + T.ratingSwing * clamp(((spd ?? 75) - 75) / 20, -1, 1);
  /** Big-hit power = speed x weight x angle x tackling, ~1.0 for a full-speed (7 yd/s), average-weight, head-on, 80-rated hitter. */
  function hitPower(o) { return clamp((o.tSpd ?? 0) / 7, 0, 1.3) * (o.tWt ?? 1) * clamp(o.approach ?? 0, 0, 1) * ((o.tak ?? 70) / 80); }
  /** Big-hit success: lower than a wrap (~55% vs ~85% in play), better with power and tackling, worse against a strong runner and from the side or behind. */
  function bigHitOdds(o) {
    const pw = hitPower(o); let p = 0.58 + 0.30 * clamp(pw, 0, 1.3) + ((o.tak ?? 70) - (o.btk ?? 65) + 4) / 130;
    if ((o.approach ?? 0) < 0) p -= 0.25;                               // from behind: you hit air or an arm
    p += 0.08 * Math.min(2, o.helpers || 0);
    if (o.move === 'juke' && (o.approach ?? 0) > 0.4) p *= 0.5; else if (o.move === 'spin') p *= 0.55; else if (o.move === 'stiff' || o.move === 'truck') p *= 0.6;
    return { p: clamp(p, 0.05, 0.9), power: pw, kind: 'HIT' };
  }
  /** Fumble on a successful big hit: grows with power; ball security halves it. A wrap's fumble chance stays small (contact.js). */
  const bigHitFumble = (power, secure) => clamp(0.20 + 0.25 * clamp(power, 0, 1.5), 0, 0.5) * (secure ? 0.5 : 1);
  const Physics = { TURBO, turboTick, turboBoost, hitPower, bigHitOdds, bigHitFumble, tackleOdds, tackleContest, tackleWindow, interceptPoint, cutBlend, stumbleTime, fallForward, steer, collide, arcHeight, G_YD, wrapA };
  if (typeof module !== 'undefined' && module.exports) module.exports = Physics;
  else root.Physics = Physics;
})(typeof window !== 'undefined' ? window : globalThis);
