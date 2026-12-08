# Quantize all hub tile sheets to one shared palette (default 48 colours); per-colour mapping keeps shared terrain identical.
import sys
from PIL import Image
d=sys.argv[1]; n=int(sys.argv[2]) if len(sys.argv)>2 else 48
names=['Hub_Island','Hub_Path','Hub_Plaza','Hub_Moss']
ims=[Image.open(f'{d}/{x}.png').convert('RGBA') for x in names]
W=sum(i.width for i in ims); H=max(i.height for i in ims)
big=Image.new('RGB',(W,H)); x=0
cols=[]
for i in ims:
    for p in i.getdata():
        if p[3]>0: cols.append(p[:3])
strip=Image.new('RGB',(len(cols),1)); strip.putdata(cols)
q=strip.quantize(colors=n,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE)
pal=q.getpalette()[:n*3]; P=[tuple(pal[k*3:k*3+3]) for k in range(n)]
cache={}
def near(c):
    if c not in cache: cache[c]=min(P,key=lambda p:(p[0]-c[0])**2*2+(p[1]-c[1])**2*4+(p[2]-c[2])**2*3)
    return cache[c]
for nm,i in zip(names,ims):
    px=i.load()
    for y in range(i.height):
        for x2 in range(i.width):
            r,g,b,a=px[x2,y]
            if a: px[x2,y]=near((r,g,b))+(255,)
    i.save(f'{d}/{nm}.png')
open(f'{d}/hub_tiles_palette.hex','w').write('\n'.join('%02x%02x%02x'%p for p in P)+'\n')
print(len(set(cache.values())),'colours used')
