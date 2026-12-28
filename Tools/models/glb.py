"""Reads a .glb (what Meshy and Blender export) with numpy alone, so the checks run anywhere."""
import io
import json
import struct

import numpy as np
from PIL import Image

TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    def __init__(self, path):
        with open(path, "rb") as f:
            data = f.read()
        if data[:4] != b"glTF":
            raise ValueError(f"not a .glb file: {path}")
        self.bin, at = b"", 12
        while at + 8 <= len(data):
            size, kind = struct.unpack_from("<I4s", data, at)
            chunk = data[at + 8:at + 8 + size]
            if kind == b"JSON":
                self.json = json.loads(chunk)
            elif kind == b"BIN\0":
                self.bin = chunk
            at += 8 + size
        for e in self.json.get("extensionsRequired", []):
            raise ValueError(f"needs {e}, which this reader doesn't know")

    def accessor(self, i):
        a = self.json["accessors"][i]
        view = self.json["bufferViews"][a["bufferView"]]
        kind, width = np.dtype(TYPES[a["componentType"]]), WIDTH[a["type"]]
        start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        step = view.get("byteStride", kind.itemsize * width)
        out = np.ndarray((a["count"], width), kind, self.bin, start, (step, kind.itemsize)).copy()
        if a.get("normalized") and kind.kind != "f":
            out = out.astype(float) / np.iinfo(kind).max
        return out

    def image(self, i):
        """The picture, its colours still unread, so asking for the size is quick."""
        view = self.json["bufferViews"][self.json["images"][i]["bufferView"]]
        start = view.get("byteOffset", 0)
        return Image.open(io.BytesIO(self.bin[start:start + view["byteLength"]]))

    def matrices(self):
        """World matrix of every node."""
        nodes = self.json["nodes"]
        world = [None] * len(nodes)

        def local(n):
            if "matrix" in n:
                return np.array(n["matrix"], float).reshape(4, 4).T
            m = np.eye(4)
            x, y, z, w = n.get("rotation", [0, 0, 0, 1])
            m[:3, :3] = np.array([
                [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(n.get("scale", [1, 1, 1]))
            m[:3, 3] = n.get("translation", [0, 0, 0])
            return m

        children = {c for n in nodes for c in n.get("children", [])}
        stack = [(i, np.eye(4)) for i in range(len(nodes)) if i not in children]
        while stack:
            i, up = stack.pop()
            world[i] = up @ local(nodes[i])
            stack += [(c, world[i]) for c in nodes[i].get("children", [])]
        return world

    def parts(self):
        """Every mesh part placed in the scene: points, normals, uvs, triangles, and joints + weights when rigged (or None)."""
        world, out = self.matrices(), []
        for i, n in enumerate(self.json["nodes"]):
            if "mesh" not in n:
                continue
            for p in self.json["meshes"][n["mesh"]]["primitives"]:
                if p.get("mode", 4) != 4:
                    continue
                at = p["attributes"]
                get = lambda k: self.accessor(at[k]) if k in at else None
                pos = get("POSITION").astype(float)
                # a rigged mesh is placed by its bones, not by its own node
                if "skin" not in n:
                    pos = pos @ world[i][:3, :3].T + world[i][:3, 3]
                tri = self.accessor(p["indices"])[:, 0].astype(np.int64) if "indices" in p else np.arange(len(pos))
                out.append(dict(pos=pos, nrm=get("NORMAL"), uv=get("TEXCOORD_0"), joints=get("JOINTS_0"), weights=get("WEIGHTS_0"),
                                tri=tri.reshape(-1, 3), skin=n.get("skin"), material=p.get("material")))
        return out

    def bones(self, skin=0):
        """Names of the bones, and the name of each one's parent."""
        nodes, joints = self.json["nodes"], self.json["skins"][skin]["joints"]
        up = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
        return {nodes[j].get("name", ""): nodes[up[j]].get("name", "") if up.get(j) in joints else "" for j in joints}
