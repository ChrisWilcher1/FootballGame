"""Bakes the sideline: python3 build.py  ->  Resources/Sideline/sideline.bytes  (see README.md for the layout)."""
import os, struct, sys
import numpy as np
from mesh import finish, SLOTS
from poses import *
import props, staff, players
OUT = os.path.join(players.ROOT, 'Assets', '_Project', 'Resources', 'Sideline')

SEAT = dict(hip=(0, -.40, -.02), p=(-4, 0, 0), t=(16, 0, 0), h=(-4, 0, 0))
def seat(k, **o):
    y, z = FOOT[k]; p = dict(SEAT); p.update(fl=(-.17, y, .42), fr=(.19, y, .36), yl=-12, yr=14); p.update(hands(k, 'knees')); 
    if k == 'P': p['hip'] = (0, -.47, -.02)
    p.update(o); return p
def kneel(k, **o):
    y, z = FOOT[k]; p = dict(hip=(0, -.44, .0), p=(2, 0, 0), t=(8, 0, 0), h=(-3, 0, 0), fl=(-.14, y, .34), fr=(.13, y + .1, -.44), tr=62, yl=-6, yr=4, kr=(0, -1, .6)); p.update(hands(k, 'knees')); p.update(hl=(-.14, -.33, .34), hr=(.02, -.33, .33)); p.update(o); return p

EX = None
def catalog():
    B = players.Body(); P = {}
    def pl(name, num, base, **k): P[name] = EX.submit(finish, B.build(num, shapes('P', base, **k)))
    pl('sub_down', '54', stand('P', 'down'), idle='hips')
    pl('sub_hips', '88', stand('P', 'hips', **feet('P', .17, .15, .04, -.04)), idle='down', cheer='clap')
    pl('sub_collar', '22', stand('P', 'collar', t=(0, 0, 0)), idle='same', cheer='up')
    pl('sub_cross', '71', stand('P', 'crossed', **feet('P', .19, .17)), cheer='fistR')
    pl('sub_lean', '35', stand('P', 'hips', hip=(.04, -.02, 0), t=(9, -14, 2), h=(2, -10, 0)), idle='collar')
    pl('sub_sit', '96', seat('P'), seated=True, cheer='up')
    pl('sub_sit2', '17', seat('P', t=(4, 8, 0), h=(0, 14, 0), hl=(-.2, -.4, .26), hr=(.12, -.3, .3)), seated=True, cheer='clap')
    pl('sub_kneel', '43', kneel('P'), seated=True, cheer='fistR')
    def st(name, o, base, rays=32, **k): P[name] = EX.submit(finish, [(n, staff.person(p, o)) for n, p in shapes('S', base, **k)], None, rays)
    jersey = dict(top='jersey', sleeve='trimA', pants='pants', shorts=False, shoes='shoes', belt='white')
    st('sub_bare', dict(jersey, prop=('helmet',), hair='hairDark', longsleeve=False), stand('S', 'helmet'), idle='same', cheer='fistR')
    st('coach_head', dict(top='primary', zip='secondary', longsleeve=True, pants='khaki', belt='black', shoes='white', hat='primary', hatfront='secondary', headset=True, belly=.035, hair='hairGray', prop=('sheet',)), stand('S', 'sheet'), cheer='fistR')
    st('coach_cross', dict(top='gray', sleeve='primary', pants='khaki', belt='black', hat='primary', headset=True, belly=.02, hair='hairBrown', beard=True, prop=('whistle',)), stand('S', 'crossed', **feet('S', .15, .15)), cheer='clap')
    st('coach_clip', dict(top='charcoal', zip='primary', longsleeve=True, pants='black', shoes='white', hat='secondary', bill='primary', hair='hairDark', prop=('clip', 'lanyard')), stand('S', 'clip', h=(16, 0, 0)), cheer='same_')
    st('coach_point', dict(top='primary', sleeve='primary', pants='charcoal', belt='black', headset=True, bald=True, belly=.03, prop=('radio',)), stand('S', 'point'), idle='hips', cheer='clap')
    st('coach_knees', dict(top='white', sleeve='primary', pants='khaki', belt='black', hat='primary', headset=True, belly=.02, hair='hairGray'), stand('S', 'hips', hip=(0, -.1, -.1), t=(32, 0, 0), h=(-4, 0, 0), hl=(-.14, -.47, .24), hr=(.14, -.47, .24)), idle='same', cheer='up')
    st('staff_tablet', dict(top='gray', longsleeve=True, pants='black', shoes='white', hat='beanie', hair='hairBrown', prop=('tablet', 'lanyard')), stand('S', 'clip', h=(18, 0, 0)), cheer='fistR')
    st('trainer', dict(top='white', sleeve='primary', pants='black', shorts=True, shoes='white', hair='hairDark', beard=True, glove='blue', prop=('towel', 'radio')), stand('S', 'hips'), idle='down', cheer='clap')
    st('water', dict(top='secondary', pants='charcoal', shorts=True, shoes='white', hat='primary', hair='hairDark', prop=('bottles',)), stand('S', 'down'), cheer='fistR')
    st('ballkid', dict(top='primary', pants='black', shorts=True, shoes='white', hair='hairBrown', prop=('ball',)), stand('S', 'sheet', hr=(.1, -.3, .24)), cheer='clap')
    st('official', dict(stripes=True, longsleeve=True, pants='black', legstripe=True, belt='black', hat='black', stripecap=True, hair='hairDark', prop=('whistle',)), stand('S', 'behind'), idle='hips', cheer='up')
    st('chain', dict(top='white', vest='orange', longsleeve=True, pants='black', shoes='black', hat='white', hair='hairGray', belly=.03), stand('S', 'down', hr=(.16, -.16, .3), er=(.8, -.8, -.3)), cheer='same_')
    st('photo_stand', dict(top='charcoal', vest='blue', plate='white', longsleeve=True, pants='khaki', shoes='charcoal', hair='hairDark', ponytail=True, prop=('photo',)), stand('S', 'collar', hl=(-.02, .06, .42), hr=(.12, .1, .2), el=(-.5, -1, 0), er=(1, -.8, 0), t=(4, 0, 0)), cheer='same_')
    st('photo_kneel', dict(top='gray', vest='blue', plate='white', longsleeve=True, pants='charcoal', shoes='black', hat='black', hair='hairBrown', prop=('photo',)), kneel('S', hl=(-.02, .06, .42), hr=(.12, .1, .2), el=(-.5, -1, 0), er=(1, -.8, 0), t=(4, 0, 0)), seated=True, cheer='same_')
    st('eng', dict(top='black', longsleeve=True, vest='yellow', plate='white', pants='charcoal', shoes='black', hat='charcoal', hair='hairDark', headset=False, prop=('eng',)), stand('S', 'collar', hl=(.02, .02, .3), hr=(.2, .13, .3), el=(-.6, -1, 0), er=(1, -.6, 0), h=(0, 0, -5), **feet('S', .17, .17, .1, -.1)), cheer='same_')
    st('dish', dict(top='navy', longsleeve=True, vest='yellow', pants='black', shoes='black', headset=True, hair='hairBrown', beard=True, prop=('dish',)), stand('S', 'clip', hl=(-.12, -.12, .36), hr=(.12, -.12, .36)), cheer='same_')
    st('tvop', dict(top='navy', longsleeve=True, pants='khaki', shoes='black', headset=True, hat='navy', hair='hairDark'), stand('S', 'clip', hl=(-.16, -.2, .42), hr=(.16, -.2, .42), t=(5, 0, 0), **feet('S', .14, .14, .06, -.12)), cheer='same_')
    st('tvseat', dict(top='navy', longsleeve=True, pants='khaki', shoes='black', headset=True, hat='navy', hair='hairBrown'), seat('S', t=(3, 0, 0), h=(0, 0, 0), hl=(-.1, -.1, .46), hr=(.1, -.1, .46), el=(-.8, -.8, 0), er=(.8, -.8, 0)), seated=True, cheer='same_')
    st('reporter', dict(top='red', longsleeve=True, pants='black', shoes='black', hair='hairBrown', longhair=True, prop=('wand', 'radio')), stand('S', 'down', hr=(.07, -.17, .24), er=(.8, -.8, -.2), **feet('S', .1, .1)), cheer='same_')
    st('security', dict(top='yellow', longsleeve=True, pants='black', shoes='black', hat='black', shades=False, belly=.03, hair='hairDark', prop=('radio',)), stand('S', 'behind', **feet('S', .16, .16)), idle='crossed', cheer='same_')
    Q = {}
    for n, f in props.ALL.items(): Q[n] = EX.submit(finish, [('base', f())], None, 64)
    return {n: d.result() for n, d in P.items()}, {n: d.result() for n, d in Q.items()}

