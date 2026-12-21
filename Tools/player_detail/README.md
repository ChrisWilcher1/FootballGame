# Player model detail bake (Dec 21 graphics pass)

Offline Python (numpy + Pillow) that turns the original Meshy player data into what the game loads:

- `Resources/Players/player_fgs.bytes`: same rig and UVs, with shoulder pads (jersey bulges over the shoulders),
  a smoother padded chest/back and a 6% bigger helmet (`tweak.py`).
- `Resources/Players/player_parts.bytes`: the part map, cleaned (stray face-mask flecks on the shell are helmet,
  the V-neck is a jersey collar) and with the jersey's baked muscle shading smoothed on the torso.
- `Resources/Players/player_detail.bytes` (new): R = ambient occlusion (`ao.py`, rays through a voxelized surface),
  G = trim id * 16 (1 helmet stripe, 2 stripe edge, 3 trim A band/collar, 4 trim B band, 5 pants stripe,
  6 pants stripe edge, 8/9 helmet logo right/left), B,A = helmet logo decal coordinates.
  `Uniform.BodyMaterial` paints team colors from these at match start.

`build.py` reads the ORIGINAL files (pre-Dec 21 `player_fgs.bytes` and `player_parts.bytes`, from git history at
commit 26084f6) copied to /tmp/pv/player_fgs_orig.bytes and /tmp/pv/parts_orig.png, and writes the new ones to /tmp/pv.
