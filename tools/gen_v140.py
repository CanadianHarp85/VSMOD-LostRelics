# v1.4.0 assets: Thunderlord tome cover, Demented Glass, Warped Bottle, Thunderlord Echo entity, recipe.
import json, os, random
from PIL import Image, ImageDraw
ROOT = '/home/user/LostRelics/resources/assets/lostrelics'
def P(*a):
    p = os.path.join(ROOT, *a); os.makedirs(os.path.dirname(p), exist_ok=True); return p
def W(rel, obj): json.dump(obj, open(P(rel), 'w'), indent=1)
def T(x=0,y=0,z=0): return {"x":x,"y":y,"z":z}
CREATIVE = {"general": ["*"], "almostmods": ["*"]}

r = random.Random(1400)
# Thunderlord tome cover: rust red with a lightning streak
im = Image.new('RGBA', (16,16)); px = im.load()
for y in range(16):
    for x in range(16):
        v = r.randint(-12,12); px[x,y] = (120+v, 45+v//2, 30+v//2, 255)
d = ImageDraw.Draw(im)
d.line([(9,1),(6,7),(10,8),(6,14)], fill=(250,230,120,255))
im.save(P('textures','item','cover-thunderlord.png'))

# Demented Glass: dark violet, translucent, warped streaks, framed
im = Image.new('RGBA', (32,32)); px = im.load()
for y in range(32):
    for x in range(32):
        v = r.randint(-10,10); px[x,y] = (40+v, 15+v//2, 55+v, 175)
d = ImageDraw.Draw(im)
for i in range(5):
    x0 = r.randint(2,29); y0 = r.randint(2,29)
    d.line([(x0,y0),(x0+r.randint(-6,6), y0+r.randint(-6,6))], fill=(110,40,140,210))
d.rectangle([0,0,31,31], outline=(20,8,25,255))
im.save(P('textures','block','dementedglass.png'))

W('blocktypes/dementedglass.json', {
  "code": "dementedglass", "class": "Block",
  "shape": {"base": "game:block/glass/framed"}, "drawtype": "json",
  "creativeinventory": CREATIVE, "blockmaterial": "Glass",
  "faceCullMode": "MergeMaterial", "lightAbsorption": 32, "renderPass": "Transparent",
  "vertexFlags": {"zOffset": 2},
  "textures": {"material": {"base": "lostrelics:block/dementedglass"}},
  "resistance": 0.5, "sideopaque": {"all": False},
  "sounds": {"place": "game:player/buildhigh", "break": "game:block/glass", "hit": "game:block/glass", "walk": "game:walk/glass*"},
  "drops": [{"type": "block", "code": "lostrelics:dementedglass"}],
  "materialDensity": 2500,
})

W('itemtypes/warpedbottle.json', {
  "code": "warpedbottle", "maxstacksize": 1,
  "shape": {"base": "game:item/clutter/art/bottle"},
  "textures": {"yellow": {"base": "lostrelics:block/dementedglass"}, "ruby": {"base": "lostrelics:item/gem-black"}, "wood-generic": {"base": "game:block/wood/debarked/oak"}},
  "creativeinventory": CREATIVE, "materialDensity": 2500,
  "guiTransform": {"translation": T(0,1,0), "rotation": T(-22,-45,0), "origin": T(0.5,0.3,0.5), "scale": 2.2},
  "groundTransform": {"translation": T(), "rotation": T(), "origin": T(0.5,0,0.5), "scale": 2.5},
  "tpHandTransform": {"translation": T(-0.9,-0.4,-0.6), "rotation": T(0,0,0), "origin": T(0.5,0.1,0.5), "scale": 0.7},
  "fpHandTransform": {"translation": T(0,0.2,0), "rotation": T(0,-30,0), "origin": T(0.5,0.2,0.5), "scale": 2},
})

W('recipes/grid/warpedbottle.json', [{
  "ingredientPattern": "G", "width": 1, "height": 1,
  "ingredients": {"G": {"type": "block", "code": "lostrelics:dementedglass"}},
  "output": {"type": "item", "code": "lostrelics:warpedbottle"}}])

# Thunderlord Echo: vanilla lore model at 6x (about 34 blocks tall)
W('entities/thunderlordecho.json', {
  "code": "thunderlordecho", "class": "LostRelicsThunderlordEcho",
  "tags": ["animal"],
  "hitboxSize": {"x": 6, "y": 30},
  "deadHitboxSize": {"x": 6, "y": 4},
  "eyeHeight": 30, "knockbackResistance": 1, "weight": 100000,
  "attributes": {"isMechanical": True},
  "client": {
    "renderer": "Shape", "size": 6,
    "shape": {"base": "game:entity/lore/supermech/thunderlord"},
    "textures": {"rust": {"base": "game:block/metal/tarnished/rust"}},
    "behaviors": [
      {"code": "repulseagents"},
      {"code": "controlledphysics", "stepHeight": 3.1},
      {"code": "interpolateposition"}
    ],
    "animations": [
      {"code": "walk", "animation": "walk", "animationSpeed": 0.5}
    ]
  },
  "server": {
    "behaviors": [
      {"code": "repulseagents"},
      {"code": "controlledphysics", "stepHeight": 3.1},
      {"code": "health", "currenthealth": 2000, "maxhealth": 2000},
      {"code": "despawn", "minPlayerDistance": 256, "minSeconds": 600}
    ]
  },
  "sounds": {"hurt": "game:effect/anvilhit", "death": "game:weather/lightning-verynear"}
})
print("ok")
