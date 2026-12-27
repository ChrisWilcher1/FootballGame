"""One picture of several models side by side, for the eye: whole from the front, turned, and the top close up. See README.md.

  python compare.py out.jpg raw.glb clean/model.glb clean/model_lod1.glb
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SIZE = (420, 640)


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(path))
    bpy.context.view_layer.update()
    at = np.concatenate([np.array([o.matrix_world @ v.co for v in o.data.vertices]) for o in bpy.data.objects if o.type == "MESH" and not o.hide_render and len(o.data.polygons) > 100])
    tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
    return at.min(0), at.max(0), tris


def stage():
    s = bpy.context.scene
    s.render.engine, s.cycles.device, s.cycles.samples = "CYCLES", "CPU", 12
    s.cycles.use_denoising = False
    s.render.resolution_x, s.render.resolution_y = SIZE
    s.view_settings.view_transform = "Standard"
    s.world = bpy.data.worlds.new("sky")
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.8, 0.9, 1)
    s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.rotation_euler = 2.6, 0.05, (math.radians(50), 0, math.radians(35))
    cam = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    cam.data.type = "ORTHO"
    s.collection.objects.link(sun)
    s.collection.objects.link(cam)
    s.camera = cam
    return s, cam


def main():
    out, files = sys.argv[1], sys.argv[2:]
    sheet = Image.new("RGB", (SIZE[0] * len(files), SIZE[1] * 3 + 30), "white")
    draw, font = ImageDraw.Draw(sheet), ImageFont.load_default(17)
    with tempfile.TemporaryDirectory() as tmp:
        for i, f in enumerate(files):
            lo, hi, tris = load(f)
            s, cam = stage()
            tall, mid = hi[2] - lo[2], (lo + hi) / 2
            draw.text((SIZE[0] * i + 10, 6), f"{os.path.basename(f)}  {tris:,} triangles", "black", font)
            wide = max(hi[0] - lo[0], hi[1] - lo[1])
            whole = max(tall, wide * SIZE[1] / SIZE[0]) * 1.06
            for row, (turn, z, scale) in enumerate(((0, mid[2], whole), (215, mid[2], whole), (35, hi[2] - tall * 0.14, tall * 0.32))):
                r = math.radians(turn)
                cam.location = (mid[0] + 50 * math.sin(r), mid[1] - 50 * math.cos(r), z)
                cam.rotation_euler = (math.pi / 2, 0, r)
                cam.data.ortho_scale = scale
                s.render.filepath = os.path.join(tmp, "shot.png")
                bpy.ops.render.render(write_still=True)
                with Image.open(s.render.filepath) as im:
                    sheet.paste(im.convert("RGB"), (SIZE[0] * i, 30 + SIZE[1] * row))
    sheet.save(out, quality=90)


if __name__ == "__main__":
    main()
