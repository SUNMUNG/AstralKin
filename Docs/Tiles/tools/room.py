"""Compose a 1맵 reference room the same way DungeonSkin.cs picks Wang tiles.
usage: python3 room.py <sheet.png> <out.png> [--polish]
--polish adds props, wall-base shadow and the character drop shadow."""
import json, sys, random
from PIL import Image, ImageDraw, ImageFilter

T = 32
COLS, ROWS = 20, 12          # tiles (640 x 384)
sheet = Image.open(sys.argv[1]).convert('RGBA')
out_path = sys.argv[2]
polish = '--polish' in sys.argv
patch_path = next((a.split('=',1)[1] for a in sys.argv if a.startswith('--patch=')), None)
darken = '--darken' in sys.argv
flip = '--flip' in sys.argv
FR = random.Random(9)
meta = json.load(open(next((a.split('=',1)[1] for a in sys.argv if a.startswith('--meta=')), 'meta.json')))
DK = float(next((a.split('=',1)[1] for a in sys.argv if a.startswith('--dk=')), '0.55'))
if '--darken' in sys.argv:
    import colorsys
    px = sheet.load()
    for x in range(sheet.width):
        for y in range(sheet.height):
            r_, g, b, a = px[x, y]
            h, s_, v = colorsys.rgb_to_hsv(r_ / 255, g / 255, b / 255)
            if 0.62 <= h <= 0.80 and v > 0.40:
                v = 0.40 + (v - 0.40) * DK
                s_ = min(1, s_ * 1.05)
                R, G, B = colorsys.hsv_to_rgb(h, s_, v)
                px[x, y] = (int(R * 255), int(G * 255), int(B * 255), a)
    sheet.save('new_sheet_dark.png')
CMAP = {'lower': 'l', 'upper': 'u', 'transition': 't'}
tiles = []
for t in meta['tileset_data']['tiles']:
    c = t['corners']
    corners = ''.join(CMAP[c[k]] for k in ('NW', 'NE', 'SW', 'SE'))
    pat = sum((t['pattern_4x4']['row_%d' % i] for i in range(4)), [])
    b = t['bounding_box']
    tiles.append((corners, pat, sheet.crop((b['x'], b['y'], b['x'] + T, b['y'] + T))))

# vertex wall grid (ROWS+1 x COLS+1), y down
V = [[False] * (COLS + 1) for _ in range(ROWS + 1)]
def wall(r0, r1, c0, c1):
    for r in range(r0, r1 + 1):
        for c in range(c0, c1 + 1):
            if 0 <= r <= ROWS and 0 <= c <= COLS:
                V[r][c] = True
wall(0, 2, 0, COLS)          # top wall (canopy + face)
wall(0, ROWS, 0, 0)          # left
wall(0, ROWS, COLS, COLS)    # right
wall(ROWS, ROWS, 0, COLS)    # bottom
wall(6, 7, 4, 5)             # bush clump left
wall(6, 7, 15, 16)           # bush clump right
for c in range(9, 12):       # door gap in the bottom wall
    V[ROWS][c] = False

def isw(r, c):
    if r < 0 or c < 0 or c > COLS: return True
    if r > ROWS: return V[ROWS][min(max(c, 0), COLS)]
    return V[r][c]
def up(r, c): return isw(r, c) and isw(r + 1, c)
def vert(r, c):
    if up(r, c): return 'u'
    if up(r - 1, c): return 't'
    return 'l'

# floor patch vertices (second ground) for variety
P = [[False] * (COLS + 1) for _ in range(ROWS + 1)]
for (pr, pc_, rad) in [(5, 2, 1), (9, 6, 1.5), (4, 11, 1), (8, 13, 1), (10, 18, 1), (5, 17, 0.7), (9, 9, 0.7)]:
    for r in range(ROWS + 1):
        for c in range(COLS + 1):
            if (r - pr) ** 2 + ((c - pc_) * 0.8) ** 2 <= rad * rad + 0.3:
                P[r][c] = True
