"""Per-map 0-gen colour fixes on a 1x tileset sheet. usage: python3 tone.py <map> <in.png> <out.png>"""
import sys, colorsys
from PIL import Image

name, src, dst = sys.argv[1:4]
im = Image.open(src).convert('RGBA')
px = im.load()
for x in range(im.width):
    for y in range(im.height):
        r, g, b, a = px[x, y]
        h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        if name == 'm2':
            # floor under 0.24 lum, bright grey wall tops pulled down hard, hue nudged away from the cloak navy
            v *= 0.72
            if v > 0.38:
                v = 0.38 + (v - 0.38) * 0.35
            if 0.55 <= h <= 0.70:
                h = h - 0.03
                s *= 0.80
        elif name == 'm5':
            # lava rims: keep the glow but stop it from shouting
            if 0.0 <= h <= 0.12 and s > 0.5 and v > 0.55:
                v = 0.55 + (v - 0.55) * 0.45
                s *= 0.92
        elif name == 'bh':
            # brown brick face -> charcoal obsidian, gold light kept
            if 0.02 <= h <= 0.13 and v < 0.62 and not (s > 0.6 and v > 0.5):
                s *= 0.22
                v *= 0.85
        elif name == 'm3':
            pass
        R, G, B = colorsys.hsv_to_rgb(h, s, v)
        px[x, y] = (int(R * 255), int(G * 255), int(B * 255), a)
im.save(dst)
