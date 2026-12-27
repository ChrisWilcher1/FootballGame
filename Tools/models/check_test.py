#!/usr/bin/env python3
"""Breaks a good model in the ways that have gone wrong before and makes sure check.py says so."""
import io
import json
import os
import shutil
import struct
import tempfile
import unittest

import numpy as np
from PIL import Image

import check

GOOD = os.path.join(check.BODIES, "player_fgs.bytes")


def write_body(path, b):
    with open(path, "wb") as f:
        f.write(b"FGS1" + struct.pack("<iii", len(b["names"]), len(b["pos"]), b["tri"].size))
        for n, p, r in zip(b["names"], b["parents"], b["rest"]):
            f.write(bytes([len(n)]) + n.encode() + struct.pack("<i3f", p, *r))
        for k, kind in (("pos", "<f4"), ("nrm", "<f4"), ("uv", "<f4"), ("joints", "u1"), ("w", "<f4"), ("tri", "<u2")):
            f.write(b[k].astype(kind).tobytes())


def write_box(path, size, side=64):
    """A box standing on the ground, as a .glb with one colour picture."""
    x, y, z = np.array(size) / 2
    pos, nrm, uv, tri = [], [], [], []
    for axis in range(3):
        for way in (1, -1):
            n = np.zeros(3)
            n[axis] = way
            u, v = np.roll(n, 1), np.roll(n, 2)
            tri += [[len(pos) + k for k in t] for t in ((0, 1, 2), (0, 2, 3))]
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                pos.append((n + a * u * way + b * v) * [x, y, z] + [0, y, 0])
                nrm.append(n)
                uv.append([(a + 1) / 2, (b + 1) / 2])
    png = io.BytesIO()
    Image.new("RGB", (side, side), "red").save(png, "PNG")
    blobs = [np.array(pos, "<f4").tobytes(), np.array(nrm, "<f4").tobytes(), np.array(uv, "<f4").tobytes(), np.array(tri, "<u2").tobytes(), png.getvalue()]
    views, data = [], b""
    for blob in blobs:
        views.append(dict(buffer=0, byteOffset=len(data), byteLength=len(blob)))
        data += blob + b"\0" * (-len(blob) % 4)
    acc = lambda i, kind, count, width: dict(bufferView=i, componentType=kind, count=count, type=width)
    doc = dict(asset=dict(version="2.0"), scenes=[dict(nodes=[0])], nodes=[dict(mesh=0)],
               meshes=[dict(primitives=[dict(attributes=dict(POSITION=0, NORMAL=1, TEXCOORD_0=2), indices=3, material=0)])],
               materials=[dict(pbrMetallicRoughness=dict(baseColorTexture=dict(index=0)))], textures=[dict(source=0)],
               images=[dict(bufferView=4, mimeType="image/png")], bufferViews=views, buffers=[dict(byteLength=len(data))],
               accessors=[acc(0, 5126, 24, "VEC3"), acc(1, 5126, 24, "VEC3"), acc(2, 5126, 24, "VEC2"), acc(3, 5123, 36, "SCALAR")])
    head = json.dumps(doc).encode()
    head += b" " * (-len(head) % 4)
    with open(path, "wb") as f:
        f.write(b"glTF" + struct.pack("<II", 2, 12 + 8 + len(head) + 8 + len(data)))
        f.write(struct.pack("<I4s", len(head), b"JSON") + head + struct.pack("<I4s", len(data), b"BIN\0") + data)


class Bodies(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, self.dir)
        self.first = check.read_body(GOOD)
        self.body = check.read_body(GOOD)
        for k in ("parts", "skin", "detail"):
            shutil.copy(os.path.join(check.BODIES, f"player_{k}.bytes"), os.path.join(self.dir, f"test_{k}.bytes"))

    def fails(self):
        path = os.path.join(self.dir, "test_fgs.bytes")
        write_body(path, self.body)
        return " | ".join(check.check_body(path, self.first).fails)

    def test_the_games_own_body_passes(self):
        self.assertEqual("", self.fails())

    def test_wrong_scale(self):
        self.body["pos"] = self.body["pos"] * 100
        self.assertIn("wrong scale", self.fails())

    def test_floating(self):
        self.body["pos"] = self.body["pos"] + [0, 0.1, 0]
        self.assertIn("not on the ground", self.fails())

    def test_too_many_triangles(self):
        self.body["tri"] = np.concatenate([self.body["tri"]] * 2)
        self.assertIn("the limit is 15,000", self.fails())

    def test_inside_out(self):
        self.body["tri"] = self.body["tri"][:, ::-1]
        self.assertIn("face the wrong way", self.fails())

    def test_facing_backwards(self):
        for k in ("pos", "nrm", "rest"):
            self.body[k] = self.body[k] * [-1, 1, -1]
        self.assertIn("faces backwards", self.fails())

    def test_renamed_bone(self):
        self.body["names"][3] = "Chest"
        self.assertIn("skeleton differs", self.fails())

    def test_moved_joint(self):
        self.body["rest"][5] += [0, 0.3, 0]
        self.assertIn(f"{self.body['names'][5]} sits 30 cm", self.fails())

    def test_weights_that_do_not_add_up(self):
        self.body["w"] = self.body["w"] * 0.5
        self.assertIn("don't add up", self.fails())

    def test_missing_map(self):
        os.remove(os.path.join(self.dir, "test_skin.bytes"))
        self.assertIn("test_skin.bytes is missing", self.fails())

    def test_model_colours_left_in_the_part_map(self):
        path = os.path.join(self.dir, "test_parts.bytes")
        with Image.open(path) as im:
            im = im.convert("RGB")
        im.paste((250, 250, 250), (500, 500, 520, 510))
        im.save(path, "PNG")
        self.assertIn("colours that are not parts: [250]", self.fails())

    def test_oversized_map(self):
        path = os.path.join(self.dir, "test_skin.bytes")
        Image.new("RGB", (2048, 2048)).save(path, "PNG")
        self.assertIn("the limit is 1024", self.fails())


class Files(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, self.dir)
        self.path = os.path.join(self.dir, "box.glb")

    def test_a_good_prop_passes(self):
        write_box(self.path, (0.6, 1.2, 0.6))
        r = check.check_glb(self.path, "prop")
        self.assertEqual(([], []), (r.fails, r.warns))

    def test_a_prop_in_centimetres(self):
        write_box(self.path, (60, 120, 60))
        self.assertIn("wrong scale", " ".join(check.check_glb(self.path, "prop").fails))

    def test_a_picture_that_is_too_big(self):
        write_box(self.path, (0.6, 1.2, 0.6), 4096)
        self.assertIn("4096 x 4096", " ".join(check.check_glb(self.path, "prop").fails))

    def test_a_file_that_is_not_a_model(self):
        with open(self.path, "wb") as f:
            f.write(b"<html>expired link</html>")
        self.assertIn("can't be read", " ".join(check.check_glb(self.path, "prop").fails))


if __name__ == "__main__":
    unittest.main()
