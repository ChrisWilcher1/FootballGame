"""Coaches, staff, officials, chain crew and media: clothed bodies lofted around the same skeleton."""
import numpy as np
from rig import staff_skeleton, eul, unit
from mesh import Mesh
from poses import *
N = 16

def ring(c, R, rx, rzf, rzb, n=N, pw=2.5):
    a = np.arange(n) / n * 2 * np.pi; ca, sa = np.cos(a), np.sin(a)
    x = np.sign(ca) * np.abs(ca) ** (2 / pw) * rx; z = np.sign(sa) * np.abs(sa) ** (2 / pw) * np.where(sa > 0, rzf, rzb)
    return c + np.outer(x, R[:, 0]) + np.outer(z, R[:, 2])

def person(pose, o):
    """o: outfit dict (top, sleeve, pants, belt, shoes, hat, hatfront, hair, longsleeve, stripes, vest, headset, prop, belly, hood, shorts, back)."""
    sk = staff_skeleton(1.0); P, Q = sk.solve(pose); g = lambda n: P[sk.i[n]]; q = lambda n: Q[sk.i[n]]; m = Mesh()
    top, pants, belly = o.get('top', 'primary'), o.get('pants', 'khaki'), o.get('belly', 0.)
    # torso: hem, waist, chest, shoulders, neck
    Rp, R2, R1, Rt = q('Hips'), q('Spine02'), q('Spine01'), q('Spine'); hip = g('Hips'); mid = (g('LeftArm') + g('RightArm')) / 2
    b = belly; at = lambda n, R, dy, dz=0: g(n) + R[:, 1] * dy + R[:, 2] * dz
    lv = [(at('Hips', Rp, -.125), Rp, .07, .05, .06), (at('Hips', Rp, -.05), Rp, .19 + b * .2, .13 + b * .7, .14), (at('Hips', Rp, .03), Rp, .183 + b * .4, .12 + b * 1.1, .122),
          (at('Spine02', R2, .05), R2, .17 + b * .4, .124 + b, .112), (at('Spine01', R1, .03), R1, .185, .132 + b * .4, .118), (at('Spine', Rt, .0), Rt, .203, .134, .128),
          (at('Spine', Rt, .075), Rt, .21, .12, .125), (at('Spine', Rt, .125), Rt, .176, .09, .105), (at('Spine', Rt, .16, -.006), Rt, .092, .068, .078)]
    rings = [ring(*l) for l in lv]; K = len(rings) - 1
    def col(k, i):
        front = 0 < i < N // 2; a = i + .5
        if k == 0: return pants
        if o.get('stripes'):
            if k >= 1: return 'black' if (i // 1) % 2 else 'white'
        if o.get('vest') and k >= 1: return o['vest']
        if o.get('zip') and k == K - 1: return o['zip']
        return top
    sl = [[col(k, i) for i in range(N)] for k in range(K)]
    m.loft(rings, sl)
    if o.get('zip'):
        for dy, ln in ((.05, .13), (-.05, .08)): m.box(g('Spine') + Rt @ np.array([0, dy, .131 - max(dy, 0) * .24]), (.016, ln, .012), o['zip'], Rt @ eul(-12 if dy > 0 else 0, 0, 0))
        m.loft([ring(g('neck') + Rt @ np.array([0, y, .0]), Rt, r, r, r * 1.05, 10, 2) for y, r in ((-.03, .085), (.025, .076))], o['zip'], False, False)
    if o.get('belt'): m.loft([ring(at('Hips', Rp, d), Rp, .193 + b * .2, .134 + b * .75, .145) for d in (-.062, -.03)], o['belt'], False, False)
    if o.get('plate'):   # number panel on a media vest, front and back
        for s in (1, -1):
            c = g('Spine') + Rt @ np.array([0, -.03, s * .134]); m.box(c, (.17, .13, .012), o['plate'], Rt)
    # neck and head
    hd, Rh = g('Head'), q('Head'); nk = g('neck')
    m.tube([nk - Rt[:, 1] * .05, nk + (hd - nk) * .5, hd + Rh[:, 1] * .03], [.068, .062, .058], 'skin', Rh[:, 0], 8, False, False)
    skin, hair = 'skin', o.get('hair', 'hairDark'); H = 12
    hr = [(-.028, .034, .062, .03, .012), (.0, .058, .083, .055, .008), (.045, .071, .09, .08, .004), (.09, .076, .092, .094, .0), (.135, .076, .09, .1, -.002), (.175, .068, .078, .092, -.004), (.208, .046, .05, .064, -.006), (.224, .018, .02, .026, -.008)]
    rr = [ring(hd + Rh @ np.array([0, y, z]), Rh, rx, zf, zb, H, 2.15) for y, rx, zf, zb, z in hr]
    # nose and brow
    rr[2][3] += Rh[:, 2] * .008; rr[3][3] += Rh[:, 2] * .018
    bald = o.get('bald'); beard = o.get('beard')
    def hc(k, i):
        front = i in (0, 1, 2, 3, 4, 5)
        if front:
            if k >= 5 or (k == 4 and i in (0, 5)): return skin if bald else hair
            if beard and k <= 1: return hair
            return skin
        if k <= 0: return skin
        if k == 1: return hair if i in (7, 8, 9, 10) and not bald else skin
        return skin if bald and k >= 5 else hair
    m.loft(rr, [[hc(k, i) for i in range(H)] for k in range(len(rr) - 1)])
    for s in (-1, 1): m.box(hd + Rh @ np.array([s * .078, .085, -.008]), (.014, .05, .03), 'skin', Rh)   # ears
    if o.get('shades'): m.box(hd + Rh @ np.array([0, .108, .088]), (.128, .032, .02), 'black', Rh)
    else:
        for s in (-1, 1): m.box(hd + Rh @ np.array([s * .031, .108, .0865]), (.03, .013, .008), 'black', Rh); m.box(hd + Rh @ np.array([s * .031, .127, .088]), (.036, .008, .008), hair, Rh)
        m.box(hd + Rh @ np.array([0, .032, .092]), (.044, .008, .008), 'lips', Rh)
    hat = o.get('hat')
    if hat and hat != 'beanie':
        cr = [(.128, .082, .1, .106), (.165, .08, .096, .104), (.2, .066, .078, .088), (.226, .04, .046, .054), (.236, .012, .014, .016)]
        fr = o.get('hatfront', hat); ch = [ring(hd + Rh @ np.array([0, y, -.002]), Rh, a, zf, zb, H, 2.1) for y, a, zf, zb in cr]
        if o.get('stripecap'): cs = [['white' if i % 3 == 0 else hat for i in range(H)]] * 4
        else: cs = [[fr if i in (2, 3) and k < 2 else hat for i in range(H)] for k in range(4)]
        m.loft(ch, cs, False, True)
        a = np.linspace(.12 * np.pi, .88 * np.pi, 7); inn = np.stack([np.cos(a) * .082, np.full(7, .134), np.sin(a) * .098], 1); out = np.stack([np.cos(a) * .075, .124 - .012 * np.abs(np.cos(a)), .06 + np.sin(a) * .115], 1)
        t = .008; vs = np.vstack([inn, out, inn - [0, t, 0], out - [0, t, 0]]) @ Rh.T + hd; F = []
        for i in range(6):
            F += [(i, i + 1, 8 + i, 7 + i), (14 + i, 21 + i, 22 + i, 15 + i), (7 + i, 8 + i, 22 + i, 21 + i)]
        # wind outward: the top faces up
        def up(f): a_, b_, c_ = (vs[j] for j in f[:3]); return np.cross(b_ - a_, c_ - a_)
        G = []
        for j, f in enumerate(F):
            want = Rh[:, 1] if j % 3 == 0 else -Rh[:, 1] if j % 3 == 1 else Rh[:, 2]; G.append(f if up(f) @ want > 0 else f[::-1])
        m.add(vs, G, o.get('bill', hat), True)
    elif hat == 'beanie':
        cr = [(.118, .083, .1, .106), (.15, .085, .1, .108), (.2, .072, .084, .094), (.236, .04, .046, .054), (.248, .012, .014, .016)]
        m.loft([ring(hd + Rh @ np.array([0, y, -.002]), Rh, a, zf, zb, H, 2.1) for y, a, zf, zb in cr], [['secondary'] * H] + [[o.get('hatfront', 'primary')] * H] * 3, False, True)
    if o.get('longhair'):
        m.loft([ring(hd + Rh @ np.array([0, y, z]), Rh, rx, rz, rz, 10, 2.2) for y, z, rx, rz in ((.2, -.03, .05, .06), (.14, -.045, .088, .062), (.05, -.055, .092, .05), (-.05, -.06, .088, .04), (-.12, -.062, .06, .028))], hair)
    if o.get('ponytail'):
        m.tube([hd + Rh @ np.array(p) for p in ((0, .15, -.1), (0, .13, -.145), (0, .05, -.15), (0, -.04, -.13))], [.02, .032, .03, .008], hair, Rh[:, 0], 6)
    if o.get('headset'):
        a = np.linspace(0, np.pi, 9); m.tube([hd + Rh @ np.array([np.cos(t) * .092, .09 + np.sin(t) * .163, -.01]) for t in a], [(.014, .006)] * 9, 'black', Rh[:, 2], 4)
        for s in (-1, 1): m.tube([hd + Rh @ np.array([s * .076, .085, -.006]), hd + Rh @ np.array([s * .108, .085, -.006])], [.038, .034], 'charcoal', Rh[:, 2], 8)
        m.tube([hd + Rh @ np.array(p) for p in ((-.1, .07, .01), (-.085, .03, .075), (-.045, .02, .108))], [.006, .006, .012], 'black', Rh[:, 1], 4)
    # arms
    ls = o.get('longsleeve'); slv = o.get('sleeve', top)
    for sd, x in (('Left', -1), ('Right', 1)):
        A, E, H_ = g(sd + 'Arm'), g(sd + 'ForeArm'), g(sd + 'Hand'); side = q(sd + 'Arm')[:, 0]
        inn = A - Rt[:, 0] * x * .07 + Rt[:, 1] * .012; cuff = A + (E - A) * .62; stripes = o.get('stripes')
        if ls:
            pts = [inn, A + (E - A) * .1, A + (E - A) * .55, E, E + (H_ - E) * .5, E + (H_ - E) * .95]; m.tube(pts, [.055, .061, .057, .05, .045, .037], ['white', 'black', 'white', 'black', 'white'] if stripes else slv, side, 8)
        else:
            m.tube([inn, A + (E - A) * .1, A + (E - A) * .35, cuff], [.055, .061, .062, .062], ['black', 'white', 'black'] if stripes else slv, side, 8)
            m.tube([cuff - (E - A) * .03, A + (E - A) * .85, E, E + (H_ - E) * .35, H_], [.045, .044, .041, .041, .028], 'skin', side, 8)
        d = unit(H_ - E); m.tube([H_ - d * .015, H_ + d * .04, H_ + d * .09, H_ + d * .145], [(.027, .02), (.038, .02), (.036, .018), (.018, .012)], o.get('glove', 'skin'), side, 6)
    # legs and shoes
    for sd, x in (('Left', -1), ('Right', 1)):
        U, K_, F_ = g(sd + 'UpLeg'), g(sd + 'Leg'), g(sd + 'Foot'); side = Rp[:, 0]; Rf = q(sd + 'Foot')
        if o.get('shorts'):
            m.tube([U + Rp[:, 1] * .03, U + (K_ - U) * .3, U + (K_ - U) * .85], [(.088, .1), (.09, .1), (.082, .088)], pants, side, 8)
            m.tube([U + (K_ - U) * .8, K_, K_ + (F_ - K_) * .3, K_ + (F_ - K_) * .75, F_], [.058, .054, .056, .04, .036], ['skin', 'skin', 'skin', 'white'], side, 8)
        else:
            kn = [U + Rp[:, 1] * .03, U + (K_ - U) * .3, K_, K_ + (F_ - K_) * .45, F_ + Rf[:, 1] * .005]
            # officials: a white stripe down the outside of black trousers
            if o.get('legstripe'): m.tube(kn, [(.084, .1), (.084, .095), (.064, .068), (.062, .068), (.06, .068)], [['white' if i == (0 if x > 0 else 4) else pants for i in range(8)]] * 4, side, 8)
            else: m.tube(kn, [(.084, .1), (.084, .095), (.064, .068), (.062, .068), (.06, .068)], pants, side, 8)
        sh = [(-.075, -.055, .024, .03), (-.07, -.03, .036, .05), (.0, -.035, .04, .048), (.09, -.052, .044, .032), (.155, -.061, .039, .023), (.182, -.066, .024, .015)]
        rs = []
        for z, y, rx, ry in sh:
            a = np.arange(8) / 8 * 2 * np.pi; rs.append(F_ + np.array([Rf @ np.array([np.cos(t) * rx, max(y + np.sin(t) * ry, -.083), z]) for t in a]))
        m.loft(rs, o.get('shoes', 'black'))
    props(m, o, g, q, hd, Rh, mid, Rt)
    return m

def props(m, o, g, q, hd, Rh, mid, Rt):
    for pr in o.get('prop', ()):
        hr, hl = g('RightHand'), g('LeftHand'); dr = unit(hr - g('RightForeArm')); dl = unit(hl - g('LeftForeArm')); pr_, pl_ = hr + dr * .08, hl + dl * .08
        if pr == 'sheet':     # laminated play sheet
            R = Rt @ eul(-35, 0, 0); m.box(pr_ + R @ np.array([-.09, .05, .02]), (.24, .32, .006), 'white', R)
            for i, c in enumerate(('red', 'blue', 'yellow', 'primary')): m.box(pr_ + R @ np.array([-.09, .16 - .075 * i, .024]), (.21, .04, .004), c, R); m.box(pr_ + R @ np.array([-.09, .16 - .075 * i, .016]), (.21, .04, .004), c, R)
        elif pr == 'clip':
            R = Rt @ eul(-50, 0, 0); c = (pr_ + pl_) / 2; m.box(c + R @ np.array([0, .06, .01]), (.24, .33, .012), 'wood', R); m.box(c + R @ np.array([0, .05, -.001]), (.21, .29, .006), 'white', R); m.box(c + R @ np.array([0, .21, -.004]), (.09, .03, .02), 'silver', R)
        elif pr == 'tablet':
            R = Rt @ eul(-50, 0, 0); c = (pr_ + pl_) / 2; m.box(c + R @ np.array([0, .05, .01]), (.3, .21, .018), 'blue', R); m.box(c + R @ np.array([0, .05, -.001]), (.26, .17, .004), 'screen', R)
        elif pr == 'bottles':   # six-pack bottle carrier in the left hand
            c = pl_ + np.array([0, -.17, 0]); m.box(c + [0, -.05, 0], (.17, .08, .26), 'charcoal'); m.box(c + [0, .08, 0], (.014, .2, .014), 'charcoal'); m.box(c + [0, .17, 0], (.02, .02, .18), 'charcoal')
            for x in (-.045, .045):
                for z in (-.08, 0, .08): m.tube([c + [x, -.06, z], c + [x, .07, z], c + [x, .085, z], c + [x, .13, z]], [.034, .034, .016, .01], ['orange' if False else 'secondary', 'white', 'white'], n=6)
        elif pr == 'towel':
            s = g('LeftArm'); m.box(s + Rt @ np.array([.07, -.085, .128]), (.13, .3, .02), 'white', Rt @ eul(-5, 0, 0)); m.box(s + Rt @ np.array([.07, .068, .0]), (.13, .02, .25), 'white', Rt); m.box(s + Rt @ np.array([.07, -.04, -.125]), (.13, .22, .02), 'white', Rt @ eul(-6, 0, 0))
        elif pr == 'ball':
            c = pr_ + np.array([-.02, 0, .06]); m.tube([c + Rt[:, 0] * t for t in (-.14, -.09, 0, .09, .14)], [.008, .06, .085, .06, .008], ['leather', 'leather', 'leather', 'leather'], Rt[:, 2], 8)
        elif pr == 'helmet':
            c = pr_ + np.array([.03, -.1, .02]); a = [(-.12, .1), (-.06, .125), (.02, .13), (.08, .1), (.115, .05), (.122, .012)]; R = eul(0, 90, 0)
            m.loft([ring(c + np.array([0, y, 0]), R, r * .9, r * 1.05, r * 1.05, 10, 2.1) for y, r in a], [['stripe' if i in (0, 9, 4, 5) and k > 1 else 'helmet' for i in range(10)] for k in range(5)], True, True)
            for y in (-.09, -.04, .01): m.tube([c + np.array([np.cos(t) * .16, y, np.sin(t) * .13]) for t in np.linspace(-1.1, 1.1, 5)], .009, 'mask', (0, 1, 0), 4)
        elif pr == 'wand':   # reporter's microphone
            m.tube([pr_, pr_ + unit(Rt[:, 1] * 1 + Rt[:, 2] * -.3) * .16], [.014, .016], 'black', n=6); m.tube([pr_ + unit(Rt[:, 1] - Rt[:, 2] * .3) * t for t in (.09, .14, .2, .225)], [.024, .034, .034, .01], ['blue', 'blue', 'charcoal'], n=8)
        elif pr == 'photo':  # still camera with a long white lens held at the eye
            f = Rh[:, 2]; c = hd + Rh @ np.array([.02, .1, .15]); m.box(c, (.14, .11, .075), 'black', Rh); m.box(c + Rh @ np.array([0, .07, 0]), (.06, .04, .06), 'black', Rh)
            m.tube([c + f * t for t in (.03, .1, .2, .3, .31, .4)], [.035, .042, .046, .055, .062, .064], ['black', 'white', 'white', 'white', 'black'], Rh[:, 0], 10); m.tube([c + f * .401, c + f * .404], [.052, .05], 'glass', Rh[:, 0], 10)
        elif pr == 'eng':    # broadcast camera on the right shoulder
            f = Rh[:, 2]; c = hd + Rh @ np.array([.17, .06, .04]); m.box(c, (.12, .17, .42), 'charcoal', Rh); m.box(c + Rh @ np.array([0, .115, -.03]), (.03, .04, .2), 'black', Rh); m.box(c + Rh @ np.array([-.0, -.01, -.26]), (.1, .13, .1), 'black', Rh)
            m.tube([c + f * t for t in (.2, .26, .38, .4)], [.045, .05, .06, .066], 'black', Rh[:, 0], 10); m.tube([c + f * .401, c + f * .405], [.054, .05], 'glass', Rh[:, 0], 10); m.box(c + f * .44, (.15, .11, .06), 'black', Rh); m.box(c + Rh @ np.array([-.09, .05, .13]), (.09, .06, .1), 'black', Rh); m.box(c + Rh @ np.array([0, .16, .12]), (.03, .04, .12), 'red', Rh)
        elif pr == 'dish':   # parabolic microphone
            f = Rt[:, 2]; c = (pr_ + pl_) / 2 + f * .1 + Rt[:, 1] * .1; n = 14; a = np.arange(n) / n * 2 * np.pi; R = [(.02, .0), (.12, .025), (.22, .08), (.29, .15)]
            rg = [c + f * z + np.outer(np.cos(a) * r, Rt[:, 0]) + np.outer(np.sin(a) * r, Rt[:, 1]) for r, z in R]; m.loft(rg, 'clear', False, False); rg2 = [x + f * .006 for x in rg][::-1]; m.loft(rg2, 'clear', False, False)
            # the inside faces the field
            m.tube([c + f * .0, c + f * .16], [.01, .02], 'black', Rt[:, 0], 6)
        elif pr == 'radio': m.box(g('Hips') + q('Hips') @ np.array([.17, .03, -.09]), (.05, .11, .035), 'black', q('Hips'))
        elif pr == 'lanyard':
            m.box(g('Spine') + Rt @ np.array([0, -.09, .137]), (.07, .1, .006), 'white', Rt); m.box(g('Spine') + Rt @ np.array([-.03, .03, .133]), (.01, .16, .006), 'secondary', Rt @ eul(8, 0, -14)); m.box(g('Spine') + Rt @ np.array([.03, .03, .133]), (.01, .16, .006), 'secondary', Rt @ eul(8, 0, 14))
        elif pr == 'whistle': m.box(g('Spine') + Rt @ np.array([.0, -.03, .137]), (.03, .02, .02), 'silver', Rt)
