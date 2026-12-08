# Hub night lighting mock: emulates MoodLit (in-shader luminance normals, N.L x1.35, cap, emissive keep) on the v4 hub.
# usage: light_mock.py repo outdir [preset]
import sys, json, numpy as np
from PIL import Image
repo,outd=sys.argv[1:3]; preset=sys.argv[3] if len(sys.argv)>3 else 'mood'
import os
GP=os.environ.get('GP', repo+'/Assets/Art/Tiles/Hub/Hub_GroundPaint.png'); SH=os.environ.get('SH','north'); OL=os.environ.get('OL')=='1'; TAG=os.environ.get('TAG','')
T=32; tiledir=repo+'/Assets/Art/Tiles/Hub'; propdir=repo+'/Assets/Art/Props/Hub'
P={'mood':dict(amb=(.46,.50,.74),cap=1.45,emLo=.78,emHi=.95,emS=.40,sh=.42,add=.075),
   'deep':dict(amb=(.36,.40,.64),cap=1.55,emLo=.78,emHi=.95,emS=.40,sh=.45,add=.09)}[preset]
# light table: file -> list of (colour, power, radius_units, height_units, (ox,oy) px in sprite or None=warm centroid)
WARM=(1.0,.72,.42); LAMP=(1.0,.78,.48)
LT={'Hub_Lamp':[(LAMP,1.3,4.4,1.2,None)],'Hub_LanternString':[(LAMP,.95,3.4,1.0,None)],
    'Hub_Campfire':[((1.0,.55,.25),2.0,5.6,.6,None)],'Hub_Fountain':[((.40,.80,1.0),1.0,4.2,.8,(37,39))],
    'Hub_Portal':[((.72,.42,1.0),1.4,5.8,1.0,(45,53))],'Hub_ShopStall':[(WARM,.85,3.4,1.0,None)],
    'Hub_House2':[(WARM,.85,2.8,.8,None)],'Hub_House4':[(WARM,.85,3.0,.8,None)],'Hub_MushroomHouse':[(WARM,.85,3.0,.8,None)],
    'Hub_Cottage':[(WARM,.6,2.6,.8,None)],'Hub_House3':[(WARM,.6,2.6,.8,None)],'Hub_Observatory':[((.6,.75,1.0),.7,3.6,1.0,None)],
    'Hub_StallFruit':[(WARM,.5,2.4,.9,None)],'Hub_StallCloth':[(WARM,.5,2.4,.9,None)],'Hub_Crystals':[((.55,.65,1.0),.55,2.2,.6,(18,20))],
    'Hub_Sapling':[((.45,.85,1.0),.4,1.8,.6,(16,26))],'Hub_StarTree':[((1.0,.85,.55),.35,2.2,.8,None)],'Hub_Mailbox':[]}
UNLIT=('Hub_NPC_',)
NOSHADOW={'Hub_Flowers','Hub_Bridge','Hub_Reeds','Hub_Boat'}
THIN={'Hub_Lamp':([-1],16),'Hub_Banner':([-1],12),'Hub_Mailbox':([-4],14),'Hub_Signpost':([0],14),'Hub_Sapling':([0],12),'Hub_LanternString':([-30,30],10),'Hub_Laundry':([-37,37],10),'Hub_NPC_Merchant':([0],20),'Hub_NPC_Sage':([0],20)}
FLAT={'Hub_Campfire','Hub_Fountain','Hub_Portal','Hub_Crystals'}
def base_outline(im):
    a=np.array(im).astype(int); h,w=a.shape[:2]; op=a[...,3]>0
    rows=np.nonzero(op.any(1))[0]; b=rows[-1]
    for x in range(w):
        for y in range(b,max(b-8,0),-1):
            if op[y,x] and (y+1>=h or not op[y+1,x]):
                c=a[y,x,:3]; 
                if c.sum()<150: a[y,x,:3]=(14,36,52)
    return Image.fromarray(a.astype(np.uint8))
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
if GP and os.path.exists(GP): canvas.alpha_composite(Image.open(GP).convert('RGBA'))
ground=np.array(canvas).astype(np.float32)[...,:3]/255
Hh,Ww=ground.shape[:2]
props=json.load(open(repo+'/Docs/Tiles/tools/hub_props.json'))
props.sort(key=lambda p:(0 if p.get('decal') else 1,-p['y']))
alb=ground.copy(); unlit=np.zeros((Hh,Ww),np.float32); shade=np.ones((Hh,Ww),np.float32); lights=[]
yy,xx=np.mgrid[0:Hh,0:Ww].astype(np.float32)
def paste(dst,src,al,px,py):
    h,w=src.shape[:2]; x0,y0=max(px,0),max(py,0); x1,y1=min(px+w,Ww),min(py+h,Hh)
    if x1<=x0 or y1<=y0: return None
    return (slice(y0,y1),slice(x0,x1)),(slice(y0-py,y1-py),slice(x0-px,x1-px))
