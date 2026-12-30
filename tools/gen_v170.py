#!/usr/bin/env python3
"""Generates the Tongs of Lemnos (1.7.0). Run from the repo root: python3 tools/gen_v170.py"""
import json, os, random
from PIL import Image

out = "resources/assets/lostrelics/"
r = random.Random(23)
im = Image.new("RGBA", (16, 16))
for x in range(16):
    for y in range(16):
        v = r.uniform(-9, 9) + 10 * ((x + y) % 5 == 0)
        im.putpixel((x, y), (int(78 + v), int(66 + v), int(64 + v), 255))
# Veins of ember run through the dark steel.
for _ in range(5):
    x, y = r.randrange(16), r.randrange(16)
    for i in range(9):
        im.putpixel((x % 16, y % 16), (255, 176, 70, 255) if i in (3, 4, 5) else (206, 84, 30, 255))
        x, y = x + r.choice((0, 1, 1)), y + r.choice((-1, 0, 1))
im.save(out + "textures/item/metal-lemnos.png")

t = lambda tr, rot, origin=None, scale=None: {k: dict(zip("xyz", v)) if isinstance(v, tuple) else v for k, v in
                                              (("translation", tr), ("rotation", rot), ("origin", origin), ("scale", scale)) if v is not None}
shape = lambda n: {"base": f"game:item/tool/tongs/tongsmetal{n}"}
json.dump({
    # Only useful together with RetroTale, so a patch turns the item on when that mod is there.
    "code": "tongsoflemnos", "enabled": False, "class": "LostRelicsTongs", "maxstacksize": 1, "tags": ["tool", "tool-tongs"],
    "behaviors": [{"name": "GroundStorable", "properties": {"layout": "WallHalves", "wallOffY": 1, "ctrlKey": True,
                   "selectionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": .1, "z2": 1}, "collisionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 0, "y2": 0, "z2": 0}}}],
    "shape": shape(1), "textures": {"metal": {"base": "lostrelics:item/metal-lemnos"}},
    "attributes": {
        "rackable": True, "shapeByOpening": {"narrow": shape(1), "medium": shape(4), "wide": shape(10)}, "heatResistant": True,
        "transformCode": "onMetalTongTransform", "heldItemPitchFollow": .9,
        "toolrackTransform": t((-.3, -.7, 1.3), (0, 180, 180), (0, .5, 0), 1.5),
        "groundStorageTransform": t((0, -.32, .795), (0, -91, -109)),
        "onshelfTransform": t((-.1, .04, 0), (0, -117, 0), (.5, 0, .6)), "shelvable": "Halves"},
    "storageFlags": 257, "tool": "Tongs", "lightHsv": [5, 6, 5],
    "creativeinventory": {"general": ["*"], "almostmods": ["*"]},
    "guiTransform": t((0, 0, 0), (-73, -31, 33), (.37, -.1, .52), 2.34),
    "groundTransform": t((0, .45, 0), (-6, 0, 0), (.5, .46, .5), 4.5),
    "tpHandTransform": t((-.3, 0, -.47), (0, 0, 0), (.25, 0, .5), 1),
    "tpOffHandTransform": t((-.2, -.02, -.54), (-95, -10, 2), (.25, 0, .5), 1),
}, open(out + "itemtypes/tongsoflemnos.json", "w"), indent=1)
os.makedirs(out + "patches", exist_ok=True)
json.dump([{"file": "lostrelics:itemtypes/tongsoflemnos.json", "op": "replace", "path": "/enabled", "value": True, "side": "Server",
            "dependsOn": [{"modid": "retrotale"}]}], open(out + "patches/tongsoflemnos.json", "w"), indent=1)
path = out + "lang/en.json"
raw = open(path).read()
lang = json.loads(raw)
lang["item-tongsoflemnos"] = "Tongs of Lemnos"
lang["desc-tongsoflemnos"] = "Steel tongs that never break. Hold them and sneak for 3 seconds to stand at the Vulcan Forge. Do it again to go back. Pain, letting go of sneak or switching items stops it."
json.dump(lang, open(path, "w"), indent=1, ensure_ascii=False)
