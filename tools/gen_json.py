import json, os
ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'resources', 'assets', 'lostrelics')
def W(rel, obj):
    p = os.path.join(ROOT, rel); os.makedirs(os.path.dirname(p), exist_ok=True)
    json.dump(obj, open(p, 'w'), indent=1)

CREATIVE = {"general": ["*"], "almostmods": ["*"]}
def T(x=0,y=0,z=0): return {"x":x,"y":y,"z":z}
FLAT = {
  "guiTransform": {"translation": T(), "rotation": T(145,-12,0), "origin": T(0.5,0.06,0.5), "scale": 2.1},
  "groundTransform": {"translation": T(), "rotation": T(), "origin": T(0.5,0,0.5), "scale": 3},
  "tpHandTransform": {"translation": T(-0.9,-0.1,-0.8), "rotation": T(0,-90,0), "origin": T(0.5,0.06,0.5), "scale": 0.6},
  "fpHandTransform": {"translation": T(0,0.1,0), "rotation": T(30,-30,0), "origin": T(0.5,0.1,0.5), "scale": 2.2},
}

def jewelry(code, slot, types):
    W(f'itemtypes/{code}.json', {
      "code": code, "class": "LostRelicsJewelry", "maxstacksize": 1,
      "variantgroups": [{"code": "type", "states": list(types.keys())}],
      "attributes": {"jewelrySlot": slot},
      "shape": {"base": f"lostrelics:item/{code}"},
      "texturesByType": {f"*-{k}": v for k, v in types.items()},
      "creativeinventory": CREATIVE,
      "materialDensity": 2000, **FLAT})

jewelry('ring', 'ring', {
  "aqueri": {"metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-aqua"}},
  "riftwalker": {"metal": {"base": "lostrelics:item/metal-dark"}, "gem": {"base": "lostrelics:item/gem-violet"}},
  "impact": {"metal": {"base": "lostrelics:item/metal-bronze"}, "gem": {"base": "lostrelics:item/gem-amber"}}})
jewelry('necklace', 'necklace', {
  "fortuna": {"metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-green"}},
  "animalism": {"metal": {"base": "lostrelics:item/metal-bronze"}, "gem": {"base": "lostrelics:item/gem-teal"}},
  "procurement": {"metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-red"}},
  "skulls": {"metal": {"base": "lostrelics:item/metal-bone"}, "gem": {"base": "lostrelics:item/gem-black"}},
  "respiration": {"metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-pearl"}},
  "reclamation": {"metal": {"base": "lostrelics:item/metal-magicsteel"}, "gem": {"base": "lostrelics:item/gem-blue"}}})
jewelry('gauntlet', 'gauntlet', {
  "fire": {"metal": {"base": "lostrelics:item/metal-dark"}, "gem": {"base": "lostrelics:item/gem-fire"}, "leather": {"base": "lostrelics:item/leather-dark"}}})
jewelry('belt', 'belt', {
  "lifting": {"leather": {"base": "lostrelics:item/leather"}, "metal": {"base": "lostrelics:item/metal-bronze"}, "gem": {"base": "lostrelics:item/gem-amber"}},
  "light": {"leather": {"base": "lostrelics:item/leather-dark"}, "metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-white"}},
  "bells": {"leather": {"base": "lostrelics:item/leather"}, "metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-ochre"}},
  "anchors": {"leather": {"base": "lostrelics:item/leather-dark"}, "metal": {"base": "lostrelics:item/metal-iron"}, "gem": {"base": "lostrelics:item/gem-aqua"}},
  "manythings": {"leather": {"base": "lostrelics:item/leather"}, "metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-rainbow"}}})
jewelry('cloak', 'cloak', {
  "valkoyev": {"cloth": {"base": "lostrelics:item/cloth-valkoyev"}, "metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-white"}},
  "whimsy": {"cloth": {"base": "lostrelics:item/cloth-whimsy"}, "metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-rainbow"}},
  "dashing": {"cloth": {"base": "lostrelics:item/cloth-dashing"}, "metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-red"}},
  "carrying": {"cloth": {"base": "lostrelics:item/cloth-carrying"}, "metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-rainbow"}},
  "sailing": {"cloth": {"base": "lostrelics:item/cloth-sailing"}, "metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-aqua"}}})