for p in props:
    im=Image.open(propdir+'/'+p['file']+'.png').convert('RGBA')
    if p.get('rot'): im=im.rotate(p['rot'],expand=True)
    s=p.get('scale',1.0)
    if s!=1.0: im=im.resize((round(im.width*s),round(im.height*s)),Image.NEAREST)
    if p.get('flip'): im=im.transpose(Image.FLIP_LEFT_RIGHT)
    if OL and not p['file'].startswith('Hub_NPC'): im=base_outline(im)
    bb=im.getbbox(); px=int(p['x']*T-im.width/2); py=int((H-p['y'])*T-bb[3])
    a=np.array(im).astype(np.float32)/255
    if p['file'] in THIN:
        posts,tw=THIN[p['file']]; foot=py+bb[3]
        for x0 in posts:
            cx=px+a.shape[1]/2+(-x0 if p.get('flip') else x0); cy=foot+1.5-3.3
            d=((xx+.5-cx)/(tw/2))**2+((yy+.5-cy)/3.3)**2
            shade*=np.where(d<=1,1-.42*.62,1)
    elif not p.get('decal') and p['file'] not in NOSHADOW:
        h_,w_=a.shape[:2]; foot=py+bb[3]
        sq=np.array(Image.fromarray((a[...,3]*255).astype(np.uint8)).resize((w_+4,max(1,round(h_*.28))),Image.NEAREST)).astype(np.float32)/255
        if p.get('flip'): pass
        if SH=='north':
            sq=np.array(Image.fromarray((a[...,3]*255).astype(np.uint8)).resize((w_,max(1,round(h_*.38))),Image.NEAREST)).astype(np.float32)/255
            sy=round(foot - bb[3]*.38); sx=px+3
        else: sy=round(foot + h_*.07 - bb[3]*.28); sx=px-2
        rr=paste(alb,sq[...,None],None,sx,sy)
        if rr is not None:
            ds_,ss_=rr; shade[ds_]*=1-.55*sq[ss_]*.62
        ew=w_*(.42 if SH=='north' else .25); eh=(3.0 if SH=='north' else 3.6); cx=px+w_/2; cy=foot+(2 if SH=='north' else 1)-eh
        d=((xx+.5-cx)/ew)**2+((yy+.5-cy)/eh)**2
        shade*=np.where(d<=1,1-(.58 if SH=='north' else 60/255)*.62,1)
    r=paste(alb,a,None,px,py)
    if r is None: continue
    (ds,ss)=r; al=a[ss][...,3:4]
    # props cover shadows drawn before them only where opaque
    alb[ds]=alb[ds]*(1-al)+a[ss][...,:3]*al
    shade[ds]=shade[ds]*(1-al[...,0])+al[...,0]
    if p['file'].startswith(UNLIT): unlit[ds]=np.maximum(unlit[ds],(al[...,0]>.5).astype(np.float32))
    for col,pw,R,hz,off in LT.get(p['file'],[]):
        if off is None:
            V=a[...,:3].max(-1); mn=a[...,:3].min(-1); S=(V-mn)/(V+1e-6); d_=V-mn+1e-6; r_,g_,b_=a[...,0],a[...,1],a[...,2]
            Hu=np.where(V==r_,(g_-b_)/d_%6,np.where(V==g_,(b_-r_)/d_+2,(r_-g_)/d_+4))*60
            e=(a[...,3]>.5)&(V>.62)&(S>.35)&(Hu>=22)&(Hu<=58)
            if e.sum()<3: ys,xs=np.array([a.shape[0]*.55]),np.array([a.shape[1]/2])
            else: ys,xs=np.nonzero(e)
            ox,oy=xs.mean(),ys.mean()
        else: ox,oy=off
        if p.get('flip'): ox=a.shape[1]-1-ox
        foot=py+bb[3]; up=foot-(py+oy)
        if p['file'] in FLAT: gy=foot-up*.5; z=hz*T
        else: gy=foot-8; z=max(hz*T,up)
        lights.append((px+ox,gy,z,np.array(col)*pw,R*T,p['file']))
