"""Poses for the sideline people: one small skeleton solver used by the player body (skinned) and the staff bodies (lofted).
Unity space: x right, y up, z forward, meters. Rotation matrices act on column vectors."""
import numpy as np

def eul(x=0., y=0., z=0.):
    """Unity's euler order (z, then x, then y), degrees."""
    a, b, c = np.radians([x, y, z])
    rx = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    ry = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    rz = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return ry @ rx @ rz

def unit(v):
    v = np.asarray(v, float); return v / max(np.linalg.norm(v), 1e-9)

def fromto(a, b):
    a, b = unit(a), unit(b); c = np.cross(a, b); d = float(a @ b)
    if d < -0.99999:
        p = unit(np.cross(a, [1, 0, 0] if abs(a[0]) < .9 else [0, 1, 0])); return 2 * np.outer(p, p) - np.eye(3)
    k = np.array([[0, -c[2], c[1]], [c[2], 0, -c[0]], [-c[1], c[0], 0]])
    return np.eye(3) + k + k @ k / (1 + d)

def blend(A, B, t):
    """Rotation part way from A to B."""
    R = B @ A.T; ang = np.arccos(np.clip((np.trace(R) - 1) / 2, -1, 1))
    if ang < 1e-6: return A
    ax = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]) / (2 * np.sin(ang)); a = ang * t
    k = np.array([[0, -ax[2], ax[1]], [ax[2], 0, -ax[0]], [-ax[1], ax[0], 0]])
    return (np.eye(3) + np.sin(a) * k + (1 - np.cos(a)) * k @ k) @ A

def ik(root, target, l1, l2, hint):
    """Two-bone chain: the middle joint and the reached end."""
    d = np.asarray(target, float) - root; n = np.linalg.norm(d); r = np.clip(n, abs(l1 - l2) + 1e-3, (l1 + l2) * .999)
    u = d / max(n, 1e-9); end = root + u * r
    a = (l1 * l1 - l2 * l2 + r * r) / (2 * r); h = np.sqrt(max(l1 * l1 - a * a, 0))
    p = np.asarray(hint, float) - u * (np.asarray(hint, float) @ u)
    return root + u * a + unit(p) * h, end

