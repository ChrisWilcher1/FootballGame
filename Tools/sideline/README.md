# Sideline people and props

`python3 build.py` bakes `Assets/_Project/Resources/Sideline/sideline.bytes` (needs numpy, scipy, pillow, fast-simplification; about 40 s).

- `rig.py` skeleton solver, `poses.py` the pose library (base pose + shapes: idle, cheer, slump, walkA, walkB)
- `players.py` substitutes: the game's own player model reduced, painted by palette slot, with cut-in stripes and numerals
- `staff.py` coaches, staff, officials, chain crew, media (lofted bodies and what they carry)
- `props.py` benches, drinks, trunks, markers, cameras, carts
- `mesh.py` parts, normals, ambient occlusion; `SLOTS` must match `SidelineAsset.Slot` in C#

In the game: `SidelineAsset` loads the file and makes palettes, `SidelineLife` places everyone and moves them.
