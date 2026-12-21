"""Substitutes in uniform: the game's own player model cut down to a sideline budget, colors turned into palette slots."""
import io, os, sys
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
import fast_simplification
from rig import Skeleton
from mesh import Mesh, S, SLOTS
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '..', '..')
sys.path.insert(0, os.path.join(HERE, '..', 'player_detail'))
import fgs
RES = os.path.join(ROOT, 'Assets', '_Project', 'Resources', 'Players')
PART = ['skin', 'jersey', 'pants', 'socks', 'helmet', 'mask', 'gloves', 'shoes']

def tex(n): return np.asarray(Image.open(io.BytesIO(open(os.path.join(RES, f'player_{n}.bytes'), 'rb').read())))

class Body:
    def __init__(s, tris=1250):
        d = fgs.load(os.path.join(RES, 'player_fgs.bytes')); s.sk = Skeleton(d['names'], d['par'], d['rest'])
        parts = tex('parts'); H, W = parts.shape[:2]
        # weld the UV seams, then cut down
        q, first, inv = np.unique(np.round(d['pos'], 5), axis=0, return_index=True, return_inverse=True); inv = inv.ravel()
        wt = inv[d['tri']]; wt = wt[(wt[:, 0] != wt[:, 1]) & (wt[:, 1] != wt[:, 2]) & (wt[:, 0] != wt[:, 2])]
        v, f = fast_simplification.simplify(q.astype(np.float32), wt.astype(np.int32), target_count=tris, agg=7)
        s.v, s.f = v.astype(float), f.astype(int)
        # skin weights from the closest original vertex
        near = cKDTree(d['pos']).query(s.v)[1]; s.bi, s.bw = d['bi'][near], d['bw'][near] / d['bw'][near].sum(1, keepdims=True)
        # paint: sample the original surface densely, each new face takes the most common paint around it
        rng = np.random.default_rng(1); A, B, C = (d['pos'][d['tri'][:, k]] for k in range(3)); area = np.linalg.norm(np.cross(B - A, C - A), axis=1)
        t = rng.choice(len(area), 260000, p=area / area.sum()); u = np.sqrt(rng.random(len(t))); r = rng.random(len(t)); bc = np.stack([1 - u, u * (1 - r), u * r], 1)
        P = np.einsum('ij,ijk->ik', bc, d['pos'][d['tri'][t]]); Nn = np.einsum('ij,ijk->ik', bc, d['nrm'][d['tri'][t]]); uv = np.einsum('ij,ijk->ik', bc, d['uv'][d['tri'][t]])
        px = np.clip((uv[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - uv[:, 1]) * H).astype(int), 0, H - 1)
        part = np.minimum(parts[py, px, 0] // 32, 7)
        # stripes and bands are cut in as clean lines below, so the paint only needs the big areas here
        lab = np.array([S[PART[p]] for p in part])
        N0 = np.zeros_like(s.v); fn = np.cross(s.v[s.f[:, 1]] - s.v[s.f[:, 0]], s.v[s.f[:, 2]] - s.v[s.f[:, 0]])
        for k in range(3): np.add.at(N0, s.f[:, k], fn)
        N0 /= np.maximum(np.linalg.norm(N0, axis=1, keepdims=True), 1e-9); tree = cKDTree(np.hstack([P, Nn * .03]))
        def paint(p, n):
            j = tree.query(np.hstack([p, n * .03]), k=9)[1]; v = np.zeros((len(p), len(SLOTS)))
            for c in range(9): np.add.at(v, (np.arange(len(p)), lab[j[:, c]]), 1)
            return v.argmax(1)
        s.cut_paint(paint, N0)
        sd = lambda c: np.sign(c[:, 0])
        s.band(lambda v: v[:, 0], -.021, .021, 'helmet', 'stripe', lambda c: c[:, 1] > 1.66)
        s.band(lambda v: v[:, 1], .36, .4, 'socks', 'trimA'); s.band(lambda v: v[:, 1], .325, .36, 'socks', 'trimB')
        d_ = np.array([-.065, -.272]); d_ /= np.linalg.norm(d_)   # down the upper arm, mirrored
        ax = lambda v: (np.abs(v[:, 0]) - .231) * -d_[0] + (v[:, 1] - 1.5) * d_[1]
        s.band(ax, .105, .135, 'jersey', 'trimA', lambda c: np.abs(c[:, 0]) > .2); s.band(ax, .135, .155, 'jersey', 'trimB', lambda c: np.abs(c[:, 0]) > .2)
    def _add(s, i, j, t):
        """A new vertex part way along an edge, skinned between its ends."""
        s.v = np.vstack([s.v, s.v[i] + (s.v[j] - s.v[i]) * t]); k = i if t < .5 else j; s.bi = np.vstack([s.bi, s.bi[k]]); s.bw = np.vstack([s.bw, s.bw[k]]); return len(s.v) - 1
    def cut_paint(s, paint, N0):
        """Splits the triangles that straddle two colors along the color border."""
        vl = paint(s.v, N0); E = {}; nf, ns = [], []
        ed = np.unique(np.sort(np.vstack([s.f[:, [0, 1]], s.f[:, [1, 2]], s.f[:, [2, 0]]]), 1), axis=0); ed = ed[vl[ed[:, 0]] != vl[ed[:, 1]]]
        T = np.linspace(.06, .94, 12); L = np.stack([paint(s.v[ed[:, 0]] * (1 - t) + s.v[ed[:, 1]] * t, N0[ed[:, 0]] * (1 - t) + N0[ed[:, 1]] * t) for t in T], 1)
        for (i, j), l in zip(ed, L):
            first = l == vl[i]; t = T[np.argmin(first)] if not first.all() else .94; E[i, j] = s._add(i, j, float(np.clip(t, .08, .92)))
        for a, b, c in s.f:
            la, lb, lc = vl[a], vl[b], vl[c]
            if la == lb == lc: nf.append((a, b, c)); ns.append(la); continue
            g = lambda i, j: E[(i, j) if i < j else (j, i)]
            if la == lb or lb == lc or la == lc:
                while vl[a] == vl[b] or vl[a] == vl[c]: a, b, c = b, c, a   # a is the odd one out
                x, y = g(a, b), g(a, c); nf += [(a, x, y), (x, b, c), (x, c, y)]; ns += [vl[a], vl[b], vl[b]]
            else:
                x, y, z = g(a, b), g(b, c), g(c, a); m = s._add(x, y, .5); s.v[m] = (s.v[x] + s.v[y] + s.v[z]) / 3
                nf += [(a, x, m), (a, m, z), (b, y, m), (b, m, x), (c, z, m), (c, m, y)]; ns += [la, la, lb, lb, lc, lc]
        s.f, s.slot = np.array(nf), np.array(ns)
    def band(s, fn, lo, hi, on, slot, where=None):
        """Recolors the part of one color between two parallel planes, cutting triangles exactly on them."""
        for lim in (lo, hi):
            d = fn(s.v) - lim; d = np.where(np.abs(d) < 1e-4, 1e-4, d); nf, ns, E = [], [], {}
            for (a, b, c), sl in zip(s.f, s.slot):
                q = d[[a, b, c]] > 0
                if sl != S[on] or q.all() or not q.any(): nf.append((a, b, c)); ns.append(sl); continue
                while (d[a] > 0) == (d[b] > 0) or (d[a] > 0) == (d[c] > 0): a, b, c = b, c, a
                def g(i, j):
                    k = (min(i, j), max(i, j))
                    if k not in E: E[k] = s._add(k[0], k[1], d[k[0]] / (d[k[0]] - d[k[1]]))
                    return E[k]
                x, y = g(a, b), g(a, c); nf += [(a, x, y), (x, b, c), (x, c, y)]; ns += [sl] * 3
            s.f, s.slot = np.array(nf), np.array(ns)
        c = s.v[s.f].mean(1); k = fn(c); on_ = (s.slot == S[on]) & (k > lo) & (k < hi)
        if where is not None: on_ &= where(c)
        s.slot[on_] = S[slot]
    def number(s, m_v, m_f, m_s, bi, bw, text, front):
        """Jersey numerals as thin plates laid on the chest or back (rest pose)."""
        SEG = {'0': 'abcdef', '1': 'bc', '2': 'abged', '3': 'abgcd', '4': 'fgbc', '5': 'afgcd', '6': 'afgedc', '7': 'abc', '8': 'abcdefg', '9': 'abcdfg'}
        h = .2 if front else .25; wd = h * .56; st = h * .2; gap = h * .16; y0 = 1.21 if front else 1.18; tot = len(text) * wd + (len(text) - 1) * gap
        A, B, C = (s.v[s.f[:, k]] for k in range(3)); jer = np.ones(len(s.f), bool); sg = 1. if front else -1.
        def surf(x, y):
            # ray along z from outside
            e1, e2 = B - A, C - A; det = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]; ok = np.abs(det) > 1e-10; dd = np.where(ok, det, 1)
            px, py = x - A[:, 0], y - A[:, 1]; u = (px * e2[:, 1] - py * e2[:, 0]) / dd; v = (e1[:, 0] * py - e1[:, 1] * px) / dd
            hit = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6); z = A[:, 2] + u * e1[:, 2] + v * e2[:, 2]
            hit &= np.isin(s.slot, [S['jersey'], S['trimA'], S['trimB']])
            if not hit.any(): return None
            i = np.nonzero(hit)[0][np.argmax(z[hit] * sg)]; b = np.array([1 - u[i] - v[i], u[i], v[i]]); return z[i], s.f[i][np.argmax(b)]
        for d, ch in enumerate(text):
            # u runs to the reader's right: seen from the front that is the wearer's left (-x)
            u0 = -tot / 2 + d * (wd + gap); R = {'a': (0, h - st, wd, h), 'd': (0, 0, wd, st), 'g': (0, h / 2 - st / 2, wd, h / 2 + st / 2), 'f': (0, h / 2, st, h), 'e': (0, 0, st, h / 2), 'b': (wd - st, h / 2, wd, h), 'c': (wd - st, 0, wd, h / 2)}
            for q, seg in enumerate(SEG[ch]):
                xa, ya, xb, yb = R[seg]; nx = 3 if xb - xa > st * 1.5 else 1; ny = 2 if yb - ya > st * 1.5 else 1; idx = {}
                for i in range(nx + 1):
                    for j in range(ny + 1):
                        x = (u0 + xa + (xb - xa) * i / nx) * -sg; y = y0 + ya + (yb - ya) * j / ny; hit = surf(x, y)
                        if hit is None: idx[i, j] = None; continue
                        idx[i, j] = len(m_v); m_v.append((x, y, hit[0] + sg * (.013 + .0006 * q))); bi.append(s.bi[hit[1]]); bw.append(s.bw[hit[1]])
                for i in range(nx):
                    for j in range(ny):
                        c = [idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]]
                        if None in c: continue
                        p = [np.array(m_v[k]) for k in c]
                        if np.cross(p[1] - p[0], p[2] - p[0])[2] * sg < 0: c = c[::-1]
                        m_f += [(c[0], c[1], c[2]), (c[0], c[2], c[3])]; m_s += [S['number']] * 2
    def build(s, num, poses):
        nv, nf, ns, bi, bw = [], [], [], [], []
        if num: s.number(nv, nf, ns, bi, bw, num, True); s.number(nv, nf, ns, bi, bw, num, False)
        out = []
        for name, p in poses:
            P, Q = s.sk.solve(p); Q = np.array(Q); m = Mesh()
            def skin(v, bi, bw): return np.einsum('ij,ijk->ik', bw, np.einsum('ijkl,ijl->ijk', Q[bi], v[:, None] - s.sk.r[bi]) + P[bi])
            m.add(skin(s.v, s.bi, s.bw), s.f, [SLOTS[k] for k in s.slot])
            if nv: m.add(skin(np.array(nv), np.array(bi), np.array(bw)), nf, [SLOTS[k] for k in ns])
            # soles on the ground whatever the pose
            out.append((name, m))
        return out
