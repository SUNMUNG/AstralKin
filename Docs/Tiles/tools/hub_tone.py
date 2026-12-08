# Exact per-colour tone remap for hub tiles. The shared earth colours (taken from the island sheet's all-ground tile)
# get one transform in every sheet so seams stay invisible; path cobbles stay a bit brighter; plaza purple is desaturated.
# usage: tone_tiles.py rawdir outdir
import sys, colorsys, json
from PIL import Image
raw,out=sys.argv[1],sys.argv[2]
meta=json.load(open(out+'/Hub_Island_Meta.json'))
isl=Image.open(raw+'/island.png').convert('RGBA')
earth=set()
for t in meta['tileset_data']['tiles']:
    c=t['corners']
    if all(c[k]=='upper' for k in ('NW','NE','SW','SE')):
        b=t['bounding_box']
        for p in isl.crop((b['x'],b['y'],b['x']+b['width'],b['y']+b['height'])).getdata(): earth.add(p[:3])
def hsv(r,g,b):
    h,s,v=colorsys.rgb_to_hsv(r/255,g/255,b/255); return h*360,s,v
def rgb(h,s,v):
    r,g,b=colorsys.hsv_to_rgb(h/360,s,v); return round(r*255),round(g*255),round(b*255)
def f(c, sheet):
    h,s,v=hsv(*c)
    warm=(h<=60 or h>=330) and s>0.12
    if c in earth:
        if warm and v>0.15: return rgb(h,s*0.9,v*0.56)
        return c
    if sheet=='path' and warm and v>0.15:
        return rgb(h,s*0.85,v*0.70)           # cobbles: lighter than earth, darker than characters
    if sheet=='plaza':
        if 225<=h<=290 and s>0.2: return rgb(h,s*0.7,v*0.95)
        if warm and s>=0.6: return c            # gold inlay keeps its glow
        if warm and v>0.15: return rgb(h,s*0.9,v*0.56)
    if sheet=='moss':
        if warm and v>0.15: return rgb(h,s*0.9,v*0.56)
        if 60<h<200: return rgb(h,s,v*0.9)
    if sheet=='island' and warm and v>0.15: return rgb(h,s*0.9,v*0.56)
    return c
for sheet,name in (('island','Hub_Island'),('path','Hub_Path'),('plaza','Hub_Plaza'),('moss','Hub_Moss')):
    im=Image.open(f'{raw}/{sheet}.png').convert('RGBA'); px=im.load(); cache={}
    for y in range(im.height):
        for x in range(im.width):
            r,g,b,a=px[x,y]
            if a==0: continue
            k=(r,g,b)
            if k not in cache: cache[k]=f(k,sheet)
            px[x,y]=cache[k]+(a,)
    im.save(f'{out}/{name}.png')
print('earth colours',len(earth))