books = {"bounding": {"cover": {"base": "lostrelics:item/cover-bounding"}, "gem": {"base": "lostrelics:item/gem-violet"}},
         "warding": {"cover": {"base": "lostrelics:item/cover-warding"}, "gem": {"base": "lostrelics:item/gem-skyblue"}},
         "soaring": {"cover": {"base": "lostrelics:item/cover-soaring"}, "gem": {"base": "lostrelics:item/gem-white"}},
         "rigidity": {"cover": {"base": "lostrelics:item/cover-rigidity"}, "gem": {"base": "lostrelics:item/gem-black"}},
         "valois": {"cover": {"base": "lostrelics:item/cover-valois"}, "gem": {"base": "lostrelics:item/gem-amber"}},
         "thunderlord": {"cover": {"base": "lostrelics:item/cover-thunderlord"}, "gem": {"base": "lostrelics:item/gem-red"}}}
W('itemtypes/book.json', {
  "code": "book", "class": "LostRelicsBook", "maxstacksize": 1,
  "variantgroups": [{"code": "type", "states": list(books.keys())}],
  "shape": {"base": "lostrelics:item/book"},
  "texturesByType": {f"*-{k}": v for k, v in books.items()},
  "creativeinventory": CREATIVE, "materialDensity": 600,
  **FLAT})
jewelry('circlet', 'circlet', {
  "enoch": {"metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-drift"}},
  "awareness": {"metal": {"base": "lostrelics:item/metal-silver"}, "gem": {"base": "lostrelics:item/gem-red"}},
  "minerology": {"metal": {"base": "lostrelics:item/metal-bronze"}, "gem": {"base": "lostrelics:item/gem-amber"}},
  "manythoughts": {"metal": {"base": "lostrelics:item/metal-gold"}, "gem": {"base": "lostrelics:item/gem-rainbow"}}})

# Necklace of Reclamation's temporary pickaxe: steel-grade, vanishes after 90 s, never in creative tabs
W('itemtypes/reclamationpick.json', {
  "code": "reclamationpick", "class": "LostRelicsTempPick", "maxstacksize": 1,
  "tool": "pickaxe", "tooltier": 5, "durability": 9999,
  "miningspeed": {"stone": 9, "ore": 9, "metal": 9},
  "attackpower": 2.5, "attackRange": 2.3,
  "shape": {"base": "game:item/tool/pickaxe-iron"},
  "textures": {"metal": {"base": "lostrelics:item/metal-magicsteel"}, "handle": {"base": "game:block/wood/debarked/oak"}, "string": {"base": "game:item/resource/string"}},
  "heldTpHitAnimation": "breaktool",
  "damageType": "PiercingAttack",
  "materialDensity": 7800,
  "guiTransform": {"translation": T(0,0,0), "rotation": T(-89,41,33), "origin": T(0.48,0,0.38), "scale": 2.6},
  "fpHandTransform": {"translation": T(0.0468,0.1,0), "rotation": T(15,15,90), "scale": 2.5},
  "groundTransform": {"translation": T(0,0,0), "rotation": T(0,0,0), "origin": T(0.5,0,0.5), "scale": 3.5},
  "tpHandTransform": {"translation": T(-0.75,0.01,-0.64), "rotation": T(0,1,0), "origin": T(0.5,0,0.5), "scale": 0.8}})

scrolls = ["everform", "avaloy", "valkoyev", "ascendance", "reconstruction", "smiting"]
W('itemtypes/scroll.json', {
  "code": "scroll", "class": "LostRelicsScroll", "maxstacksize": 1,
  "variantgroups": [{"code": "type", "states": scrolls}],
  "shape": {"base": "lostrelics:item/scroll"},
  "texturesByType": {f"*-{s}": {"seal": {"base": f"lostrelics:item/seal-{s}"}} for s in scrolls},
  "creativeinventory": CREATIVE, "materialDensity": 400,
  **FLAT})

