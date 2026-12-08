# Preview renderer for the hub (mirrors HubVillageBuilder v3: forest clearing). usage: render_hub2.py tiledir layout.txt props.json propdir out.png [hero.png]
import sys, json
from PIL import Image
tiledir,layoutf,propsf,propdir,out=sys.argv[1:6]
hero=sys.argv[6] if len(sys.argv)>6 else None
T=32
def loadset(name):
    m=json.load(open(tiledir+'/'+name+'_Meta.json'))
    im=Image.open(tiledir+'/'+name+'.png').convert('RGBA')
    L=[]
    C=lambda s:'u' if s=='upper' else ('t' if s=='transition' else 'l')
    for t in m['tileset_data']['tiles']:
        c=t['corners']; b=t['bounding_box']; p=t.get('pattern_4x4')
        pat=[p['row_%d'%r] for r in range(4)] if p and p.get('row_0') and len(p['row_0'])==4 else None
        L.append(dict(c=C(c['NW'])+C(c['NE'])+C(c['SW'])+C(c['SE']),img=im.crop((b['x'],b['y'],b['x']+b['width'],b['y']+b['height'])),pat=pat))
    return L
isl=loadset('Hub_Forest'); pth=loadset('Hub_Path'); plz=loadset('Hub_Plaza'); mos=loadset('Hub_Moss')
lay=open(layoutf).read().splitlines()
H=len(lay)-1; W=len(lay[0])-1
def Ter(x,y):
    row=H-y
    if row<0 or row>=len(lay) or x<0 or x>=len(lay[row]): return '.'
    return lay[row][x]
def Isl(x,y):
    # 숲(upper) = 레이아웃의 '.', 숲 바로 아래 땅 꼭짓점 = 숲 앞면(transition), 나머지 땅 = lower
    if Ter(x,y)=='.': return 'u'
    return 't' if Ter(x,y+1)=='.' else 'l'
def choose(S,c,ctx):
    best=None;bs=-10**9
    for t in S:
        s=sum(100 for k in range(4) if t['c'][k]==c[k])
        if t['pat'] and ctx:
            for r in range(4):
                for k in range(4):
                    p=t['pat'][r][k]
                    if p==255: continue
                    v=1 if ctx[r*4+k]=='u' else (2 if ctx[r*4+k]=='t' else 0)
                    s+=1 if p==v else -1
        if s>bs: bs=s;best=t
    return best
canvas=Image.new('RGBA',(W*T,H*T),(6,7,44,255))
grass=[t for t in isl if t['c']=='llll'][0]['img']
for j in range(H):
    for i in range(W):
        c=Isl(i,j+1)+Isl(i+1,j+1)+Isl(i,j)+Isl(i+1,j)
        corners=[Ter(i,j+1),Ter(i+1,j+1),Ter(i,j),Ter(i+1,j)]
        if c!='llll':
            ctx=[Isl(i-1+k,j+2-r) for r in range(4) for k in range(4)]
            img=choose(isl,c,ctx)['img']
        elif 'q' in corners:
            pc=''.join('l' if t in 'qp' else 'u' for t in corners)
            img=choose(plz,pc,None)['img']
        elif 'p' not in corners and 'm' in corners:
            pc=''.join('l' if t=='m' else 'u' for t in corners)
            img=choose(mos,pc,None)['img']
        else:
            pc=''.join('l' if t=='p' else 'u' for t in corners)
            img=grass if pc=='uuuu' else choose(pth,pc,None)['img']
        full = (c=='llll') and (all(t==corners[0] for t in corners))
        if full and ((i*73856093) ^ (j*19349663)) % 2 == 1:
            img=img.transpose(Image.FLIP_LEFT_RIGHT)
        canvas.alpha_composite(img,(i*T,(H-1-j)*T))
props=json.load(open(propsf)) if propsf!='-' else []
items=[]
for p in props:
    items.append((p['y'],p))

items.sort(key=lambda a:(0 if a[1] and a[1].get('decal') else 1, -a[0]))
for y,p in items:
    if p is None: continue
    im=Image.open(propdir+'/'+p['file']+'.png').convert('RGBA')
    s=p.get('scale',1.0)
    if s!=1.0: im=im.resize((round(im.width*s),round(im.height*s)),Image.NEAREST)
    if p.get('flip'): im=im.transpose(Image.FLIP_LEFT_RIGHT)
    bb=im.getbbox()
    px=int(p['x']*T-im.width/2); py=int((H-p['y'])*T-bb[3])
    canvas.alpha_composite(im,(px,py))
canvas.save(out)
