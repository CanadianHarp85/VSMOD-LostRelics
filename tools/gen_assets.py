import json, os, random, math
from PIL import Image, ImageDraw

ROOT = '/home/user/LostRelics/resources/assets/lostrelics'
def P(*a):
    p = os.path.join(ROOT, *a); os.makedirs(os.path.dirname(p), exist_ok=True); return p

rnd = random.Random(42)

def noise_tex(path, base, var=18, size=16, pattern=None, seed=0):
    r = random.Random(seed)
    im = Image.new('RGBA', (size, size))
    px = im.load()
    for y in range(size):
        for x in range(size):
            v = r.randint(-var, var)
            c = tuple(max(0, min(255, base[i] + v)) for i in range(3)) + (255,)
            px[x, y] = c
    if pattern: pattern(im)
    im.save(path)

def metal(base, seed):
    def pat(im):
        d = ImageDraw.Draw(im)
        for y in range(16):
            for x in range(16):
                r,g,b,a = im.getpixel((x,y))
                k = 1.0 + 0.25*math.sin((x+y)*0.6)
                im.putpixel((x,y),(min(255,int(r*k)),min(255,int(g*k)),min(255,int(b*k)),255))
    return pat

# ---------------------------------------------------------------- textures
T = {}
def tex(name, base, var=16, pattern=None, seed=None):
    noise_tex(P('textures', name + '.png'), base, var, pattern=pattern, seed=seed if seed is not None else hash(name) & 0xffff)

# metals
tex('item/metal-silver', (190,195,205), 12, metal(0,1))
tex('item/metal-gold', (215,170,60), 12, metal(0,2))
tex('item/metal-bronze', (170,110,60), 12, metal(0,3))
tex('item/metal-dark', (70,70,80), 10, metal(0,4))
tex('item/metal-bone', (220,210,185), 10)
# gems
for n, c in {'aqua':(60,170,230),'violet':(150,70,210),'amber':(230,140,40),'green':(60,200,90),'red':(210,40,40),'white':(240,240,235),'teal':(40,190,170),'fire':(250,110,30),'black':(30,30,35)}.items():
    def gem(im, c=c):
        d = ImageDraw.Draw(im)
        d.rectangle([0,0,15,15], fill=c+(255,))
        d.line([1,1,6,6], fill=(255,255,255,255)); d.point([2,1],(255,255,255,255))
        for y in range(16):
            for x in range(16):
                r,g,b,a = im.getpixel((x,y)); k = 1.15 - (x+y)/40
                im.putpixel((x,y),(min(255,int(r*k)),min(255,int(g*k)),min(255,int(b*k)),255))
    tex('item/gem-' + n, c, 0, gem)
# leather, cloth, parchment, wood
tex('item/leather', (110,70,40), 14)
tex('item/leather-dark', (55,40,30), 10)
tex('item/parchment', (225,205,160), 10)
tex('item/wood', (120,85,50), 12)
def carpet(im):
    d = ImageDraw.Draw(im)
    d.rectangle([0,0,15,15], fill=(140,25,40,255))
    d.rectangle([1,1,14,14], outline=(220,170,60,255))
    d.rectangle([3,3,12,12], outline=(30,60,120,255))
    d.polygon([(8,4),(12,8),(8,12),(4,8)], outline=(220,170,60,255))
    d.point([8,8], (240,240,230,255))
tex('item/carpet', (140,25,40), 0, carpet)
tex('item/tassel', (220,170,60), 14)
# scroll seals & ribbons
for n,c in {'everform':(80,200,120),'avaloy':(120,200,255),'valkoyev':(210,50,40),'ascendance':(250,235,150),'reconstruction':(200,120,255)}.items():
    tex('item/seal-' + n, c, 12)