W('itemtypes/gliderframe.json', {
  "code": "gliderframe", "class": "LostRelicsGliderFrame", "maxstacksize": 1,
  "shape": {"base": "lostrelics:item/gliderframe"},
  "creativeinventory": CREATIVE, "materialDensity": 500,
  "heldTpIdleAnimation": "holdbothhandslarge",
  "guiTransform": {"translation": T(), "rotation": T(145,-30,0), "origin": T(0.5,0.5,0.5), "scale": 0.85},
  "groundTransform": {"translation": T(), "rotation": T(), "origin": T(0.5,0,0.5), "scale": 1.6},
  "tpHandTransform": {"translation": T(-0.8,-0.2,-0.5), "rotation": T(90,0,0), "origin": T(0.5,0.5,0.5), "scale": 0.7},
  "fpHandTransform": {"translation": T(0,0,0), "rotation": T(20,-20,0), "origin": T(0.5,0.5,0.5), "scale": 1.2}})

W('itemtypes/magiccarpet.json', {
  "code": "magiccarpet", "class": "LostRelicsCarpetItem", "maxstacksize": 1,
  "shape": {"base": "lostrelics:item/magiccarpet"},
  "creativeinventory": CREATIVE, "materialDensity": 300, "liquidSelectable": 1,
  "heldTpIdleAnimation": "holdunderarm", **FLAT})

# ---------------------------------------------------------------- blocks
W('blocktypes/ancientchest.json', {
  "code": "ancientchest", "class": "BlockGenericTypedContainer", "entityclass": "LostRelicsAncientChest",
  "attributes": {
    "inventoryClassName": "chest", "defaultType": "ancient", "types": ["ancient"],
    "collisionSelectionBoxes": {"ancient": [{"x1": 0.125, "y1": 0, "z1": 0.1875, "x2": 0.875, "y2": 0.4875, "z2": 0.75}]},
    "rotatatableInterval": {"ancient": "22.5deg"},
    "drop": {"ancient": True}, "quantitySlots": {"ancient": 1},
    "dialogTitleLangCode": {"ancient": "lostrelics:ancientchest-title"},
    "storageType": {"ancient": 72}, "retrieveOnly": {"ancient": True},
    "shape": {"ancient": "game:block/wood/chest/owl"},
    "openSound": {"path": "game:block/chestopen", "pitch": {"avg": 0.8, "var": 0.1}},
    "closeSound": {"path": "game:block/chestclose", "pitch": {"avg": 0.8, "var": 0.1}},
    "variantByGroup": "side", "variantByGroupInventory": None},
  "behaviors": [{"name": "Lockable"}, {"name": "Container"}],
  "entityBehaviors": [{"name": "Animatable"}],
  "variantgroups": [{"code": "side", "loadFromProperties": "abstract/horizontalorientation"}],
  "creativeinventory": {},
  "creativeinventoryStacksByType": {"*-east": [{"tabs": ["general", "almostmods"], "stacks": [{"type": "block", "code": "ancientchest-east", "attributes": {"type": "ancient"}}]}]},
  "heldTpIdleAnimation": "holdunderarm",
  "shapeInventory": {"base": "game:block/wood/chest/owl", "rotateY": 270},
  "shapeByType": {
    "*-north": {"base": "game:block/wood/chest/owl", "rotateY": 0}, "*-east": {"base": "game:block/wood/chest/owl", "rotateY": 270},
    "*-west": {"base": "game:block/wood/chest/owl", "rotateY": 90}, "*-south": {"base": "game:block/wood/chest/owl", "rotateY": 180}},
  "textures": {
    "ancient-top": {"base": "lostrelics:block/ancientchest/top"}, "ancient-sides2": {"base": "lostrelics:block/ancientchest/sides2"},
    "ancient-sides1": {"base": "lostrelics:block/ancientchest/sides1"}, "ancient-inside": {"base": "lostrelics:block/ancientchest/inside"},
    "top": {"base": "lostrelics:block/ancientchest/top"}, "sides2": {"base": "lostrelics:block/ancientchest/sides2"},
    "sides1": {"base": "lostrelics:block/ancientchest/sides1"}, "inside": {"base": "lostrelics:block/ancientchest/inside"}},
  "blockmaterial": "Wood", "replaceable": 900, "resistance": 3, "lightAbsorption": 0,
  "sideAo": {"all": False}, "sidesolid": {"all": False}, "sideopaque": {"all": False},
  "collisionbox": {"x1": 0.125, "y1": 0, "z1": 0.1875, "x2": 0.875, "y2": 0.4875, "z2": 0.75},
  "selectionbox": {"x1": 0.125, "y1": 0, "z1": 0.1875, "x2": 0.875, "y2": 0.4875, "z2": 0.75},
  "sounds": {"place": "game:block/planks", "hit": "game:block/planks", "break": "game:block/planks", "walk": "game:walk/wood"},
  "materialDensity": 600,
  "tpHandTransform": {"translation": T(-0.9,-0.5,-0.3), "rotation": T(0,90,-102), "scale": 0.56},
  "guiTransform": {"origin": T(0.5,0.25,0.5), "scale": 1.6}})

