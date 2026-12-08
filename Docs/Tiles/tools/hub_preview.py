# Preview renderer for hub v4 (mirrors HubVillageBuilder v4). usage: preview_v4.py tiledir layout.txt props.json propdir out.png
import sys, json
from PIL import Image
tiledir,layoutf,propsf,propdir,out=sys.argv[1:6]
T=32
def loadset(name):
    m=json.load(open(tiledir+'/'+name+'_Meta.json')); im=Image.open(tiledir+'/'+name+'.png').convert('RGBA')
    C=lambda s:'u' if s=='upper' else ('t' if s=='transition' else 'l'); L={}
    for t in m['tileset_data']['tiles']:
        c=t['corners']; b=t['bounding_box']
        L[C(c['NW'])+C(c['NE'])+C(c['SW'])+C(c['SE'])]=im.crop((b['x'],b['y'],b['x']+32,b['y']+32))
    return L
pth=loadset('Hub_Path'); plz=loadset('Hub_Plaza'); wat=loadset('Hub_Water'); drt=loadset('Hub_Dirt')
lay=open(layoutf).read().split(); H=len(lay)-1; W=len(lay[0])-1
def Ter(x,y):
    row=H-y
    if row<0 or row>=len(lay) or x<0 or x>=len(lay[row]): return 'g'
    return lay[row][x]
canvas=Image.new('RGBA',(W*T,H*T),(0,0,0,255)); grass=pth['uuuu']; blocked=[]
for j in range(H):
    for i in range(W):
        cs=[Ter(i,j+1),Ter(i+1,j+1),Ter(i,j),Ter(i+1,j)]
        if any(c in 'wk' for c in cs):
            img=wat[''.join('l' if c in 'wk' else 'u' for c in cs)]
            if sum(c=='w' for c in cs)>=2: blocked.append((i,j))
        elif 'q' in cs: img=plz[''.join('l' if c in 'qp' else 'u' for c in cs)]
        elif 'p' in cs: img=pth[''.join('l' if c=='p' else 'u' for c in cs)]
        elif 'd' in cs: img=drt[''.join('l' if c=='d' else 'u' for c in cs)]
        else: img=grass
        if all(c==cs[0] for c in cs) and ((i*73856093)^(j*19349663))%2==1: img=img.transpose(Image.FLIP_LEFT_RIGHT)
        canvas.alpha_composite(img,(i*T,(H-1-j)*T))
props=json.load(open(propsf))
props.sort(key=lambda p:(0 if p.get('decal') else 1,-p['y']))
for p in props:
    im=Image.open(propdir+'/'+p['file']+'.png').convert('RGBA')
    if p.get('rot'): im=im.rotate(p['rot'],expand=True)
    s=p.get('scale',1.0)
    if s!=1.0: im=im.resize((round(im.width*s),round(im.height*s)),Image.NEAREST)
    if p.get('flip'): im=im.transpose(Image.FLIP_LEFT_RIGHT)
    bb=im.getbbox(); px=int(p['x']*T-im.width/2); py=int((H-p['y'])*T-bb[3])
    canvas.alpha_composite(im,(px,py))
canvas.save(out)
print('blocked water cells',len(blocked))