# stone for effigies / tablet
tex('block/stone-ancient', (95,95,100), 14)
tex('block/stone-pale', (205,200,190), 12)
tex('block/stone-dark', (45,40,45), 10)
tex('block/drifter-flesh', (110,105,95), 18)
tex('block/seraph-glow', (235,235,255), 10)
def glyphs(im, col=(60,200,230)):
    d = ImageDraw.Draw(im)
    r = random.Random(7)
    d.rectangle([0,0,15,15], outline=(60,60,66,255))
    for i in range(6):
        x = r.randint(2,12); y = r.randint(2,12)
        d.line([x,y,x+r.randint(-2,2),y+r.randint(1,3)], fill=col+(255,))
        d.point([x+1,y], col+(255,))
tex('block/tablet-top', (85,88,92), 10, glyphs)
tex('block/tablet-side', (80,82,86), 10, lambda im: ImageDraw.Draw(im).line([0,3,15,3], fill=(60,200,230,255)))

# ---------------------------------------------------------------- charcoal owl chest
src = '/mnt/user-data/uploads/Vintagestory/assets/survival/textures/block/wood/chest/owl'
for n in ['inside','sides1','sides2','top']:
    im = Image.open(os.path.join(src, n + '.png')).convert('RGBA')
    px = im.load()
    for y in range(im.size[1]):
        for x in range(im.size[0]):
            r,g,b,a = px[x,y]
            l = 0.30*r + 0.59*g + 0.11*b
            v = int(12 + l * 0.42)
            px[x,y] = (v, v, min(255, v + 3), a)
    im.save(P('textures','block','ancientchest', n + '.png'))

# ---------------------------------------------------------------- shape helper
def box(name, fr, to, texmap, rot=None, origin=None):
    # texmap: single '#code' or dict face->code
    faces = {}
    dims = [to[i]-fr[i] for i in range(3)]
    def uvfor(face):
        w, h = {'north':(dims[0],dims[1]),'south':(dims[0],dims[1]),'east':(dims[2],dims[1]),'west':(dims[2],dims[1]),'up':(dims[0],dims[2]),'down':(dims[0],dims[2])}[face]
        w = max(0.5, min(16, w)); h = max(0.5, min(16, h))
        return [0, 0, w, h]
    for f in ['north','east','south','west','up','down']:
        t = texmap if isinstance(texmap, str) else texmap.get(f, texmap.get('*'))
        faces[f] = {'texture': t, 'uv': uvfor(f)}
    e = {'name': name, 'from': fr, 'to': to, 'faces': faces}
    if rot:
        e['rotationOrigin'] = origin or [(fr[i]+to[i])/2 for i in range(3)]
        for k,v in rot.items(): e['rotation'+k.upper()] = v
    return e

def shape(path, textures, elements, extra=None):
    s = {'textureWidth': 16, 'textureHeight': 16, 'textures': textures, 'elements': elements}
    if extra: s.update(extra)
    json.dump(s, open(P('shapes', path + '.json'), 'w'), indent=1)