W('blocktypes/effigy.json', {
  "code": "effigy", "class": "Block", "entityClass": "LostRelicsEffigy",
  "variantgroups": [{"code": "type", "states": ["drifter", "valkoyev", "seraph"]}],
  "shapeByType": {"*-drifter": {"base": "lostrelics:block/effigy-drifter"}, "*-valkoyev": {"base": "lostrelics:block/effigy-valkoyev"}, "*-seraph": {"base": "lostrelics:block/effigy-seraph"}},
  "lightHsvByType": {"*-seraph": [42, 2, 8]},
  "creativeinventory": CREATIVE,
  "blockmaterial": "Stone", "resistance": 3, "lightAbsorption": 0, "replaceable": 100,
  "sidesolid": {"all": False}, "sideopaque": {"all": False}, "sideAo": {"all": False}, "emitSideAo": {"all": False},
  "collisionbox": {"x1": 0.1875, "y1": 0, "z1": 0.1875, "x2": 0.8125, "y2": 0.875, "z2": 0.8125},
  "selectionbox": {"x1": 0.1875, "y1": 0, "z1": 0.1875, "x2": 0.8125, "y2": 0.875, "z2": 0.8125},
  "sounds": {"place": "game:block/rock-hit-pickaxe", "hit": "game:block/rock-hit-pickaxe", "break": "game:block/rock-break-pickaxe", "walk": "game:walk/stone"},
  "materialDensity": 2400, "heldTpIdleAnimation": "holdunderarm",
  "guiTransform": {"origin": T(0.5,0.45,0.5), "scale": 1.3},
  "tpHandTransform": {"translation": T(-1.1,-0.6,-0.6), "rotation": T(0,0,-80), "scale": 0.6}})

W('blocktypes/ancienttablet.json', {
  "code": "ancienttablet", "class": "Block", "entityClass": "LostRelicsTablet",
  "shape": {"base": "game:block/basic/cube"},
  "textures": {"all": {"base": "lostrelics:block/tablet-side"}, "up": {"base": "lostrelics:block/tablet-top"}, "down": {"base": "lostrelics:block/stone-ancient"}},
  "lightHsv": [33, 4, 3],
  "creativeinventory": CREATIVE,
  "blockmaterial": "Stone", "resistance": 4,
  "sounds": {"place": "game:block/rock-hit-pickaxe", "hit": "game:block/rock-hit-pickaxe", "break": "game:block/rock-break-pickaxe", "walk": "game:walk/stone"},
  "materialDensity": 2600})

