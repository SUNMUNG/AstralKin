"""Soften floor patches so they don't read as hazards (2026-12-07).
Pixels are split into floor / patch by 5x5 neighbourhood mean (nearer the base floor tile mean or the
all-patch tile mean). Patch pixels are pulled toward the floor mean and their contrast scaled; bright
saturated rim pixels (hue rim) are toned to the patch body.
usage: patch_tone.py <repo> <theme> <contrast> <shift> <rimfix 0/1> <out>"""
import sys, numpy as np
from PIL import Image
repo, theme, k, s, rimfix, out = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4]), sys.argv[5] == '1', sys.argv[6]
D = repo + '/Assets/Art/Tiles/Dungeon/'
T = 32
sheet = np.array(Image.open(D + theme + '.png').convert('RGBA')).astype(float)
patch = np.array(Image.open(D + theme + '_Patch.png').convert('RGBA')).astype(float)
rgb = patch[..., :3]
fm = sheet[64:96, 64:96, :3].reshape(-1, 3).mean(0)
cells = [(tx, ty) for ty in range(4) for tx in range(4)]
cm = [rgb[ty*T:ty*T+T, tx*T:tx*T+T].reshape(-1, 3).mean(0) for tx, ty in cells]
up = max(range(16), key=lambda i: np.abs(cm[i] - fm).sum())
pm = cm[up]
# neighbourhood mean
R = 4
pad = np.pad(rgb, ((R, R), (R, R), (0, 0)), mode='edge')
nb = sum(pad[dy:dy+rgb.shape[0], dx:dx+rgb.shape[1]] for dy in range(2*R+1) for dx in range(2*R+1)) / (2*R+1)**2
ispatch = np.abs(nb - pm).sum(-1) < np.abs(nb - fm).sum(-1)
if len(sys.argv) > 7 and sys.argv[7] == 'std':
    # texture split (patch = busy stripes, floor = smooth): local std of luminance
    L = rgb.mean(-1)
    padL = np.pad(L, R, mode='edge')
    win = np.stack([padL[dy:dy+L.shape[0], dx:dx+L.shape[1]] for dy in range(2*R+1) for dx in range(2*R+1)])
    sd = win.std(0)
    fsd = np.median(sd[64:96, 64:96]) if False else None
    ty, tx = divmod(up, 4)
    usd = np.median(sd[ty*T:ty*T+T, tx*T:tx*T+T])
    flat = sheet[64:96, 64:96, :3].mean(-1)
    fsd = flat.std() * 0.8
    ispatch = sd > (usd + fsd) / 2
    print('std split floor', round(fsd, 1), 'patch', round(usd, 1))
new = fm + (rgb - pm) * k + (pm - fm) * s
if rimfix:
    sat = rgb.max(-1) - rgb.min(-1)
    rim = (sat > 90) & (rgb[..., 0] > 140)
    # rim / ember pixels -> the floor's own darker-warm tone (no glow)
    tone = fm * 1.15
    new = np.where(rim[..., None], tone, new)
    ispatch = ispatch | rim
rgb2 = np.where(ispatch[..., None], np.clip(new, 0, 255), rgb)
# near-black crack lines read as holes: lift them to the darkest floor step
dark = rgb2.sum(-1) < 40
lift = np.percentile(sheet[64:96, 64:96, :3].reshape(-1, 3).sum(-1), 5) / 3
rgb2 = np.where(dark[..., None], np.maximum(rgb2, rgb2 * 0 + fm * 0.55), rgb2)
o = patch.copy(); o[..., :3] = rgb2
im = Image.fromarray(o.astype(np.uint8), 'RGBA')
q = im.convert('RGB').quantize(48, method=Image.MEDIANCUT, dither=Image.NONE).convert('RGBA')
q.putalpha(im.getchannel('A'))
q.save(out)
print(theme, 'up cell', cells[up], 'patch px', ispatch.sum(), 'floor mean', fm.round(), 'patch mean', pm.round(), 'colours', len(q.getcolors(99999)))