# ring: square band lying flat + gem
shape('item/ring', {'metal': 'lostrelics:item/metal-silver', 'gem': 'lostrelics:item/gem-aqua'}, [
    box('b1', [5,0,5],[11,1.5,6], '#metal'), box('b2', [5,0,10],[11,1.5,11], '#metal'),
    box('b3', [5,0,6],[6,1.5,10], '#metal'), box('b4', [10,0,6],[11,1.5,10], '#metal'),
    box('gem', [7,0.5,4],[9,2.5,6], '#gem'),
])
# necklace: chain loop + pendant
shape('item/necklace', {'metal': 'lostrelics:item/metal-gold', 'gem': 'lostrelics:item/gem-amber'}, [
    box('c1', [3,0,3],[13,0.5,3.5], '#metal'), box('c2', [3,0,3.5],[3.5,0.5,11], '#metal'),
    box('c3', [12.5,0,3.5],[13,0.5,11], '#metal'),
    box('c4', [3.5,0,10.5],[6.5,0.5,11], '#metal'), box('c5', [9.5,0,10.5],[12.5,0.5,11], '#metal'),
    box('c6', [6.5,0,11],[7.5,0.5,12], '#metal'), box('c7', [8.5,0,11],[9.5,0.5,12], '#metal'),
    box('mount', [6.5,0,12],[9.5,1,15], '#metal'), box('gem', [7,0.5,12.5],[9,1.6,14.5], '#gem'),
])
# gauntlet: cuff + hand + fingers
shape('item/gauntlet', {'metal': 'lostrelics:item/metal-dark', 'gem': 'lostrelics:item/gem-fire', 'leather': 'lostrelics:item/leather-dark'}, [
    box('cuff', [5,0,1],[11,4,6], '#metal'), box('hand', [5.5,0,6],[10.5,3,10.5], '#leather'),
    box('f1', [5.5,0,10.5],[6.5,2,14], '#metal'), box('f2', [7,0,10.5],[8,2,14.5], '#metal'),
    box('f3', [8.5,0,10.5],[9.5,2,14.2], '#metal'), box('f4', [9.8,0,10.5],[10.5,1.8,13], '#metal'),
    box('gem', [7,4,2.5],[9,4.6,4.5], '#gem'),
])
# belt: loop + buckle
shape('item/belt', {'leather': 'lostrelics:item/leather', 'metal': 'lostrelics:item/metal-bronze', 'gem': 'lostrelics:item/gem-white'}, [
    box('l1', [2,0,2],[14,2,3], '#leather'), box('l2', [2,0,13],[14,2,14], '#leather'),
    box('l3', [2,0,3],[3,2,13], '#leather'), box('l4', [13,0,3],[14,2,13], '#leather'),
    box('buckle', [6,0,12.5],[10,2.5,14.5], '#metal'), box('gem', [7.25,0.5,14.3],[8.75,2,14.8], '#gem'),
])
# scroll: roll + caps + seal
shape('item/scroll', {'paper': 'lostrelics:item/parchment', 'wood': 'lostrelics:item/wood', 'seal': 'lostrelics:item/seal-everform'}, [
    box('roll', [6.5,0,2],[9.5,3,14], '#paper'),
    box('cap1', [6,-0.25,1],[10,3.25,2], '#wood'), box('cap2', [6,-0.25,14],[10,3.25,15], '#wood'),
    box('ribbon', [6.25,0,7.5],[9.75,3.2,8.5], '#seal'), box('seal', [7.25,2.9,7],[8.75,3.6,9], '#seal'),
])
# glider frame: spine + crossbar + struts + grip
shape('item/gliderframe', {'wood': 'lostrelics:item/wood', 'metal': 'lostrelics:item/metal-bronze', 'cloth': 'lostrelics:item/leather'}, [
    box('spine', [7.5,7.5,-8],[8.5,8.5,24], '#wood'),
    box('bar', [-8,7.5,9],[24,8.5,10], '#wood'),
    box('strutL', [-7,7.6,9.5],[8,8.4,10.3], '#wood', {'y': 25}, [8,8,9.5]),
    box('strutR', [8,7.6,9.5],[23,8.4,10.3], '#wood', {'y': -25}, [8,8,9.5]),
    box('grip', [7,6,3],[9,7.5,6], '#cloth'),
    box('joint', [7,7,8.5],[9,9,10.5], '#metal'),
])
# effigy: pedestal + body + head
def effigy(kind, body, head, extra):
    shape('block/effigy-' + kind, {'stone': 'lostrelics:block/stone-ancient', 'body': body, 'head': head}, [
        box('base', [3,0,3],[13,2,13], '#stone'), box('plinth', [4,2,4],[12,3,12], '#stone'),
        box('body', [6,3,6.5],[10,10,9.5], '#body'),
        box('armL', [4.5,6,7],[6,9.5,9], '#body'), box('armR', [10,6,7],[11.5,9.5,9], '#body'),
        box('head', [6.5,10,6.5],[9.5,13,9.5], '#head'),
    ] + extra)
effigy('drifter', 'lostrelics:block/drifter-flesh', 'lostrelics:block/drifter-flesh',
       [box('hunch', [6,9,9.5],[10,11,10.5], 'lostrelics:block/drifter-flesh'.join(['#',''])[:1] + 'body')])
