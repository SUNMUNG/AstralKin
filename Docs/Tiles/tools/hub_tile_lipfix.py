# Remove the light 1px "lip" line that PixelLab drew a few px inside the grass on transition tiles (it outlined every
# path/dirt/plaza cell with a cell-shaped light band). Light grass-line colours that sit 3+ px away from the non-grass
# area become the base grass colour; the rim right at the edge is kept. usage: hub_tile_lipfix.py <png> [out]
import sys, numpy as np
from PIL import Image
src=sys.argv[1]; out=sys.argv[2] if len(sys.argv)>2 else src
im=np.array(Image.open(src).convert('RGBA')); a=im[...,:3].astype(int)
BASE=(24,69,74); LIP=[(72,96,104),(56,84,86),(37,74,74),(26,72,73)]
r,g,b=a[...,0],a[...,1],a[...,2]
grass=(g>r+15)&(b-g<=16)&(g+b>90)
def box(m,rad):
    o=np.zeros(m.shape,int)
    for dy in range(-rad,rad+1):
        for dx in range(-rad,rad+1): o+=np.roll(np.roll(m,dy,0),dx,1)
    return o
non=~grass; hard=non&(box(non,1)>=6)
far=box(hard,2)==0
speck=(a==np.array((100,86,134))).all(-1)
far&=box(speck,1)==0   # keep the little flower crosses whole
# tiles are 32px cells: don't let the neighbour cell's pixels count
n=0
for c in LIP:
    m=(a==np.array(c)).all(-1)&far
    im[m,:3]=BASE; n+=m.sum()
Image.fromarray(im).save(out); print(src.split('/')[-1],'lip px',n)
