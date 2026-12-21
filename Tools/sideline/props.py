"""Sideline furniture and gear. Every prop stands on y = 0, front toward +z (the field)."""
import numpy as np
from rig import eul
from mesh import Mesh
from staff import ring

SEG = {'0': 'abcdef', '1': 'bc', '2': 'abged', '3': 'abgcd', '4': 'fgbc', '5': 'afgcd', '6': 'afgedc', '7': 'abc', '8': 'abcdefg', '9': 'abcdfg', 'G': 'afedcG'}
def digits(m, text, c, h, slot, sg=1, R=np.eye(3), o=(0, 0, 0)):
    """Block numerals facing +z (sg=1) or -z, centered on c in the frame R at o."""
    wd, st, gap = h * .56, h * .19, h * .16; tot = len(text) * wd + (len(text) - 1) * gap
    for d, ch in enumerate(text):
        u0 = -tot / 2 + d * (wd + gap); B = {'a': (0, h - st, wd, h), 'd': (0, 0, wd, st), 'g': (0, h / 2 - st / 2, wd, h / 2 + st / 2), 'f': (0, h / 2, st, h), 'e': (0, 0, st, h / 2), 'b': (wd - st, h / 2, wd, h), 'c': (wd - st, 0, wd, h / 2), 'G': (wd / 2, h / 2 - st / 2, wd, h / 2 + st / 2)}
        for s in SEG[ch]:
            xa, ya, xb, yb = B[s]; q = np.array([[u0 + x, y - h / 2, 0] for x, y in ((xa, ya), (xb, ya), (xb, yb), (xa, yb))]); q[:, 0] *= -sg; q = q + np.asarray(c)
            f = (0, 1, 2, 3); n = np.cross(q[1] - q[0], q[2] - q[0])
            if n[2] * sg < 0: f = f[::-1]
            m.add(q @ R.T + np.asarray(o), [f], slot, True)

def cyl(m, c, r, h, slot, n=12, top=None, r2=None):
    c = np.asarray(c, float); a = [ring(c + [0, y, 0], np.eye(3), q, q, q, n, 2) for y, q in ((0, r), (h, r2 or r))]
    m.loft(a, slot, False, True, top)
def wheel(m, c, r, w, slot='black'):
    c = np.asarray(c, float); m.tube([c - [w / 2, 0, 0], c + [w / 2, 0, 0]], r, slot, (0, 1, 0), 12); m.tube([c - [w / 2 + .01, 0, 0], c + [w / 2 + .01, 0, 0]], r * .5, 'silver', (0, 1, 0), 8)

def bench():
    m = Mesh(); L = 4.4
    for z, y in ((-.02, .46), (.14, .46), (.3, .46)): m.box((0, y, z), (L, .035, .14), 'silver')
    for y in (.66, .84): m.box((0, y, -.17 - (y - .6) * .2), (L, .15, .03), 'primary')
    m.box((0, .84, -.203), (L * .4, .07, .012), 'secondary')
    for x in (-1.9, -.65, .65, 1.9):
        m.box((x, .22, .28), (.05, .44, .05), 'gray'); m.box((x, .45, -.16), (.05, .9, .05), 'gray'); m.box((x, .06, .06), (.05, .05, .5), 'gray')
    # things left on and under it
    m.box((-1.45, .52, .16), (.34, .05, .26), 'white', eul(0, 12, 0)); m.box((1.7, .5, .1), (.3, .02, .4), 'secondary', eul(0, -20, 0))
    for x, s in ((-.3, 'primary'), (1.15, 'black')): m.tube([(x - .28, .16, .08), (x - .2, .16, .08), (x + .2, .16, .08), (x + .28, .16, .08)], [.08, .15, .15, .08], s, (0, 1, 0), 8)
    return m
def cooler_on(m, x, y, z, slot='orange'):
    cyl(m, (x, y, z), .185, .46, slot, 12, None, .2); cyl(m, (x, y + .46, z), .21, .05, 'white', 12); cyl(m, (x, y + .51, z), .07, .025, 'white', 8); m.box((x, y + .08, z + .2), (.04, .05, .06), 'white')
    m.box((x, y + .28, z + .192), (.2, .12, .02), 'white')
