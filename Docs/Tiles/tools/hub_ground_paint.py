# Hub ground paint overlay (12/9): tonal grass patches + small tufts + tiny flowers, drawn only on plain grass pixels,
# in the grass tile's own colours. Saved as one 1664x1024 sprite (PPU 32, pivot bottom-left) that HubVillageBuilder puts
# right above the ground tilemap. Re-run after changing Hub_Layout.txt or the hub tiles.
# usage: python Docs/Tiles/tools/hub_ground_paint.py <repo> [out.png]
import sys, json, random, numpy as np
from PIL import Image
repo=sys.argv[1]; outp=sys.argv[2] if len(sys.argv)>2 else repo+'/Assets/Art/Tiles/Hub/Hub_GroundPaint.png'
T=32; tiledir=repo+'/Assets/Art/Tiles/Hub'
def loadset(name):
    m=json.load(open(tiledir+'/'+name+'_Meta.json')); im=Image.open(tiledir+'/'+name+'.png').convert('RGBA')
    C=lambda s:'u' if s=='upper' else ('t' if s=='transition' else 'l'); L={}
    for t in m['tileset_data']['tiles']:
        c=t['corners']; b=t['bounding_box']; L[C(c['NW'])+C(c['NE'])+C(c['SW'])+C(c['SE'])]=im.crop((b['x'],b['y'],b['x']+32,b['y']+32))
    return L
pth=loadset('Hub_Path'); plz=loadset('Hub_Plaza'); wat=loadset('Hub_Water'); drt=loadset('Hub_Dirt')
lay=open(tiledir+'/Hub_Layout.txt').read().split(); H=len(lay)-1; W=len(lay[0])-1
def Ter(x,y):
    row=H-y
    return 'g' if row<0 or row>=len(lay) or x<0 or x>=len(lay[row]) else lay[row][x]
canvas=Image.new('RGBA',(W*T,H*T),(0,0,0,255)); grass=pth['uuuu']
for j in range(H):
    for i in range(W):
        cs=[Ter(i,j+1),Ter(i+1,j+1),Ter(i,j),Ter(i+1,j)]
        if any(c in 'wk' for c in cs): img=wat[''.join('l' if c in 'wk' else 'u' for c in cs)]
        elif 'q' in cs: img=plz[''.join('l' if c in 'qp' else 'u' for c in cs)]
        elif 'p' in cs: img=pth[''.join('l' if c=='p' else 'u' for c in cs)]
        elif 'd' in cs: img=drt[''.join('l' if c=='d' else 'u' for c in cs)]
        else: img=grass
        if all(c==cs[0] for c in cs) and ((i*73856093)^(j*19349663))%2==1: img=img.transpose(Image.FLIP_LEFT_RIGHT)
        canvas.alpha_composite(img,(i*T,(H-1-j)*T))
g=np.array(canvas.convert('RGB')).astype(int); H,W=g.shape[:2]
# grass = any teal pixel (all four tile sets use slightly different grass shades at their rims, exact colour matching left
# straight cuts at cell borders), then shrink 2px so the tiles' own shore/path rim stays untouched
r_,g_,b_=g[...,0],g[...,1],g[...,2]
teal=(g_>r_+18)&(b_>r_+18)&(g_+b_<260)&(b_-g_<=16)
def box(m,r):
    o=np.zeros_like(m,dtype=int)
    for dy in range(-r,r+1):
        for dx in range(-r,r+1): o+=np.roll(np.roll(m,dy,0),dx,1)
    return o
non=~teal
hard=non&(box(non,1)>=6)          # real path/water/dirt areas, not the tiles' tiny flower specks
near=box(hard,2)>0                # 2px around them
mask=teal&~near
rng=np.random.default_rng(7)
def noise(scale,seed):
    r=np.random.default_rng(seed); gh,gw=H//scale+3,W//scale+3; v=r.random((gh,gw))
    ys=np.arange(H)/scale; xs=np.arange(W)/scale; y0=ys.astype(int); x0=xs.astype(int); fy=(ys-y0)[:,None]; fx=(xs-x0)[None,:]
    fy=fy*fy*(3-2*fy); fx=fx*fx*(3-2*fx)
    a=v[y0][:,x0]; b=v[y0][:,x0+1]; c=v[y0+1][:,x0]; d=v[y0+1][:,x0+1]
    return a*(1-fx)*(1-fy)+b*fx*(1-fy)+c*(1-fx)*fy+d*fx*fy
n=noise(56,1)*.65+noise(19,2)*.35
out=np.zeros((H,W,4),np.uint8)
LIGHT=(28,81,80); LIGHT2=(33,90,86); DARK=(21,58,68); DARK2=(18,50,62)
def put(m,c):
    out[m,:3]=c; out[m,3]=255
put(mask&(n>.63),LIGHT); put(mask&(n<.31),DARK)
# tufts
HI=(40,100,94); MID=(21,58,68); LI=(28,81,80); DK=(17,48,63); FLOW=[(100,86,134),(124,102,78),(150,120,170)]
r=random.Random(3)
count=int(mask.sum()/260)
for _ in range(count):
    x=r.randrange(3,W-3); y=r.randrange(6,H-3)
    if not mask[y-4:y+2,x-2:x+3].all(): continue
    big=r.random()<.35; nb=r.randint(3,5) if big else r.randint(2,3)
    for k in range(nb):
        dx=k-(nb-1)/2; h=r.randint(2,4)+(1 if big else 0); lean=0 if abs(dx)<.6 else (1 if dx>0 else -1)
        for t in range(h):
            px=int(round(x+dx+lean*(t/h)*1.3)); py=y-t
            out[py,px,:3]=(HI if (t==h-1 and n[y,x]>.5) else LI) if t>0 else MID; out[py,px,3]=255
    for bx in (-1,0,1): out[y+1,x+bx,:3]=DK; out[y+1,x+bx,3]=255
for _ in range(count//6):
    x=r.randrange(3,W-3); y=r.randrange(3,H-3)
    if not mask[y-1:y+2,x-1:x+2].all(): continue
    c=FLOW[r.randrange(3)]; out[y,x,:3]=c; out[y,x,3]=255; out[y+1,x,:3]=DK; out[y+1,x,3]=255
Image.fromarray(out).save(outp); print('mask %.0f%%'%(mask.mean()*100),'tufts',count)
