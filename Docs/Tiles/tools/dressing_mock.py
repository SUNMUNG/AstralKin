import sys, glob, random
sys.argv=['x']; sys.path.insert(0,'/home/user/tq/obst')
import obst
from PIL import Image, ImageDraw, ImageFilter
REPO='/home/user/astralkin'
TH='StardustForest'
tiny=[Image.open(f).convert('RGBA') for f in sorted(glob.glob(f'{REPO}/Assets/Art/Props/Dungeon/{TH}_Decor_0*.png'))]
L=lambda n,k: Image.open(f'{n}_{k:02d}.png').convert('RGBA')
char=Image.open('/mnt/project-files/anim-test/skill-q/idle_se.png').convert('RGBA')
def base(prefab, drop=None):
    orig=obst.room
    def r(p):
        w,h,obs=orig(p)
        return w,h,[o for i,o in enumerate(obs) if i not in (drop or [])]
    obst.room=r
    img=obst.render(prefab,TH,False,4,box=False)
    obst.room=orig
    return img
H=416
def at(img,spr,x,y,shadow=True,flip=False):
    """x,y = room px of sprite feet (bottom center)"""
    if flip: spr=spr.transpose(Image.FLIP_LEFT_RIGHT)
    ix=int(x+16-spr.width/2); iy=int(H-(y+16)-spr.height)
    if shadow:
        sh=Image.new('RGBA',img.size,(0,0,0,0)); d=ImageDraw.Draw(sh)
        rw=spr.width*0.42; d.ellipse((x+16-rw,H-(y+16)-4,x+16+rw,H-(y+16)+3),fill=(6,6,29,110))
        img.alpha_composite(sh)
    img.alpha_composite(spr,(ix,iy))
def glow(img,x,y,r,col,a=60):
    g=Image.new('RGBA',img.size,(0,0,0,0)); d=ImageDraw.Draw(g)
    for k in range(r,0,-2):
        al=int(a*(1-k/r)**1.6)
        d.ellipse((x+16-k,H-(y+16)-k*0.6,x+16+k,H-(y+16)+k*0.6),fill=col+(al,))
    # additive-ish: screen blend
    from PIL import ImageChops
    rgb=Image.alpha_composite(Image.new('RGBA',img.size,(0,0,0,255)),g).convert('RGB')
    out=ImageChops.screen(img.convert('RGB'),rgb).convert('RGBA'); img.paste(out)
def decal(img,spr,x,y,alpha=0.85):
    s=spr.copy(); a=s.split()[3].point(lambda v:int(v*alpha)); s.putalpha(a)
    img.alpha_composite(s,(int(x+16-s.width/2),int(H-(y+16)-s.height/2)))
def tinyprops(img,seed,n,avoid):
    R=random.Random(seed); k=0; tries=0
    while k<n and tries<500:
        tries+=1; x=R.randint(48,592); y=R.randint(48,280)
        if any(a<=x<=b and c<=y<=d for a,b,c,d in avoid): continue
        at(img,R.choice(tiny),x,y,shadow=False,flip=R.random()<.5); k+=1
