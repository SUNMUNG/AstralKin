"""아이콘·UI 그림을 아트 가이드 숫자 기준에 맞추는 도구 (2026-12-08, 모양은 그대로).

사용법: python Docs/ArtStyle/tools/fix_icon_ui.py <원본.png> <결과.png> <최대 색 수> <바깥 외곽선 1/0> [어둡게 곱, 기본 1.0]
- 반투명 픽셀은 0/255로, 색은 k-means로 줄인 뒤 두 팔레트(85색) 중 가까운 색으로 바꾼다 (Lab 거리).
- 초록 계열은 팔레트에 없어서 청록-남색 쪽으로 돌린 뒤 바꾼다.
- 순수 검정에 가까운 색은 남색-검정 #06061d로. 바깥 외곽선 1이면 그림 둘레에 #06061d 1px을 두른다.
- 환경 변수 NOSNAP=1: UI 부품처럼 팔레트 규칙이 없는 것은 색 수만 줄이고 원래 색을 지킨다.
12/8 사용: 아이콘 icon 20색 (R24·Q·E·R은 외곽선 1), UI 30색 NOSNAP (Inv_Button 0.82, Orbit_Core 0.78, RingInner 0.8 어둡게).
"""
import sys, os, numpy as np
from PIL import Image
ROOT=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..'))
def hexes(f): return [l.strip().lstrip('#') for l in open(f) if l.strip()]
PAL=np.array([[int(c[i:i+2],16) for i in (0,2,4)] for c in hexes(ROOT+'/Docs/ArtStyle/starchild_64_palette.hex')+hexes(ROOT+'/Docs/ArtStyle/astralkin_core41_palette.hex')],float)
OUT=np.array([6,6,29],float)
def lab(rgb):
    c=rgb/255.0; c=np.where(c>0.04045,((c+0.055)/1.055)**2.4,c/12.92)
    M=np.array([[0.4124,0.3576,0.1805],[0.2126,0.7152,0.0722],[0.0193,0.1192,0.9505]])
    xyz=c@M.T/np.array([0.9505,1,1.089]); f=np.where(xyz>0.008856,np.cbrt(xyz),7.787*xyz+16/116)
    return np.stack([116*f[...,1]-16,500*(f[...,0]-f[...,1]),200*(f[...,1]-f[...,2])],-1)
PL=lab(PAL)
def lum(c): c=c/255; return 0.2126*c[...,0]+0.7152*c[...,1]+0.0722*c[...,2]
def kmeans(x,k,it=25):
    rng=np.random.default_rng(0); u=np.unique(x,axis=0)
    if len(u)<=k: return u, np.array([np.argmin(((u-p)**2).sum(1)) for p in x])
    c=u[rng.choice(len(u),k,replace=False)]
    for _ in range(it):
        a=((x[:,None]-c[None])**2).sum(-1).argmin(1)
        for j in range(k):
            if (a==j).any(): c[j]=x[a==j].mean(0)
    return c,a
def fix(src,dst,maxc,outline,darken=1.0):
    im=np.array(Image.open(src).convert('RGBA')); a=im[...,3]
    m=a>=128; im[...,3]=np.where(m,255,0)
    px=im[m][:,:3].astype(float)*darken
    import colorsys
    def shift(c):
        h,sat,v=colorsys.rgb_to_hsv(*(c/255))
        if 50/360<h<175/360 and sat>0.12: h=(195+(h*360-110)*0.3)/360
        return np.array(colorsys.hsv_to_rgb(h,sat,v))*255
    if not os.environ.get('NOSNAP'): px=np.array([shift(c) for c in px])
    C,asg=kmeans(lab(px),maxc)
    # map each cluster to nearest palette colour (Lab)
    W=np.array([float(os.environ.get("LW","1")),1,1]); idx=(((C[:,None]-PL[None])*W)**2).sum(-1).argmin(1)
    new=PAL[idx][asg]
    if os.environ.get('NOSNAP'):
        Cr,ar=kmeans(px,maxc); new=np.round(Cr[ar])
    blk=lum(im[m][:,:3].astype(float))<0.04
    new[blk]=OUT
    out=im.copy(); out[m,:3]=new.astype(np.uint8)
    if outline:
        H,W=m.shape; pad=np.pad(m,1)
        nb=pad[:-2,1:-1]|pad[2:,1:-1]|pad[1:-1,:-2]|pad[1:-1,2:]
        ring=nb&~m
        out[ring]=[6,6,29,255]
    Image.fromarray(out).save(dst)
if __name__=='__main__':
    fix(sys.argv[1],sys.argv[2],int(sys.argv[3]),sys.argv[4]=='1',float(sys.argv[5]) if len(sys.argv)>5 else 1.0)
