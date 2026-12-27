#!/usr/bin/env python3
"""Checks models before they enter the game. Needs numpy and Pillow, not Blender or Unity. See README.md.

  check.py                               every player body in Resources/Players
  check.py model.glb --kind player|prop  a file from Meshy or Blender
"""
import argparse
import collections
import glob
import io
import os
import struct
import sys

import numpy as np
from PIL import Image

from glb import Glb

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../..")
BODIES = os.path.join(ROOT, "Assets/_Project/Resources/Players")

LIMITS = {
    # 14 players, up to three bodies on screen; most of a player's frame cost is triangles times 14
    "player": dict(tris=15000, height=(1.80, 2.00), texture=2048),
    "prop": dict(tris=10000, height=(0.02, 60.0), texture=2048),
}
BONE_DRIFT = 0.16       # metres a joint may sit from the original body's before poses stop fitting


class Report:
    def __init__(self, name):
        self.name, self.fails, self.warns, self.facts = name, [], [], []

    def need(self, ok, text):
        if not ok:
            self.fails.append(text)

    def prefer(self, ok, text):
        if not ok:
            self.warns.append(text)

    def show(self):
        print(f"{'FAIL' if self.fails else 'ok  '} {self.name}: {', '.join(self.facts)}")
        for f in self.fails:
            print(f"     FAIL  {f}")
        for w in self.warns:
            print(f"     look  {w}")
        return not self.fails


def weld(pos):
    """One number per place, so points split for uvs or normals count once."""
    return np.unique(np.round(pos / 1e-5).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1)


def islands(tri, n):
    """Number of the loose piece each triangle belongs to."""
    root = np.arange(n)
    while True:
        low = root[tri].min(1)
        new = root.copy()
        for c in range(3):
            np.minimum.at(new, tri[:, c], low)
        new = new[new]
        if (new == root).all():
            break
        root = new
    return np.unique(root[tri[:, 0]], return_inverse=True)[1]


def shape(r, pos, nrm, uv, tri, limit):
    """What any mesh has to get right."""
    r.facts.append(f"{len(tri):,} triangles")
    r.facts.append(f"{np.ptp(pos[:, 1]):.2f} m tall")
    r.need(np.isfinite(pos).all(), "some points are not numbers")
    r.need(len(tri) <= limit["tris"], f"{len(tri):,} triangles, the limit is {limit['tris']:,}: run clean.py")
    lo, hi = limit["height"]
    r.need(lo <= np.ptp(pos[:, 1]) <= hi, f"{np.ptp(pos[:, 1]):.2f} m tall, expected {lo} to {hi} m: wrong scale or lying down")
    r.need(abs(pos[:, 1].min()) < 0.03, f"lowest point is at {pos[:, 1].min():+.3f} m, not on the ground")

    a, b, c = pos[tri[:, 0]], pos[tri[:, 1]], pos[tri[:, 2]]
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2
    flat = int((area < 1e-10).sum())
    r.prefer(flat <= len(tri) * 0.001, f"{flat} triangles have no area")

    if nrm is None:
        r.fails.append("no normals")
    else:
        r.need((np.abs(np.linalg.norm(nrm, axis=1) - 1) < 0.02).mean() > 0.999, "normals are not one long")
        face = np.cross(b - a, c - a)
        agree = (face * nrm[tri].mean(1)).sum(1)[area > 1e-10] > 0
        r.need(agree.mean() > 0.97, f"{100 * (1 - agree.mean()):.0f}% of the triangles face the wrong way")
    if uv is None:
        r.fails.append("no texture coordinates")
    else:
        r.need(uv.min() > -0.001 and uv.max() < 1.001, "texture coordinates leave the picture")

    if len(tri) > 10 * limit["tris"]:
        r.facts.append("raw")       # straight from Meshy; loose pieces are counted once it is cleaned
        return
    ids = weld(pos)
    w = ids[tri]
    w_ok = (w[:, 0] != w[:, 1]) & (w[:, 1] != w[:, 2]) & (w[:, 0] != w[:, 2])
    piece = islands(w[w_ok], ids.max() + 1)
    size = np.bincount(piece)
    space = np.bincount(piece, area[w_ok])
    crumbs = int(((space < area.sum() * 2e-4) & (size < 60)).sum())
    r.facts.append(f"{len(size)} pieces")
    r.prefer(crumbs <= 5, f"{crumbs} loose crumbs: run clean.py")

