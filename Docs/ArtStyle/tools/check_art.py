"""AstralKin 아트 스타일 자동 점검 (Docs/ArtStyle/README.md의 '숫자로 보는 기준').

사용법:
    python Docs/ArtStyle/tools/check_art.py <종류> <PNG 파일이나 폴더> [...]
    종류: character | npc | mob | icon | tile | prop | ui | vfx  (npc는 64px 한 칸씩, NPC 옷 색 팔레트까지 근처로 친다)

예:
    python Docs/ArtStyle/tools/check_art.py icon Assets/Art/UI/Items
    python Docs/ArtStyle/tools/check_art.py tile new_tileset.png

필요한 것: Python 3, Pillow, numpy (pip install pillow numpy)
결과: 파일마다 측정값과 '주의' 항목을 찍는다. 주의가 하나도 없으면 통과(OK).
숫자만 보는 도구라 최종 판단은 기준 스프라이트와 나란히 놓고 눈으로 한다.
"""
import sys, os, glob
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
PAL_FILES = [os.path.join(HERE, '..', 'starchild_64_palette.hex'),     # 기준 캐릭터 44색
             os.path.join(HERE, '..', 'astralkin_core41_palette.hex')]  # 공용 41색
NPC_PAL = os.path.join(HERE, '..', 'npc_clothes_palette.hex')          # NPC 옷 색 6단계 (npc 종류만 더함)

# 종류별 기준. 값은 2026-12-02에 사용자가 좋다고 한 에셋을 재서 정했다.
RULES = {
    #             색 수 최대, 어두운 외곽선 최소 %, 팔레트 근처 최소 %, 평균 밝기 최대, 높이 범위(px)
    'character': dict(max_colors=72, min_dark_edge=60, min_near=85, max_lum=None, height=(50, 58)),
    'npc':       dict(max_colors=48, min_dark_edge=60, min_near=85, max_lum=None, height=(50, 58)),
    'mob':       dict(max_colors=40, min_dark_edge=75, min_near=85, max_lum=None, height=None),
    'icon':      dict(max_colors=24, min_dark_edge=50, min_near=85, max_lum=None, height=(22, 30)),
    'tile':      dict(max_colors=48, min_dark_edge=None, min_near=None, max_lum=0.24, height=None),
    'prop':      dict(max_colors=48, min_dark_edge=60, min_near=None, max_lum=0.40, height=None),
    'ui':        dict(max_colors=32, min_dark_edge=None, min_near=None, max_lum=0.30, height=None),
    'vfx':       dict(max_colors=24, min_dark_edge=None, min_near=95, max_lum=None, height=None),
}
NEAR = 16          # 두 팔레트(85색) 중 가장 가까운 색과의 RGB 거리가 이 안이면 '팔레트 근처'
DARK_EDGE_LUM = 0.10


def load_palette(kind=None):
    files = PAL_FILES + ([NPC_PAL] if kind == 'npc' else [])
    cols = [l.strip().lstrip('#') for f in files for l in open(f) if l.strip()]
    return np.array([[int(c[i:i + 2], 16) for i in (0, 2, 4)] for c in cols], dtype=float)


def lum(rgb):
    f = rgb / 255.0
    return 0.2126 * f[..., 0] + 0.7152 * f[..., 1] + 0.0722 * f[..., 2]


def check(path, kind, pal):
    r = RULES[kind]
    a = np.array(Image.open(path).convert('RGBA'))
    alpha = a[..., 3]
    m = alpha > 0
    warn = []
    if m.sum() == 0:
        return ['빈 그림'], {}
    semi = int(((alpha > 0) & (alpha < 255)).sum())
    if semi:
        warn.append(f'반투명 픽셀 {semi}개 (알파는 0 또는 255만)')
    px = a[m][:, :3].astype(float)
    ncol = len({tuple(p) for p in px.astype(int)})
    if r['max_colors'] and ncol > r['max_colors']:
        warn.append(f'색 수 {ncol} > {r["max_colors"]} (노이즈·그라데이션이 많음)')
    d = np.sqrt(((px[:, None, :] - pal[None]) ** 2).sum(-1)).min(1)
    near = 100.0 * (d <= NEAR).mean()
    if r['min_near'] and near < r['min_near']:
        warn.append(f'팔레트 근처 색 {near:.0f}% < {r["min_near"]}%')
    L = float(lum(px).mean())
    if r['max_lum'] and L > r['max_lum']:
        warn.append(f'평균 밝기 {L:.2f} > {r["max_lum"]} (캐릭터보다 눈에 띔)')
    pad = np.pad(m, 1)
    inner = pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:]
    edge = m & ~inner
    dark_edge = black_edge = 0.0
    if edge.sum() and not m.all():
        e = a[edge][:, :3].astype(float)
        dark_edge = 100.0 * (lum(e) < DARK_EDGE_LUM).mean()
        black_edge = 100.0 * (e.sum(1) == 0).mean()
        if r['min_dark_edge'] and dark_edge < r['min_dark_edge']:
            warn.append(f'어두운 외곽선 {dark_edge:.0f}% < {r["min_dark_edge"]}%')
        if black_edge > 70:
            warn.append(f'외곽선의 {black_edge:.0f}%가 순수 검정 #000000 (남색-검정 #06061d 계열로)')
    ys, xs = np.where(m)
    h, w = int(ys.max() - ys.min() + 1), int(xs.max() - xs.min() + 1)
    if r['height'] and not (r['height'][0] <= h <= r['height'][1]):
        warn.append(f'그림 높이 {h}px (기준 {r["height"][0]}~{r["height"][1]}px)')
    info = dict(size=f'{a.shape[1]}x{a.shape[0]}', h=h, w=w, colors=ncol, near=f'{near:.0f}%',
                lum=f'{L:.2f}', dark_edge=f'{dark_edge:.0f}%')
    return warn, info


def main():
    if len(sys.argv) < 3 or sys.argv[1] not in RULES:
        print(__doc__)
        sys.exit(1)
    kind = sys.argv[1]
    files = []
    for p in sys.argv[2:]:
        files += sorted(glob.glob(os.path.join(p, '**', '*.png'), recursive=True)) if os.path.isdir(p) else [p]
    pal = load_palette(kind)
    bad = 0
    try:
        sys.stdout.reconfigure(encoding='utf-8')
    except Exception:
        pass
    for f in files:
        warn, info = check(f, kind, pal)
        tag = 'OK ' if not warn else '주의'
        bad += bool(warn)
        print(f'[{tag}] {f}  ' + ' '.join(f'{k}={v}' for k, v in info.items()))
        for w in warn:
            print(f'       - {w}')
    print(f'\n{len(files)}개 중 주의 {bad}개')


if __name__ == '__main__':
    main()
