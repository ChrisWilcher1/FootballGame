# Player faces

Puts a real face with three expressions (calm, yell, smile) behind the mask of each body in `Resources/Players`.

    python3 Tools/player_faces/build.py <folder of pictures> [maps|bodies]     # needs numpy, scipy, Pillow, trimesh, rtree

The pictures are 1280 x 720 front portraits named `A_calm.png`, `A_yell.png`, `A_smile.png` and so on for four men. They are
generated people, nobody real; keep it that way. They are not in this repository.

- `maps`: every picture is warped so eyes, nose, mouth and chin sit on the same rows (`PH` holds where they are in each
  picture) and saved as `face_<man>_<expression>.bytes`, a PNG. Alpha says how much the skin tone may tint it: not eyes, teeth, tongue.
- `bodies` (2,280 triangles each): a smooth patch is fitted to each body's own face and saved as `<build>_face.bytes`, with the
  jaw, mouth and cheek moves as blend shapes. The old face goes in behind it and the chin cup follows the jaw.
  Dark cushions close the helmet from the cheeks to the shell, and the collar gets an inside, so no ears or sky show. The helmet,
  cage, strap and face are bound to the head bone alone in `<build>_fgs.bytes` (Meshy's weights bent the cage whenever he looked up). Helmet and
  strap bits the part map called skin are relabelled in `<build>_parts.bytes`, so put back the files from
  `Tools/player_bodies/pack.py` before running it again.

In the game: `PlayerFace.cs` picks the man by skin tone and changes expression, `Shaders/Face.shader` fades the pictures,
`TouchdownDirector.cs` opens each celebration on the scorer's face. Film it with `PlayerFacesCaptureTests`.

`sleeves` evens out the bone weights round the shoulders before `rigid` stiffens the helmet. The game then adds a bone at each shoulder
that turns half as far as the arm (`PlayerMeshAsset.AddPads`), so the cuff stays round a raised arm.

`cuffs` runs last. Meshy painted jersey down the inside of the arms, where they lay against the chest, and it hung off a raised arm
like a loose flap. Past the end of the sleeve (`CUFF`, metres from the shoulder joint) an arm is skin. It also lights that part as
a round arm, because the mesh is crumpled there. It rewrites the `_parts`, `_detail`, `_normal` and `_fgs` files of each body, so start
from the originals of all four when you rebuild.