def write(path, P, Q):
    b = bytearray(b'SDL1'); items = [(n, d, 0) for n, d in P.items()] + [(n, d, 1) for n, d in Q.items()]
    b += struct.pack('<i', len(items))
    def s(t): e = t.encode(); return bytes([len(e)]) + e
    def p16(a): return np.clip(np.round(a * 8000), -32767, 32767).astype('<i2').tobytes()
    def n8(a, k=127): return np.clip(np.round(a * k), -127, 127).astype('i1').tobytes()
    for n, d, kind in items:
        nv, nt = len(d['pos']), len(d['tri']); assert nv < 65536
        b += s(n) + struct.pack('<Biii', kind, nv, nt * 3, len(d['shapes'])); b += p16(d['pos']) + n8(d['nrm']) + d['slot'].astype('u1').tobytes() + np.round(d['shade'] * 255).astype('u1').tobytes() + d['tri'].astype('<u2').tobytes()
        for sn, dp, dn in d['shapes']: b += s(sn) + p16(dp) + n8(dn, 63)   # normal deltas run -2..2
    os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'wb').write(bytes(b)); return len(b)

if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    EX = ProcessPoolExecutor(4)
    P, Q = catalog()
    for n, d in {**P, **Q}.items():
        lo, hi = d['pos'].min(0), d['pos'].max(0); print(f"{n:13s} verts {len(d['pos']):5d} tris {len(d['tri']):5d}  y {lo[1]:+.3f}..{hi[1]:.2f}  x {lo[0]:+.2f}..{hi[0]:+.2f}  shade {d['shade'].min():.2f}..{d['shade'].mean():.2f}")
    print('bytes', write(os.path.join(OUT, 'sideline.bytes'), P, Q), 'slots', len(SLOTS))
