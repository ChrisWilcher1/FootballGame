# Model cleanup and checks

For models from Meshy (or Blender) on their way into the game. Nothing here spends Meshy credits.

| Script | What it does | Needs |
| --- | --- | --- |
| `clean.py` | Raw model to a game-ready one: right height, on the ground, hidden triangles gone, new texture layout, colour and normal pictures, lower-detail versions | Blender as a Python package |
| `check.py` | Says whether a model may go in: size, triangles, bones, weights, pictures, facing, no leftover model colours in the part map | numpy, Pillow |
| `compare.py` | One picture with models side by side. Look at it every time: the check can't see an ugly face mask | Blender as a Python package |
| `check_test.py` | Breaks good models on purpose and makes sure `check.py` notices | numpy, Pillow |

GitHub runs `check_test.py` and `check.py` (every player body in the game) on each push.

```
pip install bpy==5.3.1 pillow numpy                              # Python 3.13; a separate venv is best
python clean.py raw.glb out --kind player                        # about a minute for a million triangles
python clean.py bench.glb out --kind prop --tris 3000 --height 0.9
python check.py out/model.glb --kind player
python compare.py look.jpg raw.glb out/model.glb out/model_lod1.glb
```

## A new player body

1. Generate it in Meshy from a picture without any logos, then `clean.py --kind player`.
2. Rig `model.glb` in Meshy (5 credits), then `check.py` on the rigged file: it must have the same 24 bones.
3. Paint maps, weights and jersey number patches turn it into `<name>_*.bytes`. The file layout is in `PlayerSkin.cs`.
4. `check.py` with no arguments, then film it in a real game.

Never ship Meshy's own colours on a uniform: generated kit has come back with marks that look like real brands. Uniforms
are painted from the part map, and `check.py` fails when that map holds anything but the eight parts. It can't recognise
a logo on a prop, so look at those in `compare.py`.

The lower-detail versions share the model's pictures. The game doesn't switch to them yet.

Limits are at the top of `check.py`. Raise one only with a speed test on the phone.