alb_shaded=alb*shade[...,None]
def lum(c): return c[...,0]*.299+c[...,1]*.587+c[...,2]*.114
def normals(l,st=3.0):
    p=np.pad(l,2,mode='edge'); c=lambda dy,dx:p[2+dy:2+dy+Hh,2+dx:2+dx+Ww]
    gx=(c(0,2)+c(0,1)-c(0,-1)-c(0,-2))/6*st; gy=(c(2,0)+c(1,0)-c(-1,0)-c(-2,0))/6*st
    n=np.stack([-gx,gy,np.ones_like(gx)],-1); return n/np.linalg.norm(n,axis=-1,keepdims=True)
N=normals(lum(alb))
L=np.zeros((Hh,Ww,3),np.float32)+np.array(P['amb'],np.float32); ADD=np.zeros((Hh,Ww,3),np.float32)
for lx,ly,lz,C,R,f in lights:
    x0,x1=int(max(lx-R,0)),int(min(lx+R+1,Ww)); y0,y1=int(max(ly-R,0)),int(min(ly+R+1,Hh))
    dx=lx-xx[y0:y1,x0:x1]; dy=-(ly-yy[y0:y1,x0:x1]); d=np.sqrt(dx*dx+dy*dy); t=np.clip(1-d/R,0,1); att=t*t*(3-2*t)
    Ld=np.stack([dx,dy,np.full_like(dx,lz)],-1); Ld/=np.linalg.norm(Ld,axis=-1,keepdims=True)
    L[y0:y1,x0:x1]+=C*(att*np.clip((N[y0:y1,x0:x1]*Ld).sum(-1),0,1)*1.35)[...,None]
    ADD[y0:y1,x0:x1]+=C*(att*att*P['add'])[...,None]
L=np.minimum(L,P['cap'])
V=alb.max(-1); S=(V-alb.min(-1))/(V+1e-6)
e=np.clip((V-P['emLo'])/(P['emHi']-P['emLo']),0,1); e=e*e*(3-2*e); q=np.clip((S-(P['emS']-.05))/.1,0,1); e*=q*q*(3-2*q)
L2=L*(1-e[...,None])+np.clip(L,1.0,1.1)*e[...,None]
L2=np.minimum(L2,np.maximum(1,.96/np.maximum(V,1e-3))[...,None])
out=alb_shaded*L2+ADD*(1-e[...,None])
out=out*(1-unlit[...,None])+alb*unlit[...,None]
out=np.clip(out,0,1)
sv=lambda a,n: Image.fromarray((a*255+.5).astype(np.uint8)).save(outd+'/'+n)
sv(out,f'hub_lit_{preset}{TAG}.png'); sv(alb,'hub_unlit.png')
half=Image.open(outd+f'/hub_lit_{preset}{TAG}.png').resize((Ww//2,Hh//2),Image.BOX); half.save(outd+f'/hub_lit_{preset}{TAG}_half.png')
print(preset,'lights',len(lights),'mean before %.3f after %.3f'%(alb.mean(),out.mean()))
