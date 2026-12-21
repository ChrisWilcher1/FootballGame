"""The pose library. Hands are measured from between the shoulders in the torso's frame; k = 'P' player in pads, 'S' staff."""
FOOT = {'P': (.165, -.03), 'S': (.085, 0.)}    # ankle height, ankle z
def feet(k, wl=.13, wr=.13, zl=0., zr=0., yl=-10, yr=10):
    y, z = FOOT[k]; return dict(fl=(-wl, y, z + zl), fr=(wr, y, z + zr), yl=yl, yr=yr)
def w(k, x): return x + (.075 if k == 'P' else 0)

def hands(k, kind):
    H = {
        'down': dict(hl=(-w(k, .25), -.5, .05), hr=(w(k, .25), -.5, .05), el=(-.5, 0, -1), er=(.5, 0, -1)),
        'hips': dict(hl=(-w(k, .17), -.38, .04), hr=(w(k, .17), -.38, .04), el=(-1, 0, -.35), er=(1, 0, -.35)),
        'collar': dict(hl=(-.1, -.09, .2 if k == 'P' else .16), hr=(.1, -.09, .2 if k == 'P' else .16), el=(-.7, -1, .1), er=(.7, -1, .1)),
        'crossed': dict(hl=(.05, -.25, .23 if k == 'P' else .18), hr=(-.05, -.2, .26 if k == 'P' else .21), el=(-1, -.8, 0), er=(1, -.8, 0)),
        'behind': dict(hl=(-.05, -.42, -.2), hr=(.05, -.42, -.2), el=(-1, 0, -.3), er=(1, 0, -.3)),
        'sheet': dict(hl=(-w(k, .2), -.5, .06), hr=(.14, -.26, .32), el=(-.4, 0, -1), er=(.8, -.8, -.3)),
        'clip': dict(hl=(-.08, -.28, .3), hr=(.12, -.24, .3), el=(-.8, -.8, -.3), er=(.8, -.8, -.3)),
        'point': dict(hl=(-w(k, .17), -.38, .04), hr=(.3, .02, .5), el=(-1, 0, -.35), er=(.6, -1, 0)),
        'helmet': dict(hl=(-w(k, .25), -.5, .05), hr=(w(k, .27), -.46, .08), el=(-.5, 0, -1), er=(.5, 0, -1)),
        'clap': dict(hl=(-.03, -.16, .36), hr=(.03, -.16, .36), el=(-.9, -.6, 0), er=(.9, -.6, 0)),
        'up': dict(hl=(-w(k, .25), .46, .08), hr=(w(k, .25), .46, .08), el=(-1, 0, .3), er=(1, 0, .3)),
        'fistR': dict(hl=(-w(k, .2), -.3, .2), hr=(w(k, .2), .45, .1), el=(-1, 0, -.4), er=(1, 0, .2)),
        'head': dict(hl=(-.12, .17, .04), hr=(.12, .17, .04), el=(-1, .1, .3), er=(1, .1, .3)),
        'knees': dict(hl=(-.17, -.42, .28), hr=(.17, -.42, .28), el=(-1, 0, .1), er=(1, 0, .1)),
    }
    return dict(H[kind])

def stand(k, kind, **o):
    p = dict(hip=(0, -.012, 0), t=(2, 0, 0), h=(0, 0, 0)); p.update(feet(k)); p.update(hands(k, kind)); p.update(o); return p
def mod(p, **o): q = dict(p); q.update(o); return q

def same_(b): return {k: b[k] for k in ('hl', 'hr', 'el', 'er')}

def shapes(k, base, idle='same', cheer='up', seated=False):
    """base + idle (weight on the other leg, a look round), cheer (up on the toes, arms up), slump (head down), two stride poses."""
    hx, hy, hz = base['hip']; tx, ty, tz = base['t']; y, z0 = FOOT[k]
    out = [('base', base)]
    out.append(('idle', mod(base, hip=(hx + .035, hy - .012, hz), t=(tx + 2, ty + 7, tz - 3), h=(base['h'][0] + 3, base['h'][1] + 16, 0), **({} if idle == 'same' else hands(k, idle)))))
    if seated:
        out.append(('cheer', mod(base, hip=(hx, hy, hz), t=(-4, 0, 0), h=(-8, 0, 0), **(same_(base) if cheer == 'same_' else hands(k, cheer)))))
        out.append(('slump', mod(base, t=(tx + 14, 0, 0), h=(38, 0, 0))))
        return out
    f = feet(k, .16, .16); up = .055
    out.append(('cheer', mod(base, hip=(0, .04, 0), t=(-5, 0, 0), h=(-10, 0, 0), **(same_(base) if cheer == 'same_' else hands(k, cheer)), fl=(-.16, y + up, z0 - .02), fr=(.16, y + up, z0 - .02), tl=24, tr=24)))
    out.append(('slump', mod(base, hip=(hx, hy - .015, hz), t=(tx + 15, 0, 0), h=(44, 0, 0), **hands(k, 'hips'))))
    for nm, s in (('walkA', 1), ('walkB', -1)):
        a, b = (y, z0 + .27, -12), (y + .1, z0 - .27, 38)
        L, R = (a, b) if s > 0 else (b, a)
        out.append((nm, mod(base, hip=(0, -.045, 0), t=(7, 6 * s, 0), h=(3, 0, 0), fl=(-.1, L[0], L[1]), tl=L[2], fr=(.1, R[0], R[1]), tr=R[2], yl=0, yr=0)))
    return out