# ---------------------------------------------------------------- carpet entity
W('entities/magiccarpet.json', {
  "code": "magiccarpet", "class": "LostRelicsMagicCarpet",
  "tags": ["inanimate", "vehicle"], "weight": 40,
  "attributes": {
    "shouldSwivelFromMotion": False, "speedMultiplier": 1, "swimmingOffsetY": 0,
    "requiresPaddlingTool": False, "rightClickPickup": True,
    "mountAnimations": {"idle": "sitflooridle", "ready": "sitflooridle", "forwards": "sitflooridle", "backwards": "sitflooridle"}},
  "hitboxSize": {"x": 1.25, "y": 0.2, "z": 1.25},
  "behaviorConfigs": {
    "passivephysicsmultibox": {
      "collisionBoxes": [{"x1": -0.45, "y1": 0, "z1": -0.6, "x2": 0.45, "y2": 0.1, "z2": 0.6}],
      "groundDragFactor": 1, "airDragFallingFactor": 0.5, "gravityFactor": 0.0},
    "creaturecarrier": {"seats": [{"apName": "SeatAP", "controllable": True, "bodyYawLimit": None, "eyeHeight": 1.1, "animation": "sitflooridle"}]},
    "selectionboxes": {"selectionBoxes": ["SeatAP"]}},
  "client": {
    "size": 1, "renderer": "Shape",
    "shape": {"base": "lostrelics:entity/magiccarpet"},
    "behaviors": [{"code": "passivephysicsmultibox"}, {"code": "interpolateposition"}, {"code": "selectionboxes"}, {"code": "creaturecarrier"}]},
  "server": {
    "behaviors": [{"code": "passivephysicsmultibox"}, {"code": "selectionboxes"}, {"code": "creaturecarrier"}]},
  "sounds": {}})

print('json ok')

# Hammer of Hephaestus Successor: steel-hammer stats, never breaks, keeps anvil work hot
W('itemtypes/hephaestushammer.json', {
  "code": "hephaestushammer", "class": "LostRelicsHephaestusHammer", "maxstacksize": 1,
  "tags": ["tool", "tool-hammer"],
  "attributes": {"rememberToolModeWhenBroken": True, "heldItemPitchFollow": 0.9},
  "behaviors": [{"name": "AnimationAuthoritative"}],
  "tool": "hammer", "tooltier": 5, "attackpower": 2.5,
  "heldTpHitAnimation": "smithingwide",
  "damageType": "BluntAttack",
  "shape": {"base": "game:item/tool/hammer"},
  "textures": {"metal": {"base": "lostrelics:item/metal-hephaestus"}, "wood": {"base": "game:item/tool/handle"}},
  "creativeinventory": CREATIVE, "materialDensity": 7800,
  "guiTransform": {"translation": T(0,0,0), "rotation": T(-77,46,8), "origin": T(0.59,0.5,0.49), "scale": 2.6},
  "groundTransform": {"translation": T(0,0,0), "rotation": T(0,0,0), "origin": T(0.5,0.45,0.5), "scale": 4.5},
  "tpHandTransform": {"translation": T(-0.65,-0.48,-0.52), "rotation": T(90,1,0), "scale": 1}})

W('itemtypes/book-spellbinding.json', json.loads(r'''{
 "code": "book-spellbinding",
 "class": "LostRelicsSpellbinding",
 "maxstacksize": 1,
 "shape": {
  "base": "lostrelics:item/book"
 },
 "creativeinventory": {
  "general": [
   "*"
  ],
  "almostmods": [
   "*"
  ]
 },
 "materialDensity": 600,
 "guiTransform": {
  "translation": {
   "x": 0,
   "y": 0,
   "z": 0
  },
  "rotation": {
   "x": 145,
   "y": -12,
   "z": 0
  },
  "origin": {
   "x": 0.5,
   "y": 0.06,
   "z": 0.5
  },
  "scale": 2.6
 },
 "groundTransform": {
  "translation": {
   "x": 0,
   "y": 0,
   "z": 0
  },
  "rotation": {
   "x": 0,
   "y": 0,
   "z": 0
  },
  "origin": {
   "x": 0.5,
   "y": 0,
   "z": 0.5
  },
  "scale": 3
 },
 "tpHandTransform": {
  "translation": {
   "x": -0.9,
   "y": -0.1,
   "z": -0.8
  },
  "rotation": {
   "x": 0,
   "y": -90,
   "z": 0
  },
  "origin": {
   "x": 0.5,
   "y": 0.06,
   "z": 0.5
  },
  "scale": 0.6
 },
 "fpHandTransform": {
  "translation": {
   "x": 0,
   "y": 0.1,
   "z": 0
  },
  "rotation": {
   "x": 30,
   "y": -30,
   "z": 0
  },
  "origin": {
   "x": 0.5,
   "y": 0.1,
   "z": 0.5
  },
  "scale": 2.2
 },
 "textures": {
  "cover": {
   "base": "lostrelics:item/cover-spellbinding"
  },
  "gem": {
   "base": "lostrelics:item/seal-smiting"
  }
 }
}'''))