def drinks():
    """Folding table with two big coolers, cup stacks and bottles, team-color skirt."""
    m = Mesh(); m.box((0, .74, 0), (1.9, .04, .72), 'white'); m.box((0, .5, .355), (1.86, .46, .015), 'primary'); m.box((0, .5, -.355), (1.86, .46, .015), 'primary'); m.box((0, .5, .365), (.5, .2, .01), 'secondary')
    for x in (-.85, .85):
        for z in (-.3, .3): m.box((x, .37, z), (.035, .74, .035), 'gray')
    cooler_on(m, -.55, .76, -.05); cooler_on(m, .05, .76, -.05)
    for i, (x, z, h) in enumerate(((.42, -.12, .3), (.54, -.1, .22), (.45, .04, .26), (.66, -.14, .34), (.6, .06, .16))): cyl(m, (x, .76, z), .036, h, 'white' if i % 2 else 'orange', 7, None, .042)
    for i in range(5): x = -.75 + i * .1; cyl(m, (x, .76, .25), .033, .17, 'secondary', 6); cyl(m, (x, .93, .25), .016, .05, 'white', 5)
    return m
def trunk():
    """Two road cases, metal corners, one with gear on top."""
    m = Mesh()
    for (x, y, z), (a, b, c), yaw in (((-.35, .42, 0), (1.05, .62, .62), 0), ((.72, .36, .05), (.72, .5, .56), 8)):
        R = eul(0, yaw, 0); m.box((x, y, z), (a, b, c), 'charcoal', R)
        for dy in (-b / 2 + .02, .1, b / 2 - .02): m.box((x, y + dy, z), (a + .015, .035, c + .015), 'silver', R)
        for dx in (-a / 2, a / 2): m.box(np.array([x, y, z]) + R @ np.array([dx, 0, 0]), (.035, b + .015, c + .015), 'silver', R)
        m.box(np.array([x, y - .1, z]) + R @ np.array([0, 0, c / 2 + .006]), (a * .4, b * .28, .006), 'primary', R)
        for dx in (-a * .38, a * .38):
            for dz in (-c * .36, c * .36): wheel(m, np.array([x, .055, z]) + R @ np.array([dx, 0, dz]), .055, .035)
    m.box((-.5, .76, 0), (.42, .07, .34), 'white', eul(0, 15, 0)); m.box((-.08, .76, .08), (.24, .06, .2), 'secondary', eul(0, -12, 0))
    return m
def medtable():
    m = Mesh(); m.box((0, .76, 0), (1.85, .09, .66), 'primary'); m.box((-.72, .85, 0), (.32, .1, .5), 'white')
    for x in (-.75, .75):
        m.box((x, .36, .24), (.045, .72, .045), 'silver'); m.box((x, .36, -.24), (.045, .72, .045), 'silver'); m.box((x, .3, 0), (.035, .035, .5), 'silver')
    m.box((.55, .9, 0), (.4, .2, .28), 'red'); m.box((.55, .9, .146), (.16, .045, .008), 'white'); m.box((.55, .9, .146), (.045, .16, .008), 'white'); m.box((.55, 1.02, 0), (.14, .03, .03), 'black')
    return m
def fan():
    """Big misting fan on a stand."""
    m = Mesh(); cyl(m, (0, 0, 0), .34, .05, 'charcoal', 12); m.box((0, .7, -.05), (.06, 1.3, .06), 'charcoal'); c = np.array([0, 1.45, .0]); a = np.arange(16) / 16 * 2 * np.pi
    def r(R, z): return c + np.stack([np.cos(a) * R, np.sin(a) * R, np.full(16, z)], 1)
    m.loft([r(.46, -.12), r(.48, -.02), r(.46, .12)], 'black', False, False); m.loft([r(.44, .12), r(.46, .0), r(.44, -.12)], 'charcoal', False, False)
    for k in range(4): m.box(c, (.86, .12, .02), 'silver', eul(0, 0, k * 45) @ eul(18, 0, 0))
    m.tube([c + [0, 0, -.18], c + [0, 0, .06]], .1, 'charcoal', n=8)
    return m
