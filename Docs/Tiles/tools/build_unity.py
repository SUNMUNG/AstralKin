"""Write the v2 dungeon tiles, patch tiles, props and theme data into the Unity repo.
usage: python3 build_unity.py <repo>"""
import json, os, re, sys, uuid, random, shutil
from PIL import Image

REPO = sys.argv[1]
HERE = os.path.dirname(os.path.abspath(__file__))
T = 32
TILES = os.path.join(REPO, 'Assets/Art/Tiles/Dungeon')
PROPS = os.path.join(REPO, 'Assets/Art/Props/Dungeon')
THEMES = os.path.join(REPO, 'Assets/Data/Dungeons')
MAPS = [
    # key, theme, tile sheet, patch (toned), patch raw (for corner detection), raw base sheet, props, tileset id, patch id
    ('m1', 'StardustForest', 'new_sheet_dark.png', 'patch.png', 'patch_raw.png', 'new_sheet.png', 'props.png', '90247ef9-46a3-4da2-b0e7-c8c43d6ce7ef', '3082013b-ae0d-4e6e-b6f2-d6fcc51197bd'),
    ('m2', 'MoonFarSide', 'sheet_m2_t.png', 'patch_m2.png', 'patchraw_m2.png', 'sheet_m2.png', 'props_m2.png', '889752c2-7f0b-49ae-aa15-f58658cea7cd', 'cbb94686-4181-4cc2-87d5-39a854fd0b76'),
    ('m3', 'NebulaSea', 'sheet_m3_t.png', 'patch_m3.png', 'patchraw_m3.png', 'sheet_m3.png', 'props_m3.png', 'bfd513cf-7b26-40d0-bc9e-7ac27f24225e', '8cf75335-ad64-4e53-94fc-a7feaeb0044d'),
    ('m4', 'RingDebris', 'sheet_m4_t.png', 'patch_m4.png', 'patchraw_m4.png', 'sheet_m4.png', 'props_m4.png', '2aa2e144-bd48-4229-b402-d37e598d60fe', '9cb4eb7c-8357-486e-b477-87c44d8feadf'),
    ('m5', 'DyingStar', 'sheet_m5_t.png', 'patch_m5.png', 'patchraw_m5.png', 'sheet_m5.png', 'props_m5.png', 'd4e444b9-4585-43fb-87f9-6caae8d74dbe', '0f53291c-bb6c-4658-a0f3-4f22af3630b7'),
    ('bh', 'BlackHole', 'sheet_bh_t.png', 'patch_bh.png', 'patchraw_bh.png', 'sheet_bh.png', 'props_bh.png', '42929de0-974d-4bc5-95a6-46850bb68e89', 'ec856aa3-3d59-4325-b217-19e43b204854'),
]
rng = random.Random(20261206)
def guid(): return uuid.UUID(int=rng.getrandbits(128)).hex
def iid(): return rng.randint(-2**31, 2**31 - 1)

def src(name):
    for d in (HERE, os.path.join(HERE, 'maps')):
        p = os.path.join(d, name)
        if os.path.exists(p): return p
    raise FileNotFoundError(name)

SHEET_META = open(os.path.join(TILES, 'StardustForest.png.meta')).read()
TILE_ASSET = open(os.path.join(TILES, 'Tiles/StardustForest_00.asset')).read()
TILE_META = open(os.path.join(TILES, 'Tiles/StardustForest_00.asset.meta')).read()
PROP_META = open(os.path.join(PROPS, 'StardustForest_Fern.png.meta')).read()

def sprite_entry(name, x, y, sid, iid_):
    return f"""    - serializedVersion: 2
      name: {name}
      rect:
        serializedVersion: 2
        x: {x}
        y: {y}
        width: 32
        height: 32
      alignment: 0
      pivot: {{x: 0.5, y: 0.5}}
      border: {{x: 0, y: 0, z: 0, w: 0}}
      customData:
      outline: []
      physicsShape: []
      tessellationDetail: 0
      bones: []
      spriteID: {sid}
      internalID: {iid_}
      vertices: []
      indices:
      edges: []
      weights: []
"""

def sheet_meta(g, sprites):
    m = re.sub(r'^guid: \w+', 'guid: ' + g, SHEET_META, flags=re.M)
    m = re.sub(r'  internalIDToNameTable:\n(  - first:\n.*\n.*\n)*', '  internalIDToNameTable: []\n', m)
    start = m.index('    sprites:\n') + len('    sprites:\n')
    end = m.index('    outline: []\n    customData: \n    physicsShape: []\n    bones: []\n    spriteID:', start)
    m = m[:start] + ''.join(sprite_entry(n, x, y, guid(), i) for n, x, y, i in sprites) + m[end:]
    a = m.index('    nameFileIdTable:\n') + len('    nameFileIdTable:\n')
    b = a
    lines = m[a:].split('\n')
    k = 0
    while k < len(lines) and lines[k].startswith('      '): k += 1
    b = a + sum(len(l) + 1 for l in lines[:k])
    m = m[:a] + ''.join(f'      {n}: {i}\n' for n, x, y, i in sprites) + m[b:]
    return m

def diff(a, b):
    return sum(abs(x - y) for p, q in zip(a.get_flattened_data(), b.get_flattened_data()) for x, y in zip(p[:3], q[:3])) / (a.width * a.height)

