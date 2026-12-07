// v2 basic attack, per direction panel. node mock4.js DIR out.raw
const dec=require('./pngdec.js'),fs=require('fs');const [,,DIR,out]=process.argv;
const clean=f=>{const o=Buffer.from(f.px);for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3])continue;let n=0;for(let dy=-1;dy<=1;dy++)for(let dx=-1;dx<=1;dx++){if(!dx&&!dy)continue;const X=x+dx,Y=y+dy;if(X<0||Y<0||X>=f.W||Y>=f.H)continue;if(f.px[(Y*f.W+X)*4+3])n++;}if(!n)o[k+3]=0;}f.px=o;return f;};
const ld=(d,n)=>Array.from({length:n},(_,i)=>clean(dec(`${d}/${i}.png`)));
// step: [clip, frame, phase, extra]
const CFG={
 SE:{aim:[0.82,0.57],clips:{a:'ex4/h1',b:'ex4/h2',t:'h3c_out/sword'},
  FIST:{a:{1:[56,42],3:[22,41],4:[23,41],5:[23,44]},b:{1:[17,43],2:[13,40],3:[15,40],5:[52,40],6:[48,43]}},
  ARC:{1:{a0:-15,a1:185,fs:['a',1],fe:['a',3],hitQ:0.22},2:{a0:185,a1:-15,fs:['b',3],fe:['b',5]}},
  h1:[['a',1,'ready'],['a',1,'swingA'],['a',1,'stopA'],['a',3,'swingB'],['a',4,'follow'],['a',5,'rec'],['a',5,'rec2']],
  h2:[['b',1,'ready2'],['b',3,'ready'],['b',5,'swing'],['b',5,'stop'],['b',6,'follow'],['b',7,'rec']],beat:['b',8]},
 S:{dum:[3,40],aim:[0,1],clips:{a:'ex4/S_h1',b:'ex4/S_h2',t:'md3_out/h3_S/sw'},
  FIST:{a:{1:[47,43],4:[18,44]},b:{1:[16,43],4:[51,43]}},
  ARC:{1:{a0:-10,a1:190,fs:['a',1],fe:['a',4]},2:{a0:190,a1:-10,fs:['b',1],fe:['b',4]}},
  h1:[['a',1,'ready'],['a',1,'ready'],['a',4,'swing'],['a',4,'stop'],['a',5,'follow'],['a',6,'rec'],['a',7,'rec2']],
  h2:[['b',1,'ready2'],['b',2,'ready'],['b',4,'swing'],['b',4,'stop'],['b',5,'follow'],['b',6,'rec']],beat:['b',7]},
 E:{aim:[1,0],clips:{a:'ex4/E_h1b',b:'ex4/E_h2',t:'md3_out/h3_E/sw'},
  FIST:{a:{0:[34,52],4:[52,42]},b:{0:[30,50],4:[47,37]}},
  ARC:{1:{a0:-125,a1:25,fs:['a',0],fe:['a',4]},2:{a0:95,a1:-45,fs:['b',0],fe:['b',4]}},
  h1:[['a',0,'ready'],['a',0,'ready'],['a',4,'swing'],['a',4,'stop'],['a',5,'follow'],['a',6,'rec'],['a',7,'rec2']],
  h2:[['b',0,'ready2'],['b',0,'ready'],['b',4,'swing'],['b',4,'stop'],['b',5,'follow'],['b',6,'rec']],beat:['b',8]},
 NE:{dum:[30,-22],aim:[0.82,-0.57],clips:{a:'ex4/NE_h2',b:'ex4/NE_h1',t:'md3_out/h3_NE/sw'},
  FIST:{a:{0:[51,49],3:[25,42],6:[23,43]},b:{6:[53,44]}},
  ARC:{1:{a0:35,a1:-150,fs:['a',0],fe:['a',3]},2:{a0:-150,a1:35,fs:['a',6],fe:['b',6]}},
  h1:[['a',0,'ready'],['a',0,'ready'],['a',3,'swing'],['a',3,'stop'],['a',4,'follow'],['a',5,'rec'],['a',6,'rec2']],
  h2:[['a',6,'ready2'],['a',6,'ready'],['b',6,'swing'],['b',6,'stop'],['b',7,'follow'],['b',8,'rec']],beat:['b',8]},
 N:{dum:[3,-46],aim:[0,-1],clips:{a:'ex4/N_h1',b:'ex4/N_h2',t:'md3_out/h3_N/sw'},
  FIST:{a:{1:[58,45],5:[15,44]},b:{1:[13,40],4:[57,40]}},
  ARC:{1:{a0:10,a1:-190,fs:['a',1],fe:['a',5]},2:{a0:-190,a1:10,fs:['b',1],fe:['b',4]}},
  h1:[['a',1,'ready'],['a',1,'ready'],['a',5,'swing'],['a',5,'stop'],['a',6,'follow'],['a',7,'rec'],['a',8,'rec2']],
  h2:[['b',1,'ready2'],['b',2,'ready'],['b',4,'swing'],['b',4,'stop'],['b',5,'follow'],['b',6,'rec']],beat:['b',7]}};
