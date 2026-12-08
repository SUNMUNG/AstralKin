# v4 hub tiles: per-colour tone so shared terrains stay identical across sheets.
# old look kept for sandstone/earth/plaza via pixelwise maps (old raw sheet -> current final sheet); grass & water toned to night.
import sys,colorsys,os
from PIL import Image
R='/mnt/project-files/hub-redraw/tiles/raw/'; F=sys.argv[1]  # dir with current final Hub_Path.png, Hub_Plaza.png
out=sys.argv[2]; os.makedirs(out,exist_ok=True)
mp={}
for raw,fin in (('path.png','Hub_Path.png'),('plaza.png','Hub_Plaza.png'),('moss.png','Hub_Moss.png')):
    a=Image.open(R+raw).convert('RGB'); b=Image.open(F+'/'+fin).convert('RGB')
    for p,q in zip(a.getdata(),b.getdata()): mp.setdefault(p,q)
def tone(c):
    if c in mp: return mp[c]
    h,s,v=colorsys.rgb_to_hsv(*(x/255 for x in c)); hd=h*360
    if 150<=hd<=200: s2,v2=s*0.85,v*0.62      # grass teal
    elif 200<hd<=250: s2,v2=s*0.9,v*0.85      # water navy
    elif (hd<=60 or hd>=330): s2,v2=s*0.9,v*0.6  # stray warm (bank earth, reeds)
    else: s2,v2=s,v*0.8
    r,g,b=colorsys.hsv_to_rgb(h,s2,v2); return (round(r*255),round(g*255),round(b*255))
names={'gpath':'Hub_Path','gwater':'Hub_Water','gplaza':'Hub_Plaza','gdirt':'Hub_Dirt'}
hit=0;tot=0
for k,n in names.items():
    im=Image.open(f'/tmp/v4/raw/{k}.png').convert('RGBA'); px=im.load()
    for y in range(im.height):
        for x in range(im.width):
            r,g,b,a=px[x,y]; tot+=1; hit+=(r,g,b) in mp
            px[x,y]=tone((r,g,b))+(255,)
    im.save(f'{out}/{n}.png')
print('mapped by old look',round(hit/tot,2))
