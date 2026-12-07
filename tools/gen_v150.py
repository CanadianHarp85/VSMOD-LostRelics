"""Regenerate only the v1.5.0 lamp shapes and two new item textures."""
from pathlib import Path
import json
import struct
import zlib

ROOT = Path(__file__).resolve().parents[1] / 'resources/assets/lostrelics'
PIECES = json.loads(r'''[["Foot",[5,0,5],[11,1,11],"brass"],["Bowl",[3,1,5],[12,4,11],"brass"],["Lid",[4,4,5],[11,5,11],"brass"],["Knob",[7,5,7],[9,6,9],"brass"],["Spout",[11,3,7],[14,5,9],"brass"],["Lip",[13,5,7],[15,6,9],"brass"],["Handle top",[1,4,7],[4,5,9],"brass"],["Handle outer",[1,2,7],[2,4,9],"brass"],["Handle bottom",[2,2,7],[4,3,9],"brass"],["Flame",[13.5,6,7.5],[14.5,9,8.5],"glow"]]''')
PALETTE = json.loads(r'''{"seal-smiting":[[84,113,163],[173,213,254]],"cover-spellbinding":[[30,39,73],[87,105,142]]}''')

def output(name, data):
    path = ROOT / name
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)

for lit in (False, True):
    elements = [
        dict(name=name, **{'from': lo}, to=hi, faces={
            f: dict(texture='#' + key, uv=[0, 0, max(1, hi[0]-lo[0]), max(1, hi[1]-lo[1])],
                **({'glow': 180} if key == 'glow' else {}))
            for f in ('north','east','south','west','up','down')
        }) for name, lo, hi, key in PIECES if lit or key != 'glow'
    ]
    suffix = '-lit' if lit else ''
    shape = dict(textureWidth=16, textureHeight=16,
        textures=dict(brass='game:block/metal/plate/brass', glow='lostrelics:item/seal-smiting'),
        elements=elements)
    output(f'shapes/block/genielamp{suffix}.json', json.dumps(shape, indent=1).encode())

def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))

for name, colors in PALETTE.items():
    pixels = bytearray()
    for y in range(16):
        pixels.append(0)
        for x in range(16):
            rgb = colors[int(x < 2 or x > 13 or y < 2 or y > 13)]
            delta = (x*31 + y*17 + x*y*5) % 13 - 6
            pixels.extend([c + delta for c in rgb] + [255])
    data = bytes([137, 80, 78, 71, 13, 10, 26, 10])
    data += chunk(b'IHDR', struct.pack('>IIBBBBB', 16, 16, 8, 6, 0, 0, 0))
    data += chunk(b'IDAT', zlib.compress(pixels)) + chunk(b'IEND', b'')
    output(f'textures/item/{name}.png', data)
