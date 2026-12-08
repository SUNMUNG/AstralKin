# 0-gen post process for hub props: quantize to <=N colours, darken outer edge to navy-black outline, tone down too-bright props.
# usage: post_props.py rawdir outdir
import sys, os, glob, colorsys
from PIL import Image
raw,out=sys.argv[1],sys.argv[2]; os.makedirs(out,exist_ok=True)
NAVY=(6,6,29)
DARKEN={'Hub_Flowers':0.62,'Hub_Crystals':0.78,'Hub_Fountain':0.9,'Hub_MushroomHouse':0.9,'Hub_Laundry':0.76,'Hub_Planter':0.82,'Hub_RoundTree':0.68,'Hub_StallCloth':0.9,'Hub_StallFruit':0.78,
        # 12/9 front-facing redraws (diamond-base fix): a bit bright next to the old set
        'Hub_Bench':0.8,'Hub_Cart':0.85,'Hub_NoticeBoard':0.85,'Hub_Crates':0.88,'Hub_GardenBed':0.9}
def lum(c): return (0.2126*c[0]+0.7152*c[1]+0.0722*c[2])/255
for f in sorted(glob.glob(raw+'/Hub_*.png')):
    name=os.path.basename(f)[:-4]
    if name.endswith('_v1'): continue
    im=Image.open(f).convert('RGBA')
    npc='NPC' in name
    if not npc:
        # quantize opaque colours to 44
        a=im.getchannel('A')
        rgb=im.convert('RGB').quantize(colors=44,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE).convert('RGB')
        im=Image.merge('RGBA',(*rgb.split(),a))
    px=im.load(); W,H=im.size
    k=DARKEN.get(name)
    if k:
        for y in range(H):
            for x in range(W):
                r,g,b,al=px[x,y]
                if al and lum((r,g,b))<(0.95 if name in ('Hub_Crystals','Hub_Flowers') else 0.7):   # keep the brightest glow pixels
                    h,s,v=colorsys.rgb_to_hsv(r/255,g/255,b/255); r2,g2,b2=colorsys.hsv_to_rgb(h,s,v*k)
                    px[x,y]=(round(r2*255),round(g2*255),round(b2*255),255)
    if not npc and name!='Hub_Flowers':
        edge=[]
        for y in range(H):
            for x in range(W):
                if px[x,y][3]==0: continue
                if any(not(0<=x+dx<W and 0<=y+dy<H) or px[x+dx,y+dy][3]==0 for dx,dy in ((1,0),(-1,0),(0,1),(0,-1))):
                    edge.append((x,y))
        for x,y in edge:
            r,g,b,al=px[x,y]
            if lum((r,g,b))>0.10:
                t=0.75
                px[x,y]=(round(r*(1-t)+NAVY[0]*t),round(g*(1-t)+NAVY[1]*t),round(b*(1-t)+NAVY[2]*t),255)
    if not npc:
        a=im.getchannel('A')
        rgb=im.convert('RGB').quantize(colors=46,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE).convert('RGB')
        im=Image.merge('RGBA',(*rgb.split(),a)); px=im.load()
    # trim to content with 2px margin, keep width/height multiples of 2
    bb=im.getbbox(); x0,y0,x1,y1=max(0,bb[0]-2),max(0,bb[1]-2),min(W,bb[2]+2),min(H,bb[3]+1)
    im=im.crop((x0,y0,x1,y1))
    im.save(f'{out}/{name}.png')