def net():
    """Kicking net: frame, dark panel with a target, a ball and tee in front."""
    m = Mesh(); W, H = 1.9, 2.3
    for x in (-W / 2, W / 2): m.tube([(x, 0, .5), (x, .5, .12), (x, H, 0)], .025, 'silver', n=6); m.tube([(x, .5, .12), (x, 0, -.5)], .025, 'silver', n=6)
    m.tube([(-W / 2, H, 0), (W / 2, H, 0)], .025, 'silver', (0, 1, 0), 6)
    for i in range(9): x = -W / 2 + W * (i + .5) / 9; m.box((x, 1.28, .03), (.012, 2., .012), 'black')
    for i in range(9): m.box((0, .35 + i * .225, .03), (W, .012, .012), 'black')
    m.box((0, 1.25, .0), (.9, .9, .02), 'charcoal')
    m.box((0, 1.25, .015), (.45, .45, .01), 'primary'); m.box((0, 1.25, .022), (.2, .2, .01), 'white')
    return m
def ballrack():
    m = Mesh()
    for x in (-.5, .5): m.box((x, .45, 0), (.04, .9, .04), 'silver'); m.box((x, .03, 0), (.05, .05, .5), 'silver')
    for y in (.35, .62, .89):
        for z in (-.09, .09): m.box((0, y - .07, z), (1.04, .02, .02), 'silver')
        for i in range(4): c = np.array([-.36 + i * .24, y, 0]); m.tube([c + [0, 0, t] for t in (-.14, -.09, 0, .09, .14)], [.006, .055, .08, .055, .006], 'leather', n=8)
    return m
def marker(text):
    """Sideline yard marker: a wedge board with the yard number, readable from the field and from behind."""
    m = Mesh(); W, H = .62 if len(text) > 1 else .5, .78
    for s, R in ((1, eul(-14, 0, 0)), (-1, eul(14, 0, 0))):
        o = np.array([0, 0, s * .2]); m.box((0, H / 2, -s * .006), (W + .07, H + .035, .03), 'white', R, o); m.box((0, H / 2, 0), (W, H - .035, .035), 'orange', R, o); m.box((0, H - .06, s * .019), (W * .96, .04, .005), 'white', R, o); m.box((0, .06, s * .019), (W * .96, .04, .005), 'white', R, o)
        digits(m, text, (0, H * .5, s * .023), .42, 'white', s, R, o)
    return m
def tvtripod():
    """Broadcast camera on a tripod (its operator is a person)."""
    m = Mesh(); top = np.array([0, 1.25, 0])
    for a in (90, 210, 330): e = np.array([np.cos(np.radians(a)) * .5, .02, np.sin(np.radians(a)) * .5]); m.tube([e, top], [.02, .032], 'charcoal', n=6)
    m.box((0, 1.32, 0), (.16, .12, .2), 'black'); c = np.array([0, 1.56, .05]); m.box(c, (.24, .32, .5), 'gray'); m.box(c + [0, .18, -.05], (.18, .04, .3), 'charcoal')
    m.tube([c + [0, 0, t] for t in (.25, .3, .72, .76)], [.11, .125, .135, .14], 'black', n=12); m.tube([c + [0, 0, .762], c + [0, 0, .77]], [.12, .11], 'glass', n=12); m.box(c + [0, .01, .84], (.32, .25, .12), 'black')
    m.box(c + [0, .2, -.2], (.2, .14, .12), 'black'); m.box(c + [0, .2, -.263], (.15, .1, .006), 'screen'); m.box(c + [.1, .26, .1], (.05, .05, .05), 'red')
    for x in (-.1, .1): m.tube([(x, 1.34, -.05), (x * 1.8, 1.2, -.5)], .014, 'black', n=5)
    return m
def camcart():
    """The tall sideline camera cart: a low platform truck, a mast and a raised seat with a camera (faces the field, +z)."""
    m = Mesh(); m.box((0, .42, 0), (2.7, .2, 1.25), 'charcoal'); m.box((0, .55, 0), (2.6, .05, 1.2), 'gray'); m.box((0, .42, .632), (2.4, .1, .01), 'secondary'); m.box((-1.05, .8, 0), (.5, .5, 1.1), 'charcoal')
    for x in (-.95, .95):
        for z in (-.55, .55): c = np.array([x, .26, z]); m.tube([c - [0, 0, .1], c + [0, 0, .1]], .26, 'black', n=12); m.tube([c - [0, 0, .11], c + [0, 0, .11]], .13, 'silver', n=8)
    m.box((.35, 1.15, 0), (.24, 1.2, .24), 'silver'); m.box((.35, 1.78, 0), (1.15, .07, 1.1), 'gray')
    for x in (-.2, .9):
        for z in (-.52, .52): m.box((x, 2.1, z), (.03, .62, .03), 'silver')
    m.box((.35, 2.4, -.52), (1.13, .03, .03), 'silver'); 
    for x in (-.2, .9): m.box((x, 2.4, 0), (.03, .03, 1.07), 'silver')
    m.box((.35, 2.0, -.2), (.42, .4, .36), 'black'); m.box((.35, 2.36, -.38), (.42, .5, .06), 'black')
    c = np.array([.35, 2.78, .62]); m.tube([(.35, 1.8, .45), (.35, 2.6, .55)], .04, 'charcoal', n=6); m.box(c, (.24, .28, .46), 'gray'); m.tube([c + [0, 0, t] for t in (.22, .3, .6, .64)], [.1, .12, .125, .13], 'black', n=12); m.box(c + [0, 0, .7], (.3, .22, .1), 'black')
    m.box(c + [0, .16, -.2], (.2, .14, .1), 'black')
    m.tube([(-1.1, 1.05, .2), (-1.1, 2.9, .2)], .025, 'silver', n=6); m.tube([(-1.1, 2.9, .2), (-1.1, 2.93, .2)], [.3, .02], 'clear', n=10)
    return m
