"""Black hole wall tops: pure black read as pits -> dark violet stone top with soft blotches (2026-12-07)."""
import sys, numpy as np
from PIL import Image
p = sys.argv[1]; out = sys.argv[2]
im = Image.open(p).convert('RGBA'); a = np.array(im).astype(int)
rgb = a[..., :3]
black = (rgb.sum(-1) <= 24) & (a[..., 3] > 0)
h, w = black.shape
# keep 1-2px black outlines: only fill black that is black in a 5x5 window (eroded)
cnt = sum(np.roll(np.roll(black, dy, 0), dx, 1).astype(int) for dy in (-1, 0, 1) for dx in (-1, 0, 1))
voidish = black | (cnt >= 6)  # isolated specks count as void
er = voidish.copy()
for dy in range(-2, 3):
    for dx in range(-2, 3):
        er &= np.roll(np.roll(voidish, dy, 0), dx, 1)
# grow back by 1 so the fill reaches 1px from the outline
gr = er.copy()
for dy in (-1, 0, 1):
    for dx in (-1, 0, 1):
        gr |= np.roll(np.roll(er, dy, 0), dx, 1)
black = gr & black
rng = np.random.default_rng(7)
# low-frequency noise on an 8px grid, tiled every 32px so tiles stay seamless
g = rng.random((4, 4))
yy, xx = np.mgrid[0:h, 0:w]
def smooth(y, x):
    fy, fx = (y % 32) / 8.0, (x % 32) / 8.0
    y0, x0 = fy.astype(int) % 4, fx.astype(int) % 4
    y1, x1 = (y0 + 1) % 4, (x0 + 1) % 4
    ty, tx = fy - fy.astype(int), fx - fx.astype(int)
    return (g[y0, x0] * (1-tx) + g[y0, x1] * tx) * (1-ty) + (g[y1, x0] * (1-tx) + g[y1, x1] * tx) * ty
n = smooth(yy, xx)
c0, c1, c2 = np.array([16, 14, 30]), np.array([21, 19, 38]), np.array([26, 24, 46])
col = np.where((n < 0.4)[..., None], c0, np.where((n < 0.75)[..., None], c1, c2))
rgb = np.where(black[..., None], col, rgb)
# dim the orange specks that sit on the top
spark = (rgb[..., 0] > 140) & (rgb[..., 2] < 80)
near_black = np.zeros_like(black)
for dy in (-1, 0, 1):
    for dx in (-1, 0, 1):
        near_black |= np.roll(np.roll(black, dy, 0), dx, 1)
spark &= near_black & ~np.roll(np.roll(~black, 2, 0), 0, 1)
a[..., :3] = rgb
Image.fromarray(a.astype(np.uint8), 'RGBA').save(out)
print('black px', black.sum())
