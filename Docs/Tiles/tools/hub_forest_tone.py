# 숲 타일셋 원본(PixelLab)을 마을 흙 색에 맞춘다: 흙 픽셀은 hub_earthmap.json(원본 흙 색 -> 최종 흙 색)으로 정확히 바꾸고,
# 나머지(숲·밑동)는 어둡게 한다(금빛 열매는 그대로). 그다음 hub_quant.py로 네 장을 48색 하나로 맞춘다.
# usage: python Docs/Tiles/tools/hub_forest_tone.py forest_raw.png Hub_Forest.png 0.72
import json,sys,colorsys
from PIL import Image
raw=Image.open(sys.argv[1]).convert('RGBA'); out=sys.argv[2]; dark=float(sys.argv[3])
mp={tuple(int(k[i:i+2],16) for i in (0,2,4)):tuple(int(v[i:i+2],16) for i in (0,2,4)) for k,v in json.load(open('Docs/Tiles/tools/hub_earthmap.json')).items()}
px=raw.load(); W,H=raw.size
for y in range(H):
    for x in range(W):
        c=px[x,y][:3]
        if c in mp: px[x,y]=mp[c]+(255,); continue
        h,s,v=colorsys.rgb_to_hsv(*(t/255 for t in c)); hd=h*360
        if (hd<=60 or hd>=330) and s>0.5 and v>0.6: continue      # gold fruit glow stays
        if (hd<=60 or hd>=330): f=0.6                               # trunks/roots: like earth tone
        else: f=dark
        r,g,b=colorsys.hsv_to_rgb(h,s*0.95,v*f); px[x,y]=(round(r*255),round(g*255),round(b*255),255)
raw.save(out)