def medcart():
    """The cart that waits in the tunnel corner: green-gray utility cart with a flat bed."""
    m = Mesh(); m.box((0, .45, -.1), (1.35, .3, 2.5), 'teamDark'); m.box((0, .68, .85), (1.3, .35, .55), 'teamDark'); m.box((0, .66, -.85), (1.38, .1, 1.15), 'gray'); m.box((0, .78, -.85), (1.1, .12, 1.0), 'white'); m.box((0, .72, .25), (1.2, .16, .5), 'black'); m.box((0, 1.0, .02), (1.2, .45, .1), 'black')
    for x in (-.6, .6):
        for z in (-.95, .85): wheel(m, (x, .28, z), .28, .2)
        for z in (.0, .95): m.box((x, 1.3, z), (.04, 1.2, .04), 'black')
    m.box((0, 1.92, .48), (1.36, .05, 1.2), 'white'); m.box((0, .7, 1.13), (.9, .12, .01), 'silver'); m.box((0, 1.05, .72), (.4, .04, .04), 'black'); m.box((0, 1.98, .48), (.4, .08, .12), 'red')
    return m
def phones():
    """Coaches' table: tablets in a shaded stand and the handset to the booth."""
    m = Mesh(); m.box((0, .5, 0), (.9, 1., .5), 'primary'); m.box((0, 1.02, 0), (.98, .04, .58), 'charcoal'); m.box((0, 1.55, -.22), (.98, 1.05, .03), 'charcoal'); m.box((0, 2.06, .03), (1., .03, .56), 'charcoal')
    for x in (-.24, .24): m.box((x, 1.42, -.17), (.36, .26, .03), 'blue', eul(8, 0, 0)); m.box((x, 1.42, -.152), (.31, .21, .008), 'screen', eul(8, 0, 0))
    m.box((0, .55, .255), (.5, .3, .01), 'secondary')
    return m
def loose():
    """Small things on the grass: a towel, two bottles, a helmet, a spare ball."""
    m = Mesh(); m.box((0, .02, 0), (.5, .03, .3), 'white', eul(0, 25, 0)); 
    for x, z in ((.5, .1), (.58, .02)): cyl(m, (x, 0, z), .034, .19, 'white', 7); cyl(m, (x, .19, z), .018, .05, 'secondary', 5)
    a = [(0., .1), (.05, .125), (.13, .13), (.2, .1), (.235, .05), (.243, .01)]; m.loft([ring(np.array([-.5, y, .1]), np.eye(3), r * .9, r * 1.05, r * 1.05, 10, 2.1) for y, r in a], [['stripe' if i in (2, 7) else 'helmet' for i in range(10)]] * 5, False)
    for y in (.03, .08): m.tube([np.array([-.5 + np.cos(t) * .13, y, .1 + np.sin(t) * .17]) for t in np.linspace(.5, 2.64, 5)], .009, 'mask', (0, 1, 0), 4)
    return m
ALL = dict(bench=bench, drinks=drinks, trunk=trunk, medtable=medtable, fan=fan, net=net, ballrack=ballrack, tvtripod=tvtripod, camcart=camcart, medcart=medcart, phones=phones, loose=loose,
           **{f'mark{t}': (lambda t=t: marker(t)) for t in ('G', '10', '20', '30', '40', '50')})