W('recipes/grid/spellbinding.json', json.loads(r'''[
 {
  "ingredientPattern": "SSS,SBS,SSS",
  "width": 3,
  "height": 3,
  "ingredients": {
   "S": {
    "type": "item",
    "code": "lostrelics:scroll-avaloy"
   },
   "B": {
    "type": "item",
    "code": "lostrelics:book-spellbinding"
   }
  },
  "output": {
   "type": "item",
   "code": "lostrelics:book-spellbinding",
   "attributes": {
    "boundScroll": "avaloy"
   }
  }
 },
 {
  "ingredientPattern": "SSS,SBS,SSS",
  "width": 3,
  "height": 3,
  "ingredients": {
   "S": {
    "type": "item",
    "code": "lostrelics:scroll-valkoyev"
   },
   "B": {
    "type": "item",
    "code": "lostrelics:book-spellbinding"
   }
  },
  "output": {
   "type": "item",
   "code": "lostrelics:book-spellbinding",
   "attributes": {
    "boundScroll": "valkoyev"
   }
  }
 },
 {
  "ingredientPattern": "SSS,SBS,SSS",
  "width": 3,
  "height": 3,
  "ingredients": {
   "S": {
    "type": "item",
    "code": "lostrelics:scroll-ascendance"
   },
   "B": {
    "type": "item",
    "code": "lostrelics:book-spellbinding"
   }
  },
  "output": {
   "type": "item",
   "code": "lostrelics:book-spellbinding",
   "attributes": {
    "boundScroll": "ascendance"
   }
  }
 },
 {
  "ingredientPattern": "SSS,SBS,SSS",
  "width": 3,
  "height": 3,
  "ingredients": {
   "S": {
    "type": "item",
    "code": "lostrelics:scroll-reconstruction"
   },
   "B": {
    "type": "item",
    "code": "lostrelics:book-spellbinding"
   }
  },
  "output": {
   "type": "item",
   "code": "lostrelics:book-spellbinding",
   "attributes": {
    "boundScroll": "reconstruction"
   }
  }
 },
 {
  "ingredientPattern": "SSS,SBS,SSS",
  "width": 3,
  "height": 3,
  "ingredients": {
   "S": {
    "type": "item",
    "code": "lostrelics:scroll-smiting"
   },
   "B": {
    "type": "item",
    "code": "lostrelics:book-spellbinding"
   }
  },
  "output": {
   "type": "item",
   "code": "lostrelics:book-spellbinding",
   "attributes": {
    "boundScroll": "smiting"
   }
  }
 }
]'''))

W('blocktypes/genielamp.json', json.loads(r'''{
 "class": "LostRelicsGenieLamp",
 "entityClass": "LostRelicsGenieLamp",
 "blockmaterial": "Metal",
 "lightAbsorption": 0,
 "sideSolid": {
  "all": false
 },
 "sideOpaque": {
  "all": false
 },
 "replaceable": 100,
 "resistance": 1,
 "collisionbox": {
  "x1": 0.18,
  "y1": 0,
  "z1": 0.24,
  "x2": 0.82,
  "y2": 0.43,
  "z2": 0.76
 },
 "selectionbox": {
  "x1": 0.08,
  "y1": 0,
  "z1": 0.24,
  "x2": 0.96,
  "y2": 0.63,
  "z2": 0.76
 },
 "sounds": {
  "place": "game:player/build"
 },
 "rainPermeable": true,
 "heldRightReadyAnimation": "holdinglanternrighthand",
 "guiTransform": {
  "scale": 2.4,
  "origin": {
   "x": 0.5,
   "y": 0.2,
   "z": 0.5
  },
  "rotation": {
   "x": 22,
   "y": 35,
   "z": 0
  }
 },
 "groundTransform": {
  "scale": 1.4
 },
 "code": "genielamp",
 "shape": {
  "base": "lostrelics:block/genielamp"
 },
 "creativeinventory": {
  "general": [
   "*"
  ],
  "almostmods": [
   "*"
  ]
 }
}'''))