class Skeleton:
    """names, parents, rest positions. solve() gives every bone's world position and rotation for a pose dict:
    hip (offset from the rest hip), p/t/h (euler of pelvis, torso, head), hl/hr hand targets and el/er elbow hints in the
    torso's frame measured from between the shoulders, fl/fr ankle targets (world x, y, z), yl/yr foot yaw, kl/kr knee hints,
    tl/tr foot pitch (heel up)."""
    def __init__(s, names, par, rest): s.n, s.p, s.r = list(names), list(par), np.asarray(rest, float); s.i = {k: i for i, k in enumerate(s.n)}
    def solve(s, pose):
        R0 = lambda k: s.r[s.i[k]]
        N = len(s.n); P = np.zeros((N, 3)); Q = [np.eye(3)] * N
        rp, rt, rh = eul(*pose.get('p', (0, 0, 0))), eul(*pose.get('t', (0, 0, 0))), eul(*pose.get('h', (0, 0, 0)))
        rot = {'Hips': rp, 'Spine02': blend(rp, rt, .4), 'Spine01': blend(rp, rt, .75), 'Spine': rt, 'neck': blend(rt, rh, .5),
               'Head': rh, 'head_end': rh, 'headfront': rh, 'LeftShoulder': rt, 'RightShoulder': rt}
        def place(k):
            i = s.i[k]; q = s.p[i]
            P[i] = s.r[i] + np.asarray(pose.get('hip', (0, 0, 0)), float) if q < 0 else P[q] + Q[q] @ (s.r[i] - s.r[q])
        for k in ('Hips', 'Spine02', 'Spine01', 'Spine', 'neck', 'Head', 'head_end', 'headfront', 'LeftShoulder', 'RightShoulder'):
            if k in s.i: place(k); Q[s.i[k]] = rot[k]
        for k in ('LeftArm', 'RightArm', 'LeftUpLeg', 'RightUpLeg'): place(k)
        mid = (P[s.i['LeftArm']] + P[s.i['RightArm']]) / 2
        def limb(a, b, c, target, hint, base):
            ia, ib, ic = s.i[a], s.i[b], s.i[c]
            l1, l2 = np.linalg.norm(s.r[ib] - s.r[ia]), np.linalg.norm(s.r[ic] - s.r[ib])
            m, e = ik(P[ia], target, l1, l2, hint)
            Q[ia] = fromto(base @ (s.r[ib] - s.r[ia]), m - P[ia]) @ base; P[ib] = m
            Q[ib] = fromto(Q[ia] @ (s.r[ic] - s.r[ib]), e - m) @ Q[ia]; P[ic] = e
        limb('LeftArm', 'LeftForeArm', 'LeftHand', mid + rt @ np.asarray(pose['hl'], float), rt @ np.asarray(pose.get('el', (-.4, 0, -1)), float), rt)
        limb('RightArm', 'RightForeArm', 'RightHand', mid + rt @ np.asarray(pose['hr'], float), rt @ np.asarray(pose.get('er', (.4, 0, -1)), float), rt)
        Q[s.i['LeftHand']] = Q[s.i['LeftForeArm']]; Q[s.i['RightHand']] = Q[s.i['RightForeArm']]
        for sd, f, y, k, t in (('Left', 'fl', 'yl', 'kl', 'tl'), ('Right', 'fr', 'yr', 'kr', 'tr')):
            limb(sd + 'UpLeg', sd + 'Leg', sd + 'Foot', np.asarray(pose[f], float), np.asarray(pose.get(k, (0, 0, 1)), float), rp)
            # the foot keeps the rest pose's own toe-out plus this yaw, and pitches onto the toe
            base = -8 if sd == 'Left' else 8
            Q[s.i[sd + 'Foot']] = eul(pose.get(t, 0), pose.get(y, 0) - base * 0, 0)
            i = s.i[sd + 'ToeBase']; P[i] = P[s.i[sd + 'Foot']] + Q[s.i[sd + 'Foot']] @ (s.r[i] - s.r[s.i[sd + 'Foot']]); Q[i] = Q[s.i[sd + 'Foot']]
        return P, Q

def staff_skeleton(h=1.0, shoulder=.185, hipw=.095):
    names = ['Hips', 'Spine02', 'Spine01', 'Spine', 'neck', 'Head', 'LeftShoulder', 'LeftArm', 'LeftForeArm', 'LeftHand', 'RightShoulder', 'RightArm',
             'RightForeArm', 'RightHand', 'LeftUpLeg', 'LeftLeg', 'LeftFoot', 'LeftToeBase', 'RightUpLeg', 'RightLeg', 'RightFoot', 'RightToeBase']
    par = [-1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20]
    r = {'Hips': (0, .95, 0), 'Spine02': (0, 1.06, 0), 'Spine01': (0, 1.18, 0), 'Spine': (0, 1.3, 0), 'neck': (0, 1.46, -.01), 'Head': (0, 1.52, .008)}
    for sd, x in (('Left', -1), ('Right', 1)):
        r.update({sd + 'Shoulder': (x * .05, 1.4, 0), sd + 'Arm': (x * shoulder, 1.4, 0), sd + 'ForeArm': (x * (shoulder + .03), 1.12, 0), sd + 'Hand': (x * (shoulder + .05), .88, .02),
                  sd + 'UpLeg': (x * hipw, .92, 0), sd + 'Leg': (x * hipw, .5, .01), sd + 'Foot': (x * hipw, .085, 0), sd + 'ToeBase': (x * hipw, .03, .13)})
    return Skeleton(names, par, np.array([r[n] for n in names]) * h)