def patch_corners(raw, base_sheet):
    base = base_sheet.crop((64, 64, 96, 96))
    cells = [(tx, ty, raw.crop((tx * T, ty * T, tx * T + T, ty * T + T))) for ty in range(4) for tx in range(4)]
    CB = [(x0, y0, x0 + 6, y0 + 6) for (x0, y0) in ((0, 0), (26, 0), (0, 26), (26, 26))]
    score = [min(diff(c.crop(bx), base.crop(bx)) for bx in CB) for _, _, c in cells]
    up = cells[max(range(len(cells)), key=lambda i: score[i])][2]
    out = {}
    for tx, ty, c in cells:
        cs = ''.join('l' if diff(c.crop(bx), base.crop(bx)) < diff(c.crop(bx), up.crop(bx)) else 'u' for bx in CB)
        out.setdefault(cs, (tx, ty))
    return out

def write_tile_asset(path_noext, name, sprite_iid, sheet_guid):
    a = TILE_ASSET.replace('m_Name: StardustForest_00', 'm_Name: ' + name)
    a = re.sub(r'm_Sprite: \{fileID: -?\d+, guid: \w+, type: 3\}', f'm_Sprite: {{fileID: {sprite_iid}, guid: {sheet_guid}, type: 3}}', a)
    open(path_noext + '.asset', 'w').write(a)
    g = guid()
    open(path_noext + '.asset.meta', 'w').write(re.sub(r'^guid: \w+', 'guid: ' + g, TILE_META, flags=re.M))
    return g

def prop_meta(g):
    m = re.sub(r'^guid: \w+', 'guid: ' + g, PROP_META, flags=re.M)
    m = re.sub(r'  internalIDToNameTable:\n(  - first:\n.*\n.*\n)*', '  internalIDToNameTable: []\n', m)
    m = re.sub(r'  alignment: \d+\n  spritePivot: \{[^}]*\}', '  alignment: 7\n  spritePivot: {x: 0.5, y: 0}', m)
    start = m.index('    sprites:\n')
    end = m.index('    outline: []\n    customData: \n    physicsShape: []\n    bones: []\n    spriteID:', start)
    m = m[:start] + '    sprites: []\n' + m[end:]
    m = re.sub(r'    nameFileIdTable:\n(      .*\n)*', '    nameFileIdTable: {}\n', m)
    return m

report = {}
for key, theme, sheet, patch, patchraw, basesheet, props, tsid, pid in MAPS:
    # 1) main tile sheet: same 25-tile layout as before, so existing slices/tiles keep working
    Image.open(src(sheet)).convert('RGBA').save(os.path.join(TILES, theme + '.png'))
    mj = os.path.join(TILES, theme + '_Meta.json')
    d = json.load(open(mj))
    d['id'] = tsid
    d['name'] = 'v2 (SH 12/6) ' + theme
    d['note'] = 'v2 2026-12-06: regenerated with a concept image painted from the 64px star child as style_image (no palette forcing), then toned by tone.py. Layout identical to v1.'
    json.dump(d, open(mj, 'w'), ensure_ascii=False)

    # 2) patch sheet (16 flat Wang tiles: base floor l / patch u)
    pimg = Image.open(src(patch)).convert('RGBA')
    ppath = os.path.join(TILES, theme + '_Patch.png')
    pimg.save(ppath)
    corners = patch_corners(Image.open(src(patchraw)).convert('RGBA'), Image.open(src(basesheet)).convert('RGBA'))
    pguid = guid()
    sprites, entries = [], []
    for n, (cs, (tx, ty)) in enumerate(sorted(corners.items())):
        if cs == 'llll': continue
        name = f'{theme}_Patch_{len(sprites):02d}'
        i = iid()
        sprites.append((name, tx * T, 128 - (ty + 1) * T, i))
        g = write_tile_asset(os.path.join(TILES, 'Tiles', name), name, i, pguid)
        entries.append((cs, g))
    open(ppath + '.meta', 'w').write(sheet_meta(pguid, sprites))

    # 3) props: 9 single sprites cut from the 3x3 sheet, pivot at bottom centre
    pr = Image.open(src(props)).convert('RGBA')
    prop_guids = []
    for k in range(9):
        cx, cy = k % 3, k // 3
        cell = pr.crop((cx * 128 // 3, cy * 128 // 3, (cx + 1) * 128 // 3, (cy + 1) * 128 // 3))
        bb = cell.getbbox()
        if not bb: continue
        cell = cell.crop(bb)
        name = f'{theme}_Decor_{k + 1:02d}'
        cell.save(os.path.join(PROPS, name + '.png'))
        g = guid()
        open(os.path.join(PROPS, name + '.png.meta'), 'w').write(prop_meta(g))
        prop_guids.append(g)

    # 4) theme asset: new decor list + patch tiles + finishing settings
    tp = os.path.join(THEMES, f'Theme_{theme}.asset')
    t = open(tp).read()
    t = re.sub(r'  decor:\n(  - \{.*\}\n)*', '  decor:\n' + ''.join(f'  - {{fileID: 21300000, guid: {g}, type: 3}}\n' for g in prop_guids), t)
    t = re.sub(r'  decorPerScreen: [\d.]+\n', '  decorPerScreen: 8\n', t)
    t = re.sub(r'  patchTiles:.*', '', t, flags=re.S)
    t = t.rstrip('\n') + '\n  patchTiles:\n' + ''.join(f'  - corners: {cs}\n    tile: {{fileID: 11400000, guid: {g}, type: 2}}\n' for cs, g in entries)
    t += '  patchesPerScreen: 5\n  mirrorTiles: 1\n  wallShadow: 0.45\n'
    open(tp, 'w').write(t)
    report[theme] = dict(patch_tiles=len(entries), props=len(prop_guids))
print(json.dumps(report, ensure_ascii=False))
