# Hub layout v4 (lived-in village): corner grid 53x33, y up. g grass, p path, q plaza, d dirt yard, w water, k water under bridge.
import math,sys
W,H=52,32
G=[['g']*(W+1) for _ in range(H+1)]
def put(x,y,c):
    if 0<=x<=W and 0<=y<=H: G[y][x]=c
def rect(x0,y0,x1,y1,c):
    for y in range(y0,y1+1):
        for x in range(x0,x1+1): put(x,y,c)
def disc(cx,cy,r,c,ry=None):
    ry=ry or r
    for y in range(H+1):
        for x in range(W+1):
            if ((x-cx)/r)**2+((y-cy)/ry)**2<=1: put(x,y,c)
# lake (west) with wobbly shore
for y in range(H+1):
    for x in range(W+1):
        d=((x-5.5)/7.0)**2+((y-12.5)/6.2)**2 + 0.08*math.sin(x*1.3+y*0.7)
        if d<=1: put(x,y,'w')
# stream from the lake east along the south, leaving the map at the east edge
for x in range(10,W+1):
    yc=round(5+1.2*math.sin(x/5.0))
    put(x,yc,'w'); put(x,yc+1,'w')
# yards (dirt) behind houses
for (x0,y0,x1,y1) in [(14,26,21,28),(32,26,40,28),(14,1,24,3),(28,1,38,3)]:
    rect(x0,y0,x1,y1,'d')
# roads (2 corners wide)
rect(14,14,46,15,'p')        # east-west main street
rect(25,6,26,29,'p')         # north-south street
rect(10,20,41,21,'p')        # back street (north row)
rect(10,16,11,20,'p')        # west link down to the lakeside
rect(40,15,41,20,'p')        # east link
rect(19,3,32,4,'p')          # south lane (beyond stream)
# central market plaza + portal plaza + observatory plaza
disc(25.5,14.5,5.2,'q',4.6)
disc(45.5,14.5,2.8,'q',2.6)
disc(25.5,27.5,2.6,'q',2.0)
# bridge cells over the stream on the north-south street
for y in range(H+1):
    for x in (25,26):
        if G[y][x]=='w': G[y][x]='k'
# keep plaza/roads off the lake
out=[''.join(G[y]) for y in range(H,-1,-1)]
open(sys.argv[1],'w').write('\n'.join(out)+'\n')
print('\n'.join(out))
