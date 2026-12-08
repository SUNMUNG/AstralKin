"""1맵(별가루 숲) 타일: 나무 앞면 타일에서 잎과 줄기 사이에 낀 바닥색(청록) 띠를 잎 그늘 색으로 메운다 (SH 12/8).
띠 때문에 잎 뚜껑이 줄기 위에 떠 보였다 (특히 방 가운데 장애물). 앞면(transition) 타일 안에서, 위아래로 보라 픽셀에 끼인 청록 픽셀만 고친다.
    python Docs/Tiles/tools/m1_band.py Assets/Art/Tiles/Dungeon/StardustForest.png Assets/Art/Tiles/Dungeon/StardustForest.png
"""
import sys, colorsys
import numpy as np
from PIL import Image
p = sys.argv[1]; out = sys.argv[2]
im = np.array(Image.open(p).convert('RGBA')).astype(int)
H, W = im.shape[:2]
def teal(c):
    h, s, v = colorsys.rgb_to_hsv(*(c[:3] / 255))
    return 0.40 <= h <= 0.55 and s > 0.25 and c[3] > 127
def purple(c):
    h, s, v = colorsys.rgb_to_hsv(*(c[:3] / 255))
    return 0.60 <= h <= 0.88 and s > 0.15 and c[3] > 127
T = np.zeros((H, W), bool); P = np.zeros((H, W), bool)
for y in range(H):
    for x in range(W):
        T[y, x] = teal(im[y, x]); P[y, x] = purple(im[y, x])
import json
meta = json.load(open(p.replace('.png', '_Meta.json')))
face = np.zeros((H, W), bool)
for t in meta['tileset_data']['tiles']:
    c = t['corners']; b = t['bounding_box']
    if 'transition' in (c['NW'], c['NE'], c['SW'], c['SE']):
        face[b['y']:b['y'] + 32, b['x']:b['x'] + 32] = True
def score(y, x):
    ty = (y // 32) * 32
    up = sum(P[yy, x] for yy in range(max(ty, y - 6), y))
    dn = sum(P[yy, x] for yy in range(y + 1, min(ty + 32, y + 7)))
    return up, dn
band = np.zeros((H, W), bool)
loose = np.zeros((H, W), bool)
for y in range(H):
    for x in range(W):
        if not T[y, x] or not face[y, x]: continue
        up, dn = score(y, x)
        if up >= 2 and dn >= 2: band[y, x] = True
        if up >= 1 and dn >= 1: loose[y, x] = True
for _ in range(4):  # 띠 가장자리: 띠에 붙은 느슨한 후보만 더한다 (바닥의 점은 안 건드린다)
    g = band.copy()
    g[1:] |= band[:-1]; g[:-1] |= band[1:]; g[:, 1:] |= band[:, :-1]; g[:, :-1] |= band[:, 1:]
    band |= g & loose
res = im.copy()
# 잎 아래 그늘 색: 앞면 타일의 보라 중 두 번째로 어두운 단계 (가장 어두운 것은 외곽선급)
cols = sorted({tuple(im[y, x, :3]) for y in range(H) for x in range(W) if face[y, x] and P[y, x]}, key=lambda c: sum(c))
shade = np.array(cols[min(2, len(cols) - 1)] + (255,))
res[band] = shade
print('band px', band.sum())
Image.fromarray(res.astype(np.uint8)).save(out)
