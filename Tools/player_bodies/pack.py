"""Puts a finished body into the game: pack.py <folder with player_*.bytes, player_normal.png, numbers.json> <line|middle|lean>.
Appends the jersey number patches to the mesh file ("NUM1") and writes Resources/Players/<build>_*.bytes."""
import json, os, shutil, struct, sys
import numpy as np

src, build = sys.argv[1:3]
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Project/Resources/Players', build)
mesh = open(f'{src}/player_fgs.bytes', 'rb').read()
assert mesh[:4] == b'FGS1' and mesh.rfind(b'NUM1') < 0
patches = json.load(open(f'{src}/numbers.json'))
with open(out + '_fgs.bytes', 'wb') as f:
    f.write(mesh + b'NUM1' + struct.pack('<i', len(patches)))
    for p in patches:
        z = np.array(p['z'], '<f4')
        assert z.shape == (p['n'] + 1, p['n'] + 1)
        f.write(struct.pack('<ifffi', p['n'], p['cy'], p['h'], p['w'], int(p['sg'] > 0)) + z.tobytes())
for n in ('parts', 'skin', 'detail'):
    shutil.copyfile(f'{src}/player_{n}.bytes', f'{out}_{n}.bytes')
shutil.copyfile(f'{src}/player_normal.png', out + '_normal.bytes')
print(build, {n: os.path.getsize(f'{out}_{n}.bytes') // 1024 for n in ('fgs', 'parts', 'skin', 'detail', 'normal')}, 'KB')