const G=CFG[DIR];const B={a:ld(G.clips.a,9),b:ld(G.clips.b,9),t:ld(G.clips.t,11)};
const C={W:'f6fdfd',L:'c0c1db',B:'92cbf6',Cy:'92e8fa',D:'7073c7',V:'a094c7',G:'f2d768',O:'f0be55',bg:'264969',ol:'06061d',d2:'494d8a',d3:'5c67ad'};
const hx=s=>[parseInt(s.slice(0,2),16),parseInt(s.slice(2,4),16),parseInt(s.slice(4,6),16)];
const anc=f=>{let x0=999,x1=-1,y1=-1;for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++)if(f.px[(y*f.W+x)*4+3]){x0=Math.min(x0,x);x1=Math.max(x1,x);y1=Math.max(y1,y);}return{cx:Math.round((x0+x1)/2),fy:y1};};
const AN={a:anc(B.a[0]),b:anc(B.b[0]),t:anc(B.t[0])};const rad=d=>d*Math.PI/180;const L=24;const ARC=G.ARC;
// timeline (identical tick count for every direction)
const T=[];const P=(n,o)=>{for(let i=0;i<n;i++)T.push({...o,sub:i});};
P(6,{c:'a',f:G.h1[0][1],ph:'idle0'});P(2,{c:'a',f:G.h1[0][1],ph:'summon'});
G.h1.forEach(([c,f,ph],i)=>P(1,{c,f,ph,arc:1,hit:(ph==='swing'||ph==='swingA')?1:0}));
G.h2.forEach(([c,f,ph])=>P(1,{c,f,ph,arc:2,hit:ph==='swing'?2:0}));
P(3,{c:G.beat[0],f:G.beat[1],ph:'beat'});
for(const f of [1,2,3,4])P(1,{c:'t',f,ph:'charge'});P(4,{c:'t',f:5,ph:'link',hit:3});P(1,{c:'t',f:6,ph:'burst',b:1});P(1,{c:'t',f:7,ph:'burst',b:2});P(1,{c:'t',f:8,ph:'burst',b:3});P(1,{c:'t',f:9});P(3,{c:'t',f:10});P(2,{c:'t',f:10,ph:'scatter'});P(6,{c:'t',f:0,ph:'idle'});
// idle0 uses frame 0 of clip a
T.forEach(s=>{if(s.ph==='idle0'){s.f=0;}});
const W=176,H=176,[ux,uy]=G.aim;const FX=Math.round(88-ux*30),FY=Math.round(112-uy*(uy<0?26:38));const N=T.length;
const buf=Buffer.alloc(12+W*H*4*N);buf.writeInt32LE(W,0);buf.writeInt32LE(H,4);buf.writeInt32LE(N,8);
let tipRel=[0,0];{const f=B.t[5],a=AN.t;let best=-1e9;for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3]||f.px[k]<0xf0||f.px[k+1]<0xf0||f.px[k+2]<0xf0)continue;const d=(x-a.cx)*ux+(y-a.fy)*uy;if(d>best){best=d;tipRel=[x-a.cx,y-a.fy];}}}
const DUM=G.dum?{x:FX+G.dum[0],y:FY+G.dum[1]}:{x:Math.round(FX+tipRel[0]+ux*8),y:Math.round(FY+tipRel[1]+uy*8+15)};
let slide=0,stars=[],lastTip=null;
const fistW=(c,f,bx,by)=>{const a=AN[c];const p=G.FIST[c][f];if(!p)throw new Error(`no fist ${DIR} ${c}${f}`);return[bx-a.cx+p[0],by-a.fy+p[1]];};
for(let t=0;t<N;t++){const s=T[t];const v=buf.subarray(12+t*W*H*4,12+(t+1)*W*H*4);
 const shake=(s.ph==='link'&&s.sub<2)?(s.sub===0?1:-1):0;
 const set=(x,y,c)=>{x=Math.round(x)+shake;y=Math.round(y);if(x<0||y<0||x>=W||y>=H)return;const o=(y*W+x)*4;const q=hx(C[c]||c);v[o]=q[0];v[o+1]=q[1];v[o+2]=q[2];v[o+3]=255;};
 const plus=(x,y,r,c,c2)=>{set(x,y,c);for(let i=1;i<=r;i++){set(x+i,y,c2||c);set(x-i,y,c2||c);set(x,y+i,c2||c);set(x,y-i,c2||c);}};
 const line=(x0,y0,x1,y1,c,every)=>{const n=Math.max(1,Math.round(Math.max(Math.abs(x1-x0),Math.abs(y1-y0))));for(let i=0;i<=n;i++){if(every&&i%every)continue;set(x0+(x1-x0)*i/n,y0+(y1-y0)*i/n,c);}};
 for(let i=0;i<W*H;i++){const q=hx(C.bg);v[i*4]=q[0];v[i*4+1]=q[1];v[i*4+2]=q[2];v[i*4+3]=255;}
 if(s.sub===0&&s.hit)slide+=s.hit===3?4:2;
 const bx=FX+ux*slide,by=FY+uy*slide;const fr=B[s.c][s.f],an=AN[s.c];const x0=Math.round(bx-an.cx),y0=Math.round(by-an.fy);
 const flashNow=s.hit&&s.sub===0;const dx=DUM.x,dy=DUM.y;
 const drawDummy=()=>{const f=flashNow;const fill=f?'W':'d3',hi=f?'W':'D',post=f?'L':'d2';
  for(let y=-8;y<=0;y++)for(let x=-1;x<=1;x++)set(dx+x,dy+y,x===0?post:'ol');
  for(let y=-24;y<=-8;y++)for(let x=-8;x<=8;x++){const e=(x*x)/64+((y+16)*(y+16))/72;if(e>1.12)continue;set(dx+x,dy+y,e>0.82?'ol':((x<-2&&y<-17)?hi:fill));}
  for(let y=-34;y<=-24;y++)for(let x=-5;x<=5;x++){const e=x*x+(y+29)*(y+29);if(e>26)continue;set(dx+x,dy+y,e>17?'ol':(x<-1&&y<-30?hi:fill));}
  for(let x=-12;x<=-9;x++)set(dx+x,dy-17,f?'W':'d2');for(let x=9;x<=12;x++)set(dx+x,dy-17,f?'W':'d2');};
 if(s.hit&&s.hit<3&&s.sub===0)stars.push({rx:s.hit===1?-9:8,ry:s.hit===1?-25:-12,born:t});
 const back=[],front=[];const put=(d,fn)=>(Math.sin(rad(d))<-0.1?back:front).push(fn);
 if(s.arc){const A=ARC[s.arc];const F0=fistW(A.fs[0],A.fs[1],bx,by),F1=fistW(A.fe[0],A.fe[1],bx,by);const hq=A.hitQ||1;
  const th=q=>A.a0+(A.a1-A.a0)*q;const fq=q=>[F0[0]+(F1[0]-F0[0])*q,F0[1]+(F1[1]-F0[1])*q];
  const tipQ=q=>{const f=fq(q),d=th(q);return[f[0]+L*Math.cos(rad(d)),f[1]+L*0.5*Math.sin(rad(d))];};
  const trail=(q0,q1,col,every,nodes)=>{const n=24;for(let i=0;i<n;i++){const a=q0+(q1-q0)*i/n,b=q0+(q1-q0)*(i+1)/n;const p=tipQ(a),r=tipQ(b);put(th((a+b)/2),()=>line(p[0],p[1],r[0],r[1],col,every));}
   if(nodes)[0,0.34,0.67,1].forEach(q=>{if(q<Math.min(q0,q1)-1e-6||q>Math.max(q0,q1)+1e-6)return;const p=tipQ(q);put(th(q),()=>plus(p[0],p[1],nodes==='big'?1:0,'W','L'));});};
  const blade=q=>{const f=G.FIST[s.c][s.f]?fistW(s.c,s.f,bx,by):fq(q);const d=th(q);const tp=[f[0]+L*Math.cos(rad(d)),f[1]+L*0.5*Math.sin(rad(d))];put(d,()=>{line(f[0],f[1],tp[0],tp[1],'W');const nx=-(tp[1]-f[1]),ny=tp[0]-f[0],nl=Math.hypot(nx,ny)||1;line(f[0]+nx/nl,f[1]+ny/nl,tp[0]-(tp[0]-f[0])*0.15+nx/nl,tp[1]-(tp[1]-f[1])*0.15+ny/nl,'L');plus(tp[0],tp[1],1,'W');});};
  const ph=s.ph;
  if(ph==='ready'||ph==='ready2')blade(0);
  if(ph==='swingA'){trail(0,hq,'V',0,'big');blade(hq);}
  if(ph==='stopA'){trail(0,hq,'B',0,'big');blade(hq);}
  if(ph==='swingB'){trail(0,hq,'D',2,0);trail(hq,1,'V',0,'big');blade(1);}
  if(ph==='swing'){trail(0,1,'V',0,'big');blade(1);}
  if(ph==='stop'){trail(0,1,'B',0,'big');blade(1);}
  if(ph==='follow'){trail(s.arc===1?hq%1:0,1,'D',3,'small');}
  if(ph==='rec'){[0.3,0.7].forEach(q=>{const p=tipQ(q);put(th(q),()=>set(p[0],p[1]+2,'D'));});}}
 if(s.ph==='summon'){const r0=ARC[1].fs;const f=fistW(r0[0],r0[1],bx,by);const r=s.sub===0?8:4;for(let a=0;a<360;a+=60){const px=f[0]+r*Math.cos(rad(a+s.sub*30)),py=f[1]+r*0.8*Math.sin(rad(a+s.sub*30));back.push(()=>set(px,py,s.sub===0?'D':'L'));}if(s.sub===1)front.push(()=>plus(f[0],f[1],1,'W','L'));}
 back.forEach(f=>f());const dBehind=dy<by;if(dBehind)drawDummy();
 for(let y=0;y<fr.H;y++)for(let x=0;x<fr.W;x++){const k=(y*fr.W+x)*4;if(!fr.px[k+3])continue;const X=x0+x+shake,Y=y0+y;if(X<0||Y<0||X>=W||Y>=H)continue;const o=(Y*W+X)*4;v[o]=fr.px[k];v[o+1]=fr.px[k+1];v[o+2]=fr.px[k+2];v[o+3]=255;}
 if(!dBehind)drawDummy();front.forEach(f=>f());
 let tip=null;if(s.c==='t'&&(s.ph==='link'||s.ph==='burst')){let best=-1e9;for(let y=0;y<fr.H;y++)for(let x=0;x<fr.W;x++){const k=(y*fr.W+x)*4;if(!fr.px[k+3]||fr.px[k]<0xf0||fr.px[k+1]<0xf0||fr.px[k+2]<0xf0)continue;const X=x0+x,Y=y0+y;const d=(X-bx)*ux+(Y-by)*uy;if(d>best){best=d;tip=[X,Y];}}if(tip)lastTip=tip;else tip=lastTip;}
 const sp=stars.map(q=>[dx+q.rx,dy+q.ry]);
 if(s.ph==='link'){const pts=[...sp,tip].filter(Boolean);const c1=s.sub<2?'W':(s.sub===2?'Cy':'B');
  const thick=(a,b,c)=>{line(a[0],a[1],b[0],b[1],c);line(a[0]+1,a[1],b[0]+1,b[1],c);};
  for(let i=1;i<pts.length;i++)thick(pts[i-1],pts[i],c1);if(pts.length>2)thick(pts[0],pts[2],s.sub<2?'Cy':'D');
  if(s.sub===0&&tip){for(const [a,l] of [[-60,16],[30,20],[120,16],[210,20],[-15,12],[165,12]])line(tip[0]+5*Math.cos(rad(a)),tip[1]+5*Math.sin(rad(a)),tip[0]+l*Math.cos(rad(a)),tip[1]+l*0.8*Math.sin(rad(a)),'W');}
  pts.forEach(p=>{const r=s.sub<2?4:3;plus(p[0],p[1],r,'W',s.sub<2?'W':'G');for(const [a,b] of [[1,1],[-1,-1],[1,-1],[-1,1]]){set(p[0]+a*2,p[1]+b*2,'G');if(s.sub<2)set(p[0]+a*3,p[1]+b*3,'W');}});}
 else if(s.ph==='burst'){const pts=[...sp,tip].filter(Boolean);const R=s.b*7;pts.forEach(p=>{for(let a=0;a<360;a+=45){const r=R+(a%90?-1:1);const c=s.b===3?'D':(a%90?'L':'W');if(s.b<3||a%90===0)plus(p[0]+r*Math.cos(rad(a)),p[1]+r*0.8*Math.sin(rad(a)),s.b===1&&a%90===0?1:0,c);}if(s.b===1)plus(p[0],p[1],2,'W','L');});if(s.b===1)for(let i=1;i<pts.length;i++)line(pts[i-1][0],pts[i-1][1],pts[i][0],pts[i][1],'D',3);}
 else sp.forEach((p,i)=>{const age=t-stars[i].born;const charge=s.ph==='charge';const tw=Math.floor(age/2)%2;if(age===0)plus(p[0],p[1],2,'W','G');else plus(p[0],p[1],1,charge?'W':(tw?'G':'W'),charge?'G':(tw?'O':'G'));set(p[0],p[1],'W');});
 if(s.hit&&s.hit<3&&s.sub===0){const p=sp[sp.length-1];for(const [a,b] of [[1,1],[-1,-1],[1,-1],[-1,1]])line(p[0]+a*3,p[1]+b*3,p[0]+a*5,p[1]+b*5,'W');}
 if(s.ph==='scatter'&&lastTip){const r=3+s.sub*3;for(let a=0;a<360;a+=72)set(lastTip[0]-ux*10+r*Math.cos(rad(a)),lastTip[1]-uy*10+r*Math.sin(rad(a))-s.sub*2,s.sub?'D':'L');}
 if(s.c==='t'&&s.f===9)stars=[];
 if(s.ph==='idle'&&s.sub===0)slide=0;
}
fs.writeFileSync(out,buf);console.log(DIR,out,N,'ticks',(N*0.04).toFixed(2)+'s','F',FX,FY,'dummy',DUM,'tipRel',tipRel,'hits',T.map((s,i)=>s.hit&&s.sub===0?i:-1).filter(i=>i>=0).join(','));
