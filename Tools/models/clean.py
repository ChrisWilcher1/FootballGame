"""Turns a raw Meshy model into one the game can draw. Runs Blender without a window. See README.md.

  python clean.py raw.glb out_folder --kind player
  python clean.py raw.glb out_folder --kind prop --tris 3000 --height 1.2

Writes model.glb (to rig or import), model_lod1.glb and so on (fewer triangles, same picture layout), color.png and normal.png.
"""
import argparse
import math
import os
import time

import bpy  # first: it makes bmesh and mathutils importable
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

DEFAULTS = {
    "player": dict(tris=14000, height=1.89, lods=[6000, 3000]),
    "prop": dict(tris=4000, height=None, lods=[1200]),
}
RIM = 5     # triangles
START = time.time()


def say(*words):
    print(f"[{time.time() - START:5.0f} s]", *words, flush=True)


def only(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def copy(o, name):
    c = o.copy()
    c.data = o.data.copy()
    c.name = name
    bpy.context.scene.collection.objects.link(c)
    return c


def bring_in(path, height):
    """The model as one mesh, standing on the ground, centred, at the asked height (metres; None keeps its size)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    if len(meshes) > 1:
        bpy.ops.object.join()
    raw = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in list(bpy.data.objects):
        if o is not raw:
            bpy.data.objects.remove(o)
    raw.name = "RAW"
    at = np.empty(len(raw.data.vertices) * 3, "f")
    raw.data.vertices.foreach_get("co", at)
    at = at.reshape(-1, 3)
    lo, hi = at.min(0), at.max(0)
    grow = height / (hi[2] - lo[2]) if height else 1.0
    at = (at - [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]]) * grow
    raw.data.vertices.foreach_set("co", at.astype("f").ravel())
    raw.data.update()
    say(f"raw model: {len(raw.data.polygons):,} triangles, scaled by {grow:.3f}")
    return raw


def reduce(o, tris):
    if len(o.data.polygons) <= tris:
        return
    m = o.modifiers.new("reduce", "DECIMATE")
    m.ratio = tris / len(o.data.polygons)
    m.use_collapse_triangulate = True
    only(o)
    bpy.ops.object.modifier_apply(modifier=m.name)


def pieces(bm):
    seen = set()
    for first in bm.faces:
        if first in seen:
            continue
        seen.add(first)
        stack, piece = [first], []
        while stack:
            f = stack.pop()
            piece.append(f)
            for e in f.edges:
                for n in e.link_faces:
                    if n not in seen:
                        seen.add(n)
                        stack.append(n)
        yield piece


def drop_unseen(o):
    """Removes what no camera can see (the inside of a helmet's shell, limbs inside sleeves) and loose crumbs."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.normal_update()
    tree = BVHTree.FromBMesh(bm)
    rng = np.random.default_rng(1)
    looks = rng.normal(size=(48, 3))
    looks = [Vector(d / np.linalg.norm(d)) for d in looks]
    size = max(o.dimensions)
    hidden = set()
    for f in bm.faces:
        at = f.calc_center_median() + f.normal * size * 1.6e-4
        if not any(d.dot(f.normal) > 0.05 and tree.ray_cast(at, d)[0] is None for d in looks):
            hidden.add(f)
    # a rim of hidden ones stays around everything visible, or the next reduction tears vents and openings wider
    inside = hidden
    for _ in range(RIM):
        inside = {f for f in inside if all(n in inside for e in f.edges for n in e.link_faces)}
    inside = list(inside)
    bmesh.ops.delete(bm, geom=inside, context="FACES")
    whole = sum(f.calc_area() for f in bm.faces)
    crumbs = [f for p in pieces(bm) if len(p) < 60 and sum(f.calc_area() for f in p) < whole * 2e-4 for f in p]
    bmesh.ops.delete(bm, geom=crumbs, context="FACES")
    bm.to_mesh(o.data)
    bm.free()
    say(f"removed {len(inside):,} hidden triangles and {len(crumbs):,} in crumbs")


def merge_charts(o):
    """Joins the tiny flakes the automatic unwrap leaves to the neighbour they share most edge with, then marks the seams."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    uv = bm.loops.layers.uv.active
    bm.normal_update()
    bm.faces.ensure_lookup_table()
    chart, count = [-1] * len(bm.faces), 0

    def joined(a, b):
        return (b[uv].uv - a.link_loop_next[uv].uv).length < 1e-5 and (b.link_loop_next[uv].uv - a[uv].uv).length < 1e-5

    for f in bm.faces:
        if chart[f.index] >= 0:
            continue
        chart[f.index], stack = count, [f]
        while stack:
            for a in stack.pop().loops:
                for b in a.edge.link_loops:
                    if chart[b.face.index] < 0 and joined(a, b):
                        chart[b.face.index] = count
                        stack.append(b.face)
        count += 1
    members = {i: [] for i in range(count)}
    for f in bm.faces:
        members[chart[f.index]].append(f)

    def facing(i):
        v = Vector()
        for f in members[i]:
            v += f.normal * f.calc_area()
        return v.normalized() if v.length > 0 else v

    way = {i: facing(i) for i in members}
    for small, angle in ((8, 110), (20, 100), (45, 85)):
        for i in sorted(members, key=lambda k: len(members[k])):
            if len(members[i]) >= small:
                continue
            shared = {}
            for f in members[i]:
                for e in f.edges:
                    for n in e.link_faces:
                        j = chart[n.index]
                        if j != i:
                            shared[j] = shared.get(j, 0) + e.calc_length()
            near = [(w, j) for j, w in shared.items() if way[i].dot(way[j]) > math.cos(math.radians(angle))]
            if not near:
                continue
            j = max(near)[1]
            for f in members[i]:
                chart[f.index] = j
            members[j] += members[i]
            members[i] = []
            way[j] = facing(j)
        members = {i: m for i, m in members.items() if m}
    for e in bm.edges:
        e.seam = len(e.link_faces) != 2 or chart[e.link_faces[0].index] != chart[e.link_faces[1].index]
    bm.to_mesh(o.data)
    bm.free()
    say(f"texture layout: {count} charts joined into {len(members)}")


def unwrap(o):
    only(o)
    while o.data.uv_layers:
        o.data.uv_layers.remove(o.data.uv_layers[0])
    o.data.uv_layers.new(name="UVMap")
    if o.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()

    def edit(*steps):
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        for s in steps:
            s()
        bpy.ops.object.mode_set(mode="OBJECT")

    edit(lambda: bpy.ops.uv.smart_project(angle_limit=math.radians(80), island_margin=0.0, area_weight=0.2))
    merge_charts(o)
    edit(lambda: bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.001),
         lambda: bpy.ops.uv.average_islands_scale(),
         lambda: bpy.ops.uv.pack_islands(rotate=True, margin=0.004))
    bpy.ops.object.shade_smooth()


def bake(raw, low, size, out):
    """Copies the raw model's paint and fine shape onto the reduced one, as a colour and a normal picture."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 1
    raw.data.polygons.foreach_set("use_smooth", [True] * len(raw.data.polygons))

    mat = bpy.data.materials.new("model")
    mat.use_nodes = True
    low.data.materials.clear()
    low.data.materials.append(mat)
    tree = mat.node_tree
    target = tree.nodes.new("ShaderNodeTexImage")
    tree.nodes.active = target

    b = scene.render.bake
    b.use_selected_to_active, b.margin = True, 8
    b.cage_extrusion, b.max_ray_distance = max(low.dimensions) * 0.0063, max(low.dimensions) * 0.016
    only(low)
    raw.select_set(True)

    def shoot(kind, name, srgb):
        im = bpy.data.images.new(name, size, size, alpha=False)
        im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
        target.image = im
        bpy.ops.object.bake(type=kind)
        im.filepath_raw, im.file_format = os.path.join(out, name + ".png"), "PNG"
        im.save()
        say("baked", name)
        return im

    normal = shoot("NORMAL", "normal", False)
    # paint alone, no light: every raw material shines its own colour
    for m in raw.data.materials:
        t = m.node_tree
        body = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"]
        shine = t.nodes.new("ShaderNodeEmission")
        if body.links:
            t.links.new(body.links[0].from_socket, shine.inputs[0])
        else:
            shine.inputs[0].default_value = body.default_value
        t.links.new(shine.outputs[0], next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL").inputs[0])
    color = shoot("EMIT", "color", True)

    look = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    look.inputs["Roughness"].default_value = 0.6
    target.image = color
    tree.links.new(target.outputs[0], look.inputs["Base Color"])
    n = tree.nodes.new("ShaderNodeTexImage")
    n.image = normal
    bump = tree.nodes.new("ShaderNodeNormalMap")
    tree.links.new(n.outputs[0], bump.inputs["Color"])
    tree.links.new(bump.outputs[0], look.inputs["Normal"])


def write(o, path):
    only(o)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_image_format="JPEG", export_jpeg_quality=92, export_yup=True)
    say(f"{os.path.basename(path)}: {len(o.data.polygons):,} triangles, {os.path.getsize(path) / 1e6:.1f} MB")


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("raw")
    ap.add_argument("out")
    ap.add_argument("--kind", choices=sorted(DEFAULTS), required=True)
    ap.add_argument("--tris", type=int)
    ap.add_argument("--height", type=float, help="metres; a prop keeps its size when this is left out")
    ap.add_argument("--lods", type=int, nargs="*", help="triangle counts of the lower-detail versions")
    ap.add_argument("--texture", type=int, default=2048)
    a = ap.parse_args()
    d = DEFAULTS[a.kind]
    tris, height = a.tris or d["tris"], a.height or d["height"]
    lods = d["lods"] if a.lods is None else a.lods
    os.makedirs(a.out, exist_ok=True)

    raw = bring_in(os.path.abspath(a.raw), height)
    low = copy(raw, "model")
    bm = bmesh.new()
    bm.from_mesh(low.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=max(low.dimensions) * 5e-7)
    bm.to_mesh(low.data)
    bm.free()
    reduce(low, max(60000, tris * 4))
    drop_unseen(low)
    reduce(low, tris)
    say(f"reduced to {len(low.data.polygons):,} triangles")
    unwrap(low)
    bake(raw, low, a.texture, os.path.abspath(a.out))
    bpy.data.objects.remove(raw)
    write(low, os.path.join(a.out, "model.glb"))
    for i, n in enumerate(lods, 1):
        o = copy(low, f"model_lod{i}")
        reduce(o, n)
        write(o, os.path.join(a.out, f"model_lod{i}.glb"))


if __name__ == "__main__":
    main()