W('blocktypes/genielamp-lit.json', json.loads(r'''{
 "class": "LostRelicsGenieLamp",
 "entityClass": "LostRelicsGenieLamp",
 "blockmaterial": "Metal",
 "lightAbsorption": 0,
 "sideSolid": {
  "all": false
 },
 "sideOpaque": {
  "all": false
 },
 "replaceable": 100,
 "resistance": 1,
 "collisionbox": {
  "x1": 0.18,
  "y1": 0,
  "z1": 0.24,
  "x2": 0.82,
  "y2": 0.43,
  "z2": 0.76
 },
 "selectionbox": {
  "x1": 0.08,
  "y1": 0,
  "z1": 0.24,
  "x2": 0.96,
  "y2": 0.63,
  "z2": 0.76
 },
 "sounds": {
  "place": "game:player/build"
 },
 "rainPermeable": true,
 "heldRightReadyAnimation": "holdinglanternrighthand",
 "guiTransform": {
  "scale": 2.4,
  "origin": {
   "x": 0.5,
   "y": 0.2,
   "z": 0.5
  },
  "rotation": {
   "x": 22,
   "y": 35,
   "z": 0
  }
 },
 "groundTransform": {
  "scale": 1.4
 },
 "code": "genielamp-lit",
 "shape": {
  "base": "lostrelics:block/genielamp-lit"
 },
 "lightHsv": [
  4,
  2,
  12
 ]
}'''))

W('recipes/grid/genielamp.json', json.loads(r'''{
 "ingredientPattern": "_F_,BQB,_B_",
 "width": 3,
 "height": 3,
 "ingredients": {
  "F": {
   "type": "block",
   "code": "game:flower-*"
  },
  "B": {
   "type": "item",
   "code": "game:metalplate-brass"
  },
  "Q": {
   "type": "item",
   "code": "game:clearquartz"
  }
 },
 "output": {
  "type": "block",
  "code": "lostrelics:genielamp",
  "quantity": 2
 }
}'''))

# Preserve existing translations and regenerate the entries introduced in 1.5.0.
lang_path = os.path.join(ROOT, "lang", "en.json")
with open(lang_path, encoding="utf-8") as f:
    lang = json.load(f)
lang.update(json.loads(r'''{
 "item-scroll-smiting": "Scroll of Smiting",
 "desc-scroll-smiting": "Channel for one second to call three lightning strikes. They do not start fires.",
 "item-book-spellbinding": "Book of Spellbinding",
 "desc-book-spellbinding": "Bind a blank book with eight matching spell scrolls. Hold right-click to cast the bound spell without consuming the book.",
 "spellbinding-bound": "Book of Spellbinding ({0})",
 "block-genielamp": "Genie’s Lamp",
 "block-genielamp-lit": "Genie’s Lamp (Lit)",
 "desc-genielamp": "Load two flowers to set a channel, then light the lamp. Matched lamps can link a Magic Carpet.",
 "desc-genielamp-lit": "A lit Genie’s Lamp. Use a Magic Carpet on it when a matching lamp is lit.",
 "lamp-third": "Two lamps are already lit on that flower channel.",
 "lamp-no-pair": "There is no active matching lamp in this dimension.",
 "lamp-fuel": "Flowers: {0}/2",
 "spellbinding-kind-avaloy": "Avaloy",
 "spellbinding-kind-valkoyev": "Valkoyev",
 "spellbinding-kind-ascendance": "Ascendance",
 "spellbinding-kind-reconstruction": "Reconstruction",
 "spellbinding-kind-smiting": "Smiting"
}'''))
W("lang/en.json", lang)