effigy('valkoyev', 'lostrelics:block/stone-dark', 'lostrelics:block/stone-dark',
       [box('crownL', [6.5,13,6.5],[7.5,14.5,7.5], '#head'), box('crownR', [8.5,13,8.5],[9.5,14.5,9.5], '#head'),
        box('blade', [11.5,3,7.5],[12.5,12,8.5], '#head')])
effigy('seraph', 'lostrelics:block/stone-pale', 'lostrelics:block/seraph-glow',
       [box('wingL', [2.5,6,8.5],[6,12,9.5], '#head', {'z': 15}, [6,9,9]), box('wingR', [10,6,8.5],[13.5,12,9.5], '#head', {'z': -15}, [10,9,9]),
        box('halo', [6,13.5,7.5],[10,14,8.5], '#head')])
# carpet entity: long axis X like the vanilla raft, centred on 8,8
cf = {f: {'texture': '#carpet', 'uv': [0,0,16,16] if f in ('up','down') else [0,0,16,0.5]} for f in ['north','east','south','west','up','down']}
shape('entity/magiccarpet', {'carpet': 'lostrelics:item/carpet', 'tassel': 'lostrelics:item/tassel'}, [
    {'name': 'Carpet', 'from': [-2,0,1], 'to': [18,0.5,15], 'faces': cf,
     'attachmentpoints': [{'code': 'SeatAP', 'posX': 10, 'posY': 0.5, 'posZ': 7, 'rotationX': 0, 'rotationY': 0, 'rotationZ': 0}]},
] + [box('t%d' % i, [-3.5, 0, z], [-2, 0.3, z + 0.5], '#tassel') for i, z in enumerate([1.5, 4.5, 7.75, 11, 14])]
  + [box('u%d' % i, [18, 0, z], [19.5, 0.3, z + 0.5], '#tassel') for i, z in enumerate([1.5, 4.5, 7.75, 11, 14])])
# carpet item: rolled-up carpet
shape('item/magiccarpet', {'carpet': 'lostrelics:item/carpet', 'tassel': 'lostrelics:item/tassel'}, [
    box('roll', [2,0,6],[14,4,10], '#carpet'), box('tie1', [4,-0.2,5.8],[5,4.2,10.2], '#tassel'), box('tie2', [11,-0.2,5.8],[12,4.2,10.2], '#tassel'),
])
print('ok')

# ---------------------------------------------------------------- v1.1.0 additions
tex('item/metal-magicsteel', (120,150,185), 10, metal(0,5))
tex('item/metal-iron', (95,92,90), 12, metal(0,6))
for n, c in {'blue':(50,90,220),'pearl':(225,230,240),'ochre':(200,160,60),'drift':(120,150,120)}.items():
    def gem(im, c=c):
        d = ImageDraw.Draw(im)
        d.rectangle([0,0,15,15], fill=c+(255,))
        d.line([1,1,6,6], fill=(255,255,255,255)); d.point([2,1],(255,255,255,255))
        for y in range(16):
            for x in range(16):
                r,g,b,a = im.getpixel((x,y)); k = 1.15 - (x+y)/40
                im.putpixel((x,y),(min(255,int(r*k)),min(255,int(g*k)),min(255,int(b*k)),255))
    tex('item/gem-' + n, c, 0, gem)
# circlet: thin headband ring + front gem with little points
shape('item/circlet', {'metal': 'lostrelics:item/metal-silver', 'gem': 'lostrelics:item/gem-blue'}, [
    box('c1', [3,0,3],[13,1,3.75], '#metal'), box('c2', [3,0,12.25],[13,1,13], '#metal'),
    box('c3', [3,0,3.75],[3.75,1,12.25], '#metal'), box('c4', [12.25,0,3.75],[13,1,12.25], '#metal'),
    box('crest', [6.5,0,1.5],[9.5,1.5,3], '#metal'), box('p1', [5.5,0,2],[6.5,1,3], '#metal'), box('p2', [9.5,0,2],[10.5,1,3], '#metal'),
    box('gem', [7,0.75,1.75],[9,2,2.75], '#gem'),
])

