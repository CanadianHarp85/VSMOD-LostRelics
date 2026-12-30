#!/usr/bin/env python3
"""Covers for the Rotted and Blessed Books of Rituals and the Binding of Binds. Run from the repo root."""
import random
from PIL import Image

OUT = "resources/assets/lostrelics/textures/item/cover-%s.png"


def base(color, spread, seed):
    r = random.Random(seed)
    im = Image.new("RGBA", (16, 16))
    for x in range(16):
        for y in range(16):
            k = 1 + r.uniform(-spread, spread)
            im.putpixel((x, y), tuple(min(255, int(c * k)) for c in color) + (255,))
    return im, r


im, r = base((92, 78, 50), .14, 1)
for _ in range(9):  # mould spreads in blots
    x, y, c = r.randrange(16), r.randrange(16), r.choice([(96, 116, 58), (58, 46, 32), (122, 128, 74)])
    for dx, dy in ((0, 0), (1, 0), (0, 1), (-1, 0), (0, -1)):
        if r.random() < .8:
            im.putpixel(((x + dx) % 16, (y + dy) % 16), c + (255,))
im.save(OUT % "rotted")

im, r = base((244, 236, 212), .03, 2)
gold = (222, 176, 62, 255)
for i in range(16):
    for p in ((i, 0), (i, 15), (0, i), (15, i)):
        im.putpixel(p, gold)
for i in range(3, 13):
    im.putpixel((7, i), gold), im.putpixel((8, i), gold), im.putpixel((i, 7), gold), im.putpixel((i, 8), gold)
for x, y in ((5, 5), (10, 5), (5, 10), (10, 10)):
    im.putpixel((x, y), gold)
im.save(OUT % "blessed")

im, r = base((58, 36, 84), .1, 3)
for i in range(16):  # two crossed chains
    for x in (i, 15 - i):
        im.putpixel((x, i), (196, 190, 204, 255) if i % 3 else (112, 106, 122, 255))
        if i % 3 == 1 and x < 15:
            im.putpixel((x + 1, i), (150, 144, 160, 255))
for x in range(6, 10):
    for y in range(6, 10):
        im.putpixel((x, y), (226, 184, 72, 255) if x in (6, 9) or y in (6, 9) else (40, 24, 58, 255))
im.save(OUT % "binding")
