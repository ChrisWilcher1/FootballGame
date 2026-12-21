"""Mesh parts with one palette slot per face, smooth or flat shading, and pose shapes (same topology, moved vertices)."""
import numpy as np
from rig import unit

SLOTS = ['jersey', 'pants', 'socks', 'helmet', 'mask', 'gloves', 'shoes', 'number', 'trimA', 'trimB', 'stripe', 'primary', 'secondary', 'accent',
         'white', 'black', 'charcoal', 'gray', 'silver', 'khaki', 'orange', 'yellow', 'red', 'blue', 'skin', 'lips', 'hairDark', 'hairBrown', 'hairGray',
         'navy', 'glass', 'leather', 'wood', 'clear', 'screen', 'teamDark']
S = {k: i for i, k in enumerate(SLOTS)}

class Mesh:
    def __init__(s): s.v, s.f, s.sl, s.flat, s.n = [], [], [], [], 0
    def add(s, verts, faces, slots, flat=False):
        """faces: triangles or quads (outward = cross(b-a, c-a)); slots: one name or a list per face."""
        verts = np.asarray(verts, float)
        if isinstance(slots, str): slots = [slots] * len(faces)
        for f, k in zip(faces, slots):
            f = [i + s.n for i in f]
            for a in range(1, len(f) - 1): s.f.append((f[0], f[a], f[a + 1])); s.sl.append(S[k]); s.flat.append(flat)
        s.v.append(verts); s.n += len(verts)
    def arrays(s): return np.vstack(s.v), np.array(s.f), np.array(s.sl), np.array(s.flat)

    # ---- shapes
    def box(s, c, size, slot, R=np.eye(3), o=None):
        """o: origin for R (defaults to the box's own center)."""
        c = np.asarray(c, float); h = np.asarray(size, float) / 2
        q = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]) * h
        p = (q @ R.T) + c if o is None else (q + c) @ R.T + np.asarray(o, float)
        F = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        s.add(p, F, slot, True)
    def loft(s, rings, slots, cap0=True, cap1=True, capslot=None):
        """rings: (K, N, 3) going round so that the skin faces out; slots[k][i] or slots[k] or one name."""
        rings = np.asarray(rings, float); K, N = rings.shape[:2]; F, L = [], []
        # winding check against the tube's own axis
        ax = rings[-1].mean(0) - rings[0].mean(0); c0 = rings[0].mean(0); a, b = rings[0][0] - c0, rings[0][N // 4] - c0
        ccw = np.cross(a, b) @ ax > 0
        for k in range(K - 1):
            for i in range(N):
                j = (i + 1) % N; q = (k * N + i, k * N + j, (k + 1) * N + j, (k + 1) * N + i)
                F.append(q if ccw else q[::-1]); sl = slots if isinstance(slots, str) else slots[k]; L.append(sl if isinstance(sl, str) else sl[i])
        v = [rings.reshape(-1, 3)]; n = K * N
        for on, k, rev in ((cap0, 0, True), (cap1, K - 1, False)):
            if not on: continue
            v.append(rings[k].mean(0)[None]); base = k * N; sl = slots if isinstance(slots, str) else slots[min(k, K - 2)]
            for i in range(N):
                j = (i + 1) % N; t = (n, base + i, base + j) if (ccw != rev) else (n, base + j, base + i)
                F.append(t); L.append(capslot or (sl if isinstance(sl, str) else sl[i]))
            n += 1
        s.add(np.vstack(v), F, L)
    def tube(s, pts, radii, slots, side=(1, 0, 0), n=8, cap0=True, cap1=True):
        """A tube through pts; radii: number or (across, front-back)."""
        pts = np.asarray(pts, float); K = len(pts); rings = []
        for k in range(K):
            d = unit(pts[min(k + 1, K - 1)] - pts[max(k - 1, 0)]); x = np.asarray(side, float); x = unit(x - d * (x @ d)); y = np.cross(d, x)
            r = radii[k] if hasattr(radii, '__len__') else radii; rx, ry = r if hasattr(r, '__len__') else (r, r)
            a = np.arange(n) / n * 2 * np.pi; rings.append(pts[k] + np.outer(np.cos(a) * rx, x) + np.outer(np.sin(a) * ry, y))
        s.loft(rings, slots, cap0, cap1)

def normals(v, f):
    fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); n = np.zeros_like(v)
    for k in range(3): np.add.at(n, f[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12), fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)

def ao(v, n, f, rays=32, reach=.9, seed=3, ground=True):
    """Sky-weighted ambient occlusion per vertex (0 dark .. 1 open)."""
    rng = np.random.default_rng(seed); d = rng.normal(size=(rays, 3)); d /= np.linalg.norm(d, axis=1, keepdims=True)
    a, e1, e2 = v[f[:, 0]], v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]; open_, tot = np.zeros(len(v)), np.zeros(len(v)); o = v + n * .012
    for r in d:
        w = np.maximum(n @ r, 0) * (.75 + .5 * max(r[1], 0) if r[1] > -.05 else .35); h = np.cross(r, e2); det = np.einsum('ij,ij->i', e1, h); ok = np.abs(det) > 1e-12; inv = np.where(ok, 1 / np.where(ok, det, 1), 0)
        idx = np.nonzero(w > 0)[0]; hit = np.zeros(len(v), bool)
        for s in range(0, len(idx), 400):
            I = idx[s:s + 400]; t0 = o[I][:, None] - a[None]; u = np.einsum('ijk,jk->ij', t0, h) * inv; q = np.cross(t0, e1[None]); w2 = (q @ r) * inv; t = np.einsum('ijk,jk->ij', q, e2) * inv
            hit[I] = ((u >= 0) & (w2 >= 0) & (u + w2 <= 1) & (t > 1e-3) & (t < reach) & ok).any(1)
        tot += w; open_ += w * ~hit
    return open_ / np.maximum(tot, 1e-9)

def finish(poses, shade_mul=None, rays=32):
    """poses: [(shape name, Mesh)], the first is the base. Returns split vertex arrays: pos, nrm, slot, shade, tris, shapes."""
    V0, F, SL, FL = poses[0][1].arrays()
    N0, FN0 = normals(V0, F); occ = ao(V0, N0, F, rays)
    if shade_mul is not None: occ = occ * shade_mul
    key, tri = {}, np.zeros_like(F); src = []
    for t in range(len(F)):
        for c in range(3):
            k = (F[t, c], SL[t], t if FL[t] else -1)
            # flat faces share a corner between the triangles of one plane
            if FL[t]: k = (F[t, c], SL[t], tuple(np.round(FN0[t], 2) + 0.0))
            if k not in key: key[k] = len(src); src.append((F[t, c], SL[t], t if FL[t] else -1))
            tri[t, c] = key[k]
    vi, sl, ft = np.array(src).T
    out = []
    for name, m in poses:
        v, f, _, _ = m.arrays(); assert len(v) == len(V0), name; n, fn = normals(v, f)
        out.append((name, v[vi], np.where(ft[:, None] >= 0, fn[np.maximum(ft, 0)], n[vi])))
    return dict(pos=out[0][1], nrm=out[0][2], slot=sl, shade=np.clip(occ[vi] / .85, 0, 1), tri=tri, shapes=[(n, p - out[0][1], q - out[0][2]) for n, p, q in out[1:]])
