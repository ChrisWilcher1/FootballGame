# Player bodies

Three bodies cover the field: `line` (OL, DL), `middle` (QB, RB, TE, LB, K) and `lean` (WR, CB, S). The game picks one in
`PlayerModelBuilder.BuildFor`; uniforms, numbers and skin tones are painted on at runtime. The old single body stays as
`player_*.bytes` (`PlayerMeshAsset.ClassicOnly`).

`pack.py <finished body folder> <line|middle|lean>` writes `Assets/_Project/Resources/Players/<build>_*.bytes`:

- `_fgs` mesh, 24 bones and weights, then `NUM1`: the jersey number patches shaped to that chest and back
- `_parts`, `_skin`, `_detail` the paint maps (see `Tools/player_detail`), `_normal` folds and seams

A new body must keep the same 24 bones in the same order. Measure it with `Tools/contact_preview` (`stats`, `wraps`, `drop`),
and film it with `PlayerBodiesCaptureTests`.

A new `_parts` or `_fgs` file needs its face made again: `Tools/player_faces`.
