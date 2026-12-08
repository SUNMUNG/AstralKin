"""맵 꾸미기 그림을 바닥에 녹이는 굽기 도구 (SH 12/8, PixelLab 0회).

사용자 피드백 "오브젝트가 너무 크고 혼자 노는 느낌" (12/7)에 맞춰 목업(프로젝트 파일 real-play/blend/blend.py v2)과
같은 규칙으로 그림 파일을 바꾼다. 원본은 git 기록에 남아 있다. 같은 파일에 두 번 돌리지 않는다 (또 줄어든다).

  큰 장식물  (Dressing/{맵}_Landmark_*) : 0.78배까지 줄이되 키 66·너비 56 아래로는 안 줄임 (장애물 64px), 자기 색 8개
  중간 소품  (Dressing/{맵}_MidProp_*)  : 0.8배, 자기 색 6개
  바닥 무늬  (Dressing/{맵}_Decal_*)    : 크기 그대로, 자기 색 3개, 외곽선 없음 (바닥에 납작하게 깔리는 것)
  작은 소품  ({맵}_Decor_*, 이름 붙은 소품): 크기 그대로, 자기 색 3개
공통: 모든 픽셀을 그 맵 타일+무늬 바닥 색 중 가장 가까운 색으로 바꾸되, 그림에만 있는 색 몇 개(위 개수, 0.9배 어둡게)는 남긴다.
      바깥 1px 외곽선은 그 맵 바닥 타일의 가장 어두운 색으로 다시 그린다. 반투명 픽셀은 없앤다.
벽 장식(Wall_*)은 벽의 일부라서 건드리지 않는다.

    python Docs/Tiles/tools/prop_blend.py            # 6맵 전부
    python Docs/Tiles/tools/prop_blend.py StardustForest
"""
import glob
import json
import os
import sys

import numpy as np
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
TILES = os.path.join(REPO, 'Assets/Art/Tiles/Dungeon')
PROPS = os.path.join(REPO, 'Assets/Art/Props/Dungeon')
MAPS = ['StardustForest', 'MoonFarSide', 'NebulaSea', 'RingDebris', 'DyingStar', 'BlackHole']


def L(p):
    return Image.open(p).convert('RGBA')


def tile_palette(th):
    a = np.array(L(f'{TILES}/{th}.png'))
    p = np.array(L(f'{TILES}/{th}_Patch.png'))
    return np.unique(np.concatenate([a[a[..., 3] > 127][:, :3], p[p[..., 3] > 127][:, :3]]), axis=0).astype(int)


def floor_dark(th):
    """바닥 타일(꼭짓점 넷 다 lower)의 가장 어두운 색."""
    sh = L(f'{TILES}/{th}.png')
    m = json.load(open(f'{TILES}/{th}_Meta.json'))
    for t in m['tileset_data']['tiles']:
        c = t['corners']
        if c['NW'] == c['NE'] == c['SW'] == c['SE'] == 'lower':
            b = t['bounding_box']
            px = np.array(sh.crop((b['x'], b['y'], b['x'] + 32, b['y'] + 32)))[..., :3].reshape(-1, 3).astype(int)
            c = tuple(int(v) for v in px[px.sum(1).argmin()])
            return c if sum(c) > 12 else (6, 6, 29)  # 순수 검정이면 아트 규칙의 남색-검정으로
    raise RuntimeError(th + ': 바닥 타일이 없다')


def shrink(spr, f):
    if f >= 0.999:
        return spr
    bb = spr.getbbox()
    s = spr.crop(bb)
    w, h = max(1, round(s.width * f)), max(1, round(s.height * f))
    col = s.resize((w, h), Image.BOX)
    al = s.split()[3].resize((w, h), Image.BOX).point(lambda v: 255 if v > 110 else 0)
    col.putalpha(al)
    return col


def own_accents(s, pal, n):
    """그 그림에만 있는 색 중 많이 쓴 n개 (바닥 색과 먼 것만), 조금 어둡게."""
    a = np.array(s).astype(int)
    px = a[a[..., 3] > 127][:, :3]
    if len(px) == 0 or n <= 0:
        return []
    q = (px // 12) * 12 + 6
    u, cnt = np.unique(q, axis=0, return_counts=True)
    d = (((u[:, None, :] - pal[None]) ** 2).sum(-1)).min(1)
    far, fc = u[d > 30 ** 2], cnt[d > 30 ** 2]
    pick = far[np.argsort(-fc)][:n]
    return [tuple(int(v * 0.9) for v in c) for c in pick]


def lock(spr, pal, accents):
    P = np.concatenate([pal, np.array(accents, int).reshape(-1, 3)]) if accents else pal
    a = np.array(spr).astype(int)
    op = a[..., 3] > 127
    rgb = a[op][:, :3]
    w = np.array([0.30, 0.59, 0.11]) * 3
    d = (((rgb[:, None, :] - P[None]) ** 2) * w).sum(-1)
    a[op, :3] = P[d.argmin(1)]
    a[..., 3] = np.where(op, 255, 0)
    return Image.fromarray(a.astype(np.uint8))


def outline(spr, col):
    a = np.array(spr)
    op = a[..., 3] > 127
    pad = np.pad(op, 1)
    edge = op & ~(pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
    a[edge, :3] = col[:3]
    return Image.fromarray(a)


def bake(path, pal, dark, f, n_acc, line=True):
    s = L(path)
    if s.getbbox() is None:
        return None
    before = s.getbbox()
    s = shrink(s, f) if f < 0.999 else s
    s = lock(s, pal, own_accents(s, pal, n_acc))
    if line:
        s = outline(s, dark)
    s.save(path)
    return before, s.size


def landmark_scale(path):
    bb = L(path).getbbox()
    w, h = bb[2] - bb[0], bb[3] - bb[1]
    # 장애물(64x64)보다 그림이 많이 작으면 안 보이는 벽이 생긴다: 키 66, 너비 56 아래로는 줄이지 않는다
    return min(1.0, max(66.0 / h, 56.0 / w, 0.78))


def run(th):
    pal = tile_palette(th)
    dark = floor_dark(th)
    jobs = []
    for p in sorted(glob.glob(f'{PROPS}/Dressing/{th}_Landmark_*.png')):
        jobs.append((p, landmark_scale(p), 8, True))
    for p in sorted(glob.glob(f'{PROPS}/Dressing/{th}_MidProp_*.png')):
        jobs.append((p, 0.8, 6, True))
    for p in sorted(glob.glob(f'{PROPS}/Dressing/{th}_Decal_*.png')):
        jobs.append((p, 1.0, 3, False))
    for p in sorted(glob.glob(f'{PROPS}/{th}_*.png')):
        jobs.append((p, 1.0, 3, True))
    for p, f, n, line in jobs:
        r = bake(p, pal, dark, f, n, line)
        print(f'{th:15s} {os.path.basename(p):32s} x{f:.2f} -> {r[1] if r else "빈 그림"}')


if __name__ == '__main__':
    for th in (sys.argv[1:] or MAPS):
        run(th)