PT = {}
if patch_path:
    ps = Image.open(patch_path).convert('RGBA')
    pb = next((a.split('=',1)[1] for a in sys.argv if a.startswith('--patchbase=')), None)
    pcls = Image.open(next((a.split('=',1)[1] for a in sys.argv if a.startswith('--patchcls=')), patch_path)).convert('RGBA')
    base = (Image.open(pb).convert('RGBA') if pb else sheet).crop((64, 64, 96, 96))
    import itertools
    def diff(a, b):
        return sum(abs(x - y) for p, q in zip(a.getdata(), b.getdata()) for x, y in zip(p[:3], q[:3])) / (a.width * a.height)
    cand = []
    for ty in range(ps.height // T):
        for tx in range(ps.width // T):
            t = ps.crop((tx * T, ty * T, tx * T + T, ty * T + T))
            if t.getbbox() is None: continue
            cand.append((t, pcls.crop((tx * T, ty * T, tx * T + T, ty * T + T))))
    # corner = lower if that 10x10 corner matches the base floor closely
    CB = [(x0, y0, x0 + 6, y0 + 6) for (x0, y0) in ((0, 0), (26, 0), (0, 26), (26, 26))]
    score = [min(diff(tc.crop(bx), base.crop(bx)) for bx in CB) for t, tc in cand]
    up_tc = cand[max(range(len(cand)), key=lambda i: score[i])][1]
    for t, tc in cand:
        cs = ''
        for (x0, y0) in ((0, 0), (26, 0), (0, 26), (26, 26)):
            box = (x0, y0, x0 + 6, y0 + 6)
            dl = diff(tc.crop(box), base.crop(box)); du = diff(tc.crop(box), up_tc.crop(box))
            cs += 'l' if dl < du else 'u'
        PT.setdefault(cs, t)
    print('patch corners found', sorted(PT))
img = Image.new('RGBA', (COLS * T, ROWS * T), (0, 0, 0, 255))
floor_mask = Image.new('L', img.size, 0)
fd = ImageDraw.Draw(floor_mask)
for r in range(ROWS):
    for c in range(COLS):
        corners = vert(r, c) + vert(r, c + 1) + vert(r + 1, c) + vert(r + 1, c + 1)
        ctx = [vert(r - 1 + k, c - 1 + m) for k in range(4) for m in range(4)]
        best, bs = None, -10**9
        for tc, pat, im in tiles:
            s = sum(100 for a, b in zip(tc, corners) if a == b)
            for p in range(16):
                if pat[p] == 255: continue
                v = {'u': 1, 't': 2}.get(ctx[p], 0)
                s += 1 if pat[p] == v else -1
            if s > bs: bs, best = s, im
        sym = corners[0] == corners[1] and corners[2] == corners[3] and all(ctx[k * 4 + m] == ctx[k * 4 + 3 - m] for k in range(4) for m in range(2))
        if flip and sym and FR.random() < 0.5:
            best = best.transpose(Image.FLIP_LEFT_RIGHT)
        if flip and corners == 'uuuu' and all(v == 'u' for v in ctx) and FR.random() < 0.5:
            best = best.transpose(Image.FLIP_TOP_BOTTOM)
        img.paste(best, (c * T, r * T))
        if corners == 'llll' and patch_path:
            pc = ''.join('u' if P[rr][cc] else 'l' for rr, cc in ((r, c), (r, c + 1), (r + 1, c), (r + 1, c + 1)))
            if pc in PT: img.paste(PT[pc], (c * T, r * T))
        if corners == 'llll':
            fd.rectangle((c * T, r * T, c * T + T - 1, r * T + T - 1), 255)

char = Image.open('/mnt/project-files/anim-test/skill-q/idle_se.png').convert('RGBA')
cx, cy = 300, 250  # feet position

if polish:
    # wall-base shadow: darken floor rows right under a wall front face
    sh = Image.new('L', img.size, 0)
    sd = ImageDraw.Draw(sh)
    for r in range(ROWS):
        for c in range(COLS):
            if vert(r, c) == 't' or vert(r, c + 1) == 't':
                pass
    # floor pixels whose pixel above (within 10px) is non-floor get a stepped shadow
    fm = floor_mask.load()
    px = img.load()
    W, H = img.size
    for x in range(W):
        for y in range(H):
            if not fm[x, y]: continue
            d = next((k for k in range(1, 9) if y - k < 0 or not fm[x, y - k]), None)
            if d is None: continue
            f = 0.55 if d <= 3 else 0.72 if d <= 6 else 0.86
            r_, g, b, a = px[x, y]
            # shadow tinted toward navy, not grey
            px[x, y] = (int(r_ * f + 6 * (1 - f)), int(g * f + 6 * (1 - f)), int(b * f + 29 * (1 - f)), a)
    # props from the 3x3 sheet (cells of ~42px), placed on floor
    props = Image.open(next((a.split('=',1)[1] for a in sys.argv if a.startswith('--props=')), 'props.png')).convert('RGBA')
    cells = []
    for i in range(3):
        for j in range(3):
            cell = props.crop((j * 128 // 3, i * 128 // 3, (j + 1) * 128 // 3, (i + 1) * 128 // 3))
            bb = cell.getbbox()
            if bb: cells.append(cell.crop(bb))
    rng = random.Random(4)
    spots = [(70, 140), (560, 150), (130, 300), (470, 320), (220, 170), (420, 150), (600, 280),
             (90, 220), (380, 300), (520, 230), (250, 330), (180, 250)]
    order = [0, 1, 2, 3, 4, 5, 7, 1, 0, 4, 5, 3]
    for (x, y), k in zip(spots, order):
        p = cells[k]
        if rng.random() < 0.5: p = p.transpose(Image.FLIP_LEFT_RIGHT)
        x0, y0 = x - p.width // 2, y - p.height
        # small contact shadow under each prop
        s = Image.new('RGBA', (p.width, 6), (0, 0, 0, 0))
        ImageDraw.Draw(s).ellipse((1, 0, p.width - 2, 5), fill=(6, 6, 29, 110))
        img.alpha_composite(s, (x0, y - 4))
        img.alpha_composite(p, (x0, y0))
    if '--baseprops' in sys.argv:
        rng2 = random.Random(21)
        base_cells = [cells[0], cells[3], cells[8], cells[0], cells[3], cells[5]]
        x = 48
        while x < img.width - 40:
            y = next((yy for yy in range(40, img.height - 20) if fm[x, yy] and not fm[x, yy - 1]), None)
            if y is not None and y < 140:
                p = base_cells[rng2.randrange(len(base_cells))]
                if rng2.random() < 0.5: p = p.transpose(Image.FLIP_LEFT_RIGHT)
                yb = y + rng2.randint(2, 6)
                s2 = Image.new('RGBA', (p.width, 6), (0, 0, 0, 0))
                ImageDraw.Draw(s2).ellipse((1, 0, p.width - 2, 5), fill=(6, 6, 29, 110))
                img.alpha_composite(s2, (x - p.width // 2, yb - 4))
                img.alpha_composite(p, (x - p.width // 2, yb - p.height))
            x += rng2.randint(60, 120)
    # character drop shadow
    s = Image.new('RGBA', (30, 9), (0, 0, 0, 0))
    ImageDraw.Draw(s).ellipse((0, 0, 29, 8), fill=(6, 6, 29, 140))
    img.alpha_composite(s, (cx - 15, cy - 5))

bb = char.getbbox()
img.alpha_composite(char, (cx - (bb[0] + bb[2]) // 2, cy - bb[3]))
img.save(out_path)
img.resize((img.width * 2, img.height * 2), Image.NEAREST).save(out_path.replace('.png', '_x2.png'))
print('ok', img.size)
