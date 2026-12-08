"""진화 형태 이펙트 색 미리보기 (FxRecolor.cs와 같은 계산).

python recolor_preview.py <이펙트 폴더> <출력.png>
  예: python recolor_preview.py Assets/Art/Effects/StarChild /tmp/fx_recolor.png
RAMPS는 Assets/Data/Player/StarChild_T2B/T3B1/T3B2_Form_TEMP.asset의 effectRamp와 같은 값이다. 한쪽을 바꾸면 다른 쪽도 맞춘다.
"""
import colorsys
import os
import sys

from PIL import Image

RAMPS = {
    '1단 별의 아이 (그대로)': None,
    '2단 샛별 검사 (남색)': [0x11103e, 0x1f2263, 0x2c3588, 0x3b4aa8, 0x4f63c4, 0x6f86dc, 0xa3b4f0],
    '3단 행성 기사 (보라)': [0x1e0f40, 0x3a1f69, 0x503780, 0x6b4da0, 0x8c64c2, 0xa17dd2, 0xc9a8ee],
    '3단 은하 기사 (자두·연보라)': [0x2e0f33, 0x4f1d55, 0x74307a, 0x96489c, 0xb468b8, 0xcf8fd8, 0xe9c4f2],
}
MIN_SAT, HUE_MIN, HUE_MAX, LUM_LO, LUM_HI = 0.15, 150, 320, 0.15, 0.85


def map_color(c, ramp):
    r, g, b, a = c
    if a == 0 or ramp is None:
        return c
    h, s, _ = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    if s < MIN_SAT or h * 360 < HUE_MIN or h * 360 > HUE_MAX:
        return c
    lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255
    t = min(1.0, max(0.0, (lum - LUM_LO) / (LUM_HI - LUM_LO)))
    o = ramp[int(t * (len(ramp) - 1) + 0.5)]
    return ((o >> 16) & 255, (o >> 8) & 255, o & 255, a)


def recolor(im, ramp):
    im = im.convert('RGBA')
    if ramp is None:
        return im
    px = im.load()
    cache = {}
    for y in range(im.height):
        for x in range(im.width):
            c = px[x, y]
            if c[3]:
                px[x, y] = cache.setdefault(c, map_color(c, ramp))
    return im


# (시트, 칸 너비, 칸 높이, 몇 번째 칸)
CELLS = [('fx_qwave_a0', 120, 120, 3), ('fx_rwave_a22', 96, 96, 3), ('fx_raura_front', 68, 103, 5),
         ('fx_rcast_front', 116, 131, 7), ('fx_eheal_front', 73, 91, 6), ('fx_sl_se', 176, 160, 4),
         ('fx_hit', 104, 97, 3), ('fx_rhit', 56, 51, 3), ('fx_charge', 86, 85, 6)]


def main(src, out):
    cw, rh = 180, 150
    sheet = Image.new('RGBA', (cw * len(CELLS), rh * len(RAMPS)), (20, 18, 38, 255))
    for row, ramp in enumerate(RAMPS.values()):
        for col, (name, fw, fh, i) in enumerate(CELLS):
            im = Image.open(os.path.join(src, name + '.png')).convert('RGBA')
            cols = im.width // fw
            cell = im.crop((i % cols * fw, i // cols * fh, i % cols * fw + fw, i // cols * fh + fh))
            cell = recolor(cell, ramp)
            k = max(1, int(min(cw / fw, (rh - 6) / fh, 2)))
            cell = cell.resize((fw * k, fh * k), Image.NEAREST)
            sheet.alpha_composite(cell, (col * cw + (cw - cell.width) // 2, row * rh + (rh - cell.height) // 2))
    sheet.save(out)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
