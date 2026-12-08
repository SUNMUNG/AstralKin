# Generate the bigger hub layout (corner grid). '.' void, 'g' earth, 'p' sandstone path, 'q' star plaza.
import math, random, sys
W,H=52,32   # cells; corner grid is (W+1)x(H+1)
random.seed(7)
g=[['.']*(W+1) for _ in range(H+1)]  # g[y][x], y up
def setc(x,y,c):
    if 0<=x<=W and 0<=y<=H: g[y][x]=c
# island: superellipse with wobble
cx,cy=W/2,H/2+0.5
for y in range(H+1):
    for x in range(W+1):
        dx=(x-cx)/(W/2-2.2); dy=(y-cy)/(H/2-2.0)
        a=math.atan2(dy,dx)
        wob=0.06*math.sin(3*a+0.7)+0.05*math.sin(5*a+2.1)+0.04*math.sin(9*a)
        r=(abs(dx)**3+abs(dy)**3)**(1/3)
        if r<1.06+wob: setc(x,y,'g')
# opening: remove thin spurs
def opening():
    import copy
    land=[[g[y][x]!='.' for x in range(W+1)] for y in range(H+1)]
    def at(L,x,y): return 0<=x<=W and 0<=y<=H and L[y][x]
    er=[[land[y][x] and all(at(land,x+i,y+j) for i in (-1,0,1) for j in (-1,0,1)) for x in range(W+1)] for y in range(H+1)]
    di=[[any(at(er,x+i,y+j) for i in (-1,0,1) for j in (-1,0,1)) for x in range(W+1)] for y in range(H+1)]
    for y in range(H+1):
        for x in range(W+1):
            g[y][x]='g' if di[y][x] else '.'
opening()
# inlets / bays (void cut-ins)
def cut(x0,y0,x1,y1):
    for y in range(y0,y1+1):
        for x in range(x0,x1+1): setc(x,y,'.')
cut(17,0,21,4); cut(35,28,38,32); cut(0,9,4,11); cut(48,21,52,23)
opening()
def disk(x0,y0,r,c,sq=1.0):
    for y in range(H+1):
        for x in range(W+1):
            if ((x-x0)**2+((y-y0)/sq)**2)<=r*r: setc(x,y,c)
def line(x0,y0,x1,y1,w,c):
    n=int(max(abs(x1-x0),abs(y1-y0))*2)+1
    for i in range(n+1):
        t=i/n; x=x0+(x1-x0)*t; y=y0+(y1-y0)*t
        for oy in range(w):
            for ox in range(w):
                setc(int(round(x))+ox,int(round(y))+oy,c)
cut(50,0,52,32); cut(0,0,1,32); cut(0,0,52,1); cut(0,31,52,32)
opening()
P='p'
# main E-W street
line(6,14,41,14,3,P)
# north to observatory
line(25,15,25,25,2,P)
# NE market street
line(30,15,34,21,2,P); line(34,21,44,21,2,P)
# west residential: north and south branches
line(10,15,10,23,2,P); line(14,15,14,8,2,P); line(10,8,18,8,2,P)
# south garden path
line(25,15,25,6,2,P); line(25,6,32,6,2,P)
# portal plaza link
line(40,15,44,15,2,P)
# plazas last
disk(25.5,15.5,4.0,'q')          # central star plaza (fountain)
disk(44,15.5,3.2,'q')            # portal plaza
# moss lawn patches (only on plain earth, kept 1 vertex away from path/plaza)
def near_road(x,y):
    return any(0<=x+i<=W and 0<=y+j<=H and g[y+j][x+i] in 'pq' for i in (-1,0,1) for j in (-1,0,1))
def moss(x0,y0,rx,ry,seed):
    rnd=random.Random(seed)
    ph=[rnd.uniform(0,6.28) for _ in range(3)]
    for y in range(H+1):
        for x in range(W+1):
            dx=(x-x0)/rx; dy=(y-y0)/ry; a=math.atan2(dy,dx)
            wob=0.18*math.sin(3*a+ph[0])+0.12*math.sin(5*a+ph[1])
            if dx*dx+dy*dy<=(1+wob)**2 and g[y][x]=='g' and not near_road(x,y):
                # also keep away from island edge
                if all(0<=x+i<=W and 0<=y+j<=H and g[y+j][x+i]!='.' for i in (-1,0,1) for j in (-1,0,1)):
                    g[y][x]='m'
for i,(x0,y0,rx,ry) in enumerate([(6,25,3.5,2.5),(17,26,4,2.2),(36,27,3,1.8),(44,24,2.6,2),(5,12,2.2,3),(19,10,3,2.2),(31,10,3.2,2),(38,10,4,2.5),(46,9,2.4,2.4),(29,3.8,4,1.4),(13,4,2.5,1.4)]):
    moss(x0,y0,rx,ry,i+3)
out=[''.join(g[y][x] for x in range(W+1)) for y in range(H,-1,-1)]
open(sys.argv[1],'w').write('\n'.join(out)+'\n')
print('\n'.join(out))
