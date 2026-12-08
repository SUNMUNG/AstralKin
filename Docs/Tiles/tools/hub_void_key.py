"""거점 섬 타일(Hub_Island.png)의 우주(lower) 픽셀을 투명하게 만든다.
섬 바깥에 우주 배경 그림(Hub_Backdrop.png)이 비쳐 보이게 하기 위해서다.
- 우주 바탕색 4가지가 상하좌우로 이어진 덩어리 중 40픽셀 이상인 것만 투명
  (절벽 속에 섞인 같은 색 몇 픽셀은 남는다).
- 우주 속 작은 별점 2가지는 상하좌우 4칸 중 3칸 이상이 투명이면 투명.
한 번만 돌린다 (이미 투명하게 만든 파일에 다시 돌려도 결과는 같다).
사용: python Docs/Tiles/tools/hub_void_key.py Assets/Art/Tiles/Hub/Hub_Island.png
"""
import sys
from PIL import Image

VOID = {(22, 26, 51), (22, 26, 52), (22, 27, 51), (22, 27, 52)}
SPECK = {(36, 39, 51), (53, 50, 69)}


def key(im, min_area=40):
    """우주 바탕색끼리 이어진 덩어리 중 min_area픽셀 이상인 것만 투명.
    절벽 속에 우연히 섞인 같은 색 몇 픽셀은 남긴다."""
    im = im.convert('RGBA')
    px = im.load()
    W, H = im.size
    spaceish = lambda q: q[3] and q[:3] in VOID
    seen = set()
    for sy in range(H):
        for sx in range(W):
            if (sx, sy) in seen or not spaceish(px[sx, sy]):
                continue
            comp, stack = [], [(sx, sy)]
            seen.add((sx, sy))
            while stack:
                x, y = stack.pop()
                comp.append((x, y))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < W and 0 <= ny < H and (nx, ny) not in seen and spaceish(px[nx, ny]):
                        seen.add((nx, ny))
                        stack.append((nx, ny))
            if len(comp) >= min_area:
                for x, y in comp:
                    px[x, y] = (0, 0, 0, 0)
    # 우주 속 별점: 상하좌우 4칸 중 3칸 이상이 투명이면 투명
    for _ in range(2):
        for y in range(H):
            for x in range(W):
                q = px[x, y]
                if q[3] and q[:3] in SPECK:
                    n = sum(1 for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))
                            if 0 <= x + dx < W and 0 <= y + dy < H and px[x + dx, y + dy][3] == 0)
                    if n >= 3:
                        px[x, y] = (0, 0, 0, 0)
    return im


if __name__ == '__main__':
    path = sys.argv[1]
    out = key(Image.open(path))
    out.save(path)
    a = [p[3] for p in out.getdata()]
    print(path, 'transparent', sum(1 for v in a if v == 0), '/', len(a))