def weights(r, w, joints, bones):
    r.need((np.abs(w.sum(1) - 1) < 0.01).all(), "bone weights don't add up to 1")
    r.need((w >= 0).all(), "negative bone weights")
    r.need(int(joints[w > 0].max()) < bones, "a point hangs on a bone that doesn't exist")


def left_right(r, pos, joints, w, names):
    """Left and right swapped gives a body whose arms cross; it comes from a mirrored export."""
    top = np.array(names, object)[joints[np.arange(len(joints)), w.argmax(1)]]
    left, right = pos[top == "LeftHand"], pos[top == "RightHand"]
    if len(left) and len(right):
        return left[:, 0].mean() - right[:, 0].mean()
    r.fails.append("no points hang on the hands")
    return 0


def picture(r, name, im, limit):
    side = max(im.size)
    r.need(side <= limit, f"{name} picture is {im.size[0]} x {im.size[1]}, the limit is {limit}: run clean.py")
    r.prefer(im.size[0] == im.size[1] and side & (side - 1) == 0, f"{name} picture is {im.size[0]} x {im.size[1]}, not a power of two")


def check_glb(path, kind):
    r = Report(os.path.basename(path))
    try:
        g = Glb(path)
        parts = g.parts()
    except (ValueError, KeyError, struct.error) as e:
        r.fails.append(f"can't be read: {e}")
        return r
    if not parts:
        r.fails.append("no mesh in the file")
        return r
    limit, at, stacks = LIMITS[kind], 0, collections.defaultdict(list)
    for p in parts:
        stacks["pos"].append(p["pos"])
        stacks["tri"].append(p["tri"] + at)
        at += len(p["pos"])
    join = lambda k: None if any(p[k] is None for p in parts) else np.concatenate([p[k] for p in parts])
    pos = np.concatenate(stacks["pos"])
    shape(r, pos, join("nrm"), join("uv"), np.concatenate(stacks["tri"]), limit)
    r.prefer(len(g.json.get("materials", [])) <= 1, f"{len(g.json.get('materials', []))} materials: each one is drawn separately")

    used = {}
    for m in g.json.get("materials", []):
        pbr = m.get("pbrMetallicRoughness", {})
        for name, t in (("colour", pbr.get("baseColorTexture")), ("normal", m.get("normalTexture"))):
            if t:
                used[name] = g.json["textures"][t["index"]]["source"]
    for name, i in used.items():
        picture(r, name, g.image(i), limit["texture"])
    r.prefer("colour" in used, "no colour picture")

    rigged = [p for p in parts if p["skin"] is not None]
    if rigged:
        bones = g.bones(rigged[0]["skin"])
        r.facts.append(f"{len(bones)} bones")
        for p in rigged:
            weights(r, p["weights"], p["joints"], len(bones))
        if kind == "player":
            want = dict(skeleton())
            missing, extra = sorted(set(want) - set(bones)), sorted(set(bones) - set(want))
            r.need(not missing, f"bones missing: {', '.join(missing)}")
            r.need(not extra, f"bones the game doesn't know: {', '.join(extra)}")
            wrong = [b for b in want if b in bones and bones[b] != want[b]]
            r.need(not wrong, f"bones on the wrong parent: {', '.join(wrong)}")
            if not missing:
                # .glb files face +z with the left hand at +x
                d = left_right(r, rigged[0]["pos"], rigged[0]["joints"], rigged[0]["weights"], list(bones))
                r.need(d > 0, "left and right are swapped, or the model faces backwards")
    elif kind == "player":
        r.prefer(False, "no skeleton yet: rig it before it goes in the game")
    return r