# Hephaestus hammer head: glowing ember-bronze
def ember(im):
    for y in range(16):
        for x in range(16):
            r,g,b,a = im.getpixel((x,y))
            if (x*7 + y*3) % 11 == 0: im.putpixel((x,y),(255,170,60,255))
tex('item/metal-hephaestus', (175,85,40), 14, ember)

# ---------------------------------------------------------------- v1.2.0 additions
def cloth(base, seed, stripe=None):
    def pat(im):
        for y in range(16):
            for x in range(16):
                r,g,b,a = im.getpixel((x,y)); k = 1.0 + (0.08 if x % 4 == 0 else 0) - (0.06 if y % 5 == 0 else 0)
                im.putpixel((x,y),(min(255,int(r*k)),min(255,int(g*k)),min(255,int(b*k)),255))
        if stripe:
            d = ImageDraw.Draw(im); d.line([0,14,15,14], fill=stripe+(255,)); d.line([0,15,15,15], fill=stripe+(255,))
    return pat
tex('item/cloth-valkoyev', (230,232,236), 8, cloth(0,1,(200,170,60)))
tex('item/cloth-whimsy', (120,190,200), 10, cloth(0,2,(240,200,230)))
tex('item/cloth-dashing', (150,30,35), 10, cloth(0,3,(220,180,60)))
tex('item/cloth-carrying', (95,70,45), 10, cloth(0,4,(215,170,60)))
tex('item/cloth-sailing', (235,235,225), 8, cloth(0,5,(40,90,170)))
tex('item/cover-bounding', (110,50,140), 10)
tex('item/cover-soaring', (200,200,215), 10)
tex('item/cover-rigidity', (70,70,75), 8)
tex('item/cover-valois', (235,215,150), 8)
tex('item/cover-warding', (40,110,170), 10)
for n, c in {'skyblue':(110,200,240),'rainbow':(230,120,200)}.items():
    def gem(im, c=c):
        d = ImageDraw.Draw(im)
        d.rectangle([0,0,15,15], fill=c+(255,))
        d.line([1,1,6,6], fill=(255,255,255,255))
    tex('item/gem-' + n, c, 0, gem)
# cloak: folded cloth with a clasp
shape('item/cloak', {'cloth': 'lostrelics:item/cloth-valkoyev', 'metal': 'lostrelics:item/metal-gold', 'gem': 'lostrelics:item/gem-white'}, [
    box('fold1', [2,0,3],[14,1,13], '#cloth'), box('fold2', [3,1,4],[13,2,12], '#cloth'),
    box('hood', [5,2,4],[11,3,7], '#cloth'),
    box('clasp', [6.5,2,7.5],[9.5,3,9], '#metal'), box('gem', [7.25,2.6,7.75],[8.75,3.3,8.75], '#gem'),
])
# book: cover, pages, clasp gem
shape('item/book', {'cover': 'lostrelics:item/cover-bounding', 'paper': 'lostrelics:item/parchment', 'gem': 'lostrelics:item/gem-violet', 'metal': 'lostrelics:item/metal-gold'}, [
    box('back', [3,0,2],[13,0.75,14], '#cover'), box('pages', [3.5,0.75,2.5],[12.75,3.25,13.5], '#paper'),
    box('front', [3,3.25,2],[13,4,14], '#cover'), box('spine', [2.5,0,2],[3,4,14], '#cover'),
    box('gem', [7,4,7],[9,4.6,9], '#gem'), box('c1', [12,0.5,7],[13.5,3.5,9], '#metal'),
])

# Book of Valois cooldown overlays: dark band from the top, shrinking as it recharges
for k in range(1, 11):
    im = Image.new('RGBA', (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    h = int(round(32 * k / 10))
    d.rectangle([0, 0, 31, h - 1], fill=(10, 10, 20, 200))
    im.save(P('textures', 'gui', 'cooldown-%d.png' % k))