def read_body(path):
    """The game's own mesh file; the layout is described in PlayerSkin.cs."""
    with open(path, "rb") as f:
        b = f.read()
    if b[:4] != b"FGS1":
        raise ValueError("not a body file")
    nb, nv, ni = struct.unpack_from("<iii", b, 4)
    o, names, parents, rest = 16, [], [], []
    for _ in range(nb):
        n = b[o]
        names.append(b[o + 1:o + 1 + n].decode())
        o += 1 + n
        p, *at = struct.unpack_from("<i3f", b, o)
        parents.append(p)
        rest.append(at)
        o += 16

    def take(kind, count, width):
        nonlocal o
        a = np.frombuffer(b, kind, count * width, o).reshape(count, width)
        o += a.nbytes
        return a

    pos, nrm, uv = take("<f4", nv, 3), take("<f4", nv, 3), take("<f4", nv, 2)
    joints, w = take("u1", nv, 4), take("<f4", nv, 4)
    tri = take("<u2" if nv < 65536 else "<i4", ni // 3, 3).astype(np.int64)
    numbers = 0
    if o < len(b):
        if b[o:o + 4] != b"NUM1":
            raise ValueError(f"{len(b) - o} bytes left over at the end")
        numbers = struct.unpack_from("<i", b, o + 4)[0]
    return dict(names=names, parents=parents, rest=np.array(rest), pos=pos.astype(float), nrm=nrm, uv=uv, joints=joints, w=w, tri=tri, numbers=numbers)


def skeleton():
    """(bone, parent) in the game's order, from the original body."""
    b = read_body(os.path.join(BODIES, "player_fgs.bytes"))
    return [(n, b["names"][p] if p >= 0 else "") for n, p in zip(b["names"], b["parents"])]


def check_body(path, first):
    name = os.path.basename(path)[:-len("_fgs.bytes")]
    r = Report(f"body '{name}'")
    try:
        b = read_body(path)
    except (ValueError, struct.error) as e:
        r.fails.append(f"can't be read: {e}")
        return r
    shape(r, b["pos"], b["nrm"], b["uv"], b["tri"], LIMITS["player"])
    weights(r, b["w"], b["joints"], len(b["names"]))
    r.need(b["names"] == first["names"] and b["parents"] == first["parents"], "the skeleton differs from the one the animations use")
    if b["names"] == first["names"]:
        off = np.linalg.norm(b["rest"] - first["rest"], axis=1)
        r.facts.append(f"joints within {100 * off.max():.0f} cm")
        r.need(off.max() < BONE_DRIFT, f"{b['names'][int(off.argmax())]} sits {100 * off.max():.0f} cm from where the poses expect it")
        # Unity faces +z with the left hand at -x
        r.need(left_right(r, b["pos"], b["joints"], b["w"], b["names"]) < 0, "left and right are swapped, or the model faces backwards")

    maps, folder = {}, os.path.dirname(path)
    for k in ("parts", "skin", "detail", "normal"):
        f = os.path.join(folder, f"{name}_{k}.bytes")
        if os.path.exists(f):
            with open(f, "rb") as h:
                maps[k] = Image.open(io.BytesIO(h.read()))
                maps[k].load()
            picture(r, k, maps[k], 1024)
        elif k in ("parts", "skin", "detail"):
            r.fails.append(f"{name}_{k}.bytes is missing")
    r.need(len({m.size for m in maps.values()}) <= 1, "the maps have different sizes")
    if "normal" in maps:
        r.need(b["numbers"] == 2, "jersey number patches for chest and back are missing")
        blue = np.asarray(maps["normal"].convert("RGB"))[..., 2]
        r.need(np.median(blue) > 180, "the normal map isn't a normal map")
    if "parts" in maps:
        # Uniforms are painted from eight part numbers. Any other red value is a leftover of the model's own colours,
        # and that is how brand-like marks from a generated model could reach the screen.
        red = np.unique(np.asarray(maps["parts"].convert("RGB"))[..., 0])
        stray = [int(v) for v in red if v % 32 != 16]
        r.need(not stray, f"the part map holds colours that are not parts: {stray[:6]}")
    return r


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("files", nargs="*")
    ap.add_argument("--kind", choices=sorted(LIMITS), default="player")
    ap.add_argument("--bodies", default=BODIES, help="folder with *_fgs.bytes, when no .glb is given")
    a = ap.parse_args()
    if a.files:
        ok = [check_glb(f, a.kind).show() for f in a.files]
    else:
        first = read_body(os.path.join(BODIES, "player_fgs.bytes"))
        ok = [check_body(f, first).show() for f in sorted(glob.glob(os.path.join(a.bodies, "*_fgs.bytes")))]
        if not ok:
            print("no bodies found")
    return 0 if ok and all(ok) else 1


if __name__ == "__main__":
    sys.exit(main())
