// E heal 0-gen mock v2 (TEMP): half-strength flash, 2px dust/stars, circle split back/front. node healmock2.js out.raw
const dec=require('./pngdec.js'),fs=require('fs');const out=process.argv[2];
const R=require('path').join(__dirname,'../../IdleBreath/');const PAL_DIR=require('path').join(__dirname,'../../../../../../Docs/ArtStyle/');
const DIRS=['south-east','south'];const IDLE={};for(const d of DIRS)IDLE[d]=Array.from({length:8},(_,i)=>dec(`${R}${d}_${String(i).padStart(2,'0')}_TEMP.png`));
const C={W:'f6fdfd',L:'c0c1db',B:'92cbf6',Cy:'92e8fa',D:'7073c7',V:'a094c7',G:'f2d768',O:'f0be55',bg:'264969',d2:'494d8a',d3:'5c67ad',ol:'06061d'};
const hx=s=>[parseInt(s.slice(0,2),16),parseInt(s.slice(2,4),16),parseInt(s.slice(4,6),16)];const rad=d=>d*Math.PI/180;
const PAL=[...fs.readFileSync(PAL_DIR+'astralkin_core41_palette.hex','utf8').split(/\s+/),...fs.readFileSync(PAL_DIR+'starchild_64_palette.hex','utf8').split(/\s+/)].filter(s=>/^[0-9a-f]{6}$/i.test(s)).map(hx);
const snap=(r,g,b)=>{let best=PAL[0],bd=1e9;for(const p of PAL){const d=(p[0]-r)**2+(p[1]-g)**2+(p[2]-b)**2;if(d<bd){bd=d;best=p;}}return best;};
const lighten=(r,g,b,k)=>snap(r+(246-r)*k,g+(253-g)*k,b+(253-b)*k);
const anc=f=>{let x0=999,x1=-1,y0=999,y1=-1;for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++)if(f.px[(y*f.W+x)*4+3]){x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);}return{cx:Math.round((x0+x1)/2),fy:y1,top:y0};};
const PRE=12,HEAL=12,POST=12,N=PRE+HEAL+POST;const PW=120,PH=110,G=2,W=PW*DIRS.length+G*(DIRS.length-1),H=PH;
const buf=Buffer.alloc(12+W*H*4*N);buf.writeInt32LE(W,0);buf.writeInt32LE(H,4);buf.writeInt32LE(N,8);
const dust=Array.from({length:10},(_,i)=>({a:(i*97)%360,r:16+(i*7)%9,h:30+(i*13)%14,d:i%3}));
const rise=[{x:-10,y:-30,c:'B',s:0,big:0},{x:9,y:-36,c:'G',s:1,big:1},{x:-3,y:-44,c:'Cy',s:0,big:0},{x:13,y:-24,c:'B',s:2,big:0},{x:-14,y:-20,c:'G',s:1,big:1}];
DIRS.forEach((dir,col)=>{const fr=IDLE[dir],a=anc(fr[0]);const ox=col*(PW+G),FX=60,FY=92,TOP=FY-(a.fy-a.top),CY=Math.round((FY+TOP)/2)+2;
 for(let t=0;t<N;t++){const v=buf.subarray(12+t*W*H*4,12+(t+1)*W*H*4);const h=t-PRE;
  const set=(x,y,c)=>{x=Math.round(x);y=Math.round(y);if(x<0||y<0||x>=PW||y>=PH)return;const o=(y*W+ox+x)*4;const q=hx(C[c]||c);v[o]=q[0];v[o+1]=q[1];v[o+2]=q[2];v[o+3]=255;};
  const sq=(x,y,c,c2)=>{set(x,y,c);set(x+1,y,c2||c);set(x,y+1,c2||c);set(x+1,y+1,c2||c);};
  const plus=(x,y,r,c,c2)=>{set(x,y,c);for(let i=1;i<=r;i++){set(x+i,y,c2||c);set(x-i,y,c2||c);set(x,y+i,c2||c);set(x,y-i,c2||c);}};
  const back=[],front=[];
  // ground pixels: behind body if above the foot line, in front otherwise
  const gset=(x,y,c)=>(Math.round(y)<FY?back:front).push(()=>set(x,y,c));
  const gline=(x0,y0,x1,y1,c,every)=>{const n=Math.max(1,Math.round(Math.max(Math.abs(x1-x0),Math.abs(y1-y0))));for(let i=0;i<=n;i++){if(every&&i%every)continue;gset(x0+(x1-x0)*i/n,y0+(y1-y0)*i/n,c);}};
  for(let y=0;y<PH;y++)for(let x=0;x<PW;x++)set(x,y,'bg');
  // 1) constellation circle (wider, back half behind body, front half over feet)
  if(h>=0&&h<=9){const rx=19,ry=7;const nodes=[0,72,144,216,288].map(d=>[FX+rx*Math.cos(rad(d-90)),FY+ry*Math.sin(rad(d-90))]);
   const prog=Math.min(1,(h+1)/4);const col=h<=5?'B':(h<=7?'D':'d3');const every=h>=8?2:0;
   for(let i=0;i<5*prog;i++){const p=nodes[i],q=nodes[(i+2)%5];const part=Math.min(1,5*prog-i);gline(p[0],p[1],p[0]+(q[0]-p[0])*part,p[1]+(q[1]-p[1])*part,col,every);}
   for(let d=0;d<360*prog;d+=10){const x=FX+rx*Math.cos(rad(d-90)),y=FY+ry*Math.sin(rad(d-90));if(h<8||d%20===0)gset(x,y,h<=5?'D':'d3');}
   nodes.forEach((p,i)=>{if(i<5*prog+0.5){const L=Math.round(p[1])<FY?back:front;L.push(()=>plus(p[0],p[1],h===5?1:0,h<=6?'W':'D','L'));}});}
  // 2) star dust gathers from above, 2px
  if(h>=0&&h<=4){dust.forEach((p,i)=>{const k=(h+p.d*0.5)/5;if(k>1)return;const r=p.r*(1-k),yy=CY-p.h*(1-k);const x=FX+r*Math.cos(rad(p.a)),y=yy+r*0.4*Math.sin(rad(p.a));const c=k>0.6?"W":(i%3===0?"G":"B");
    front.push(()=>{if(i%4===0&&k<0.7)plus(x,y,1,'W',c);else sq(x,y,"W",c);});});}
  // 3) ring h=5..8
  const lift=(h>=3&&h<=5)?1:0;
  if(h>=5&&h<=8){const k=h-5;const rx=[16,22,28,33][k],ry=[7,9,11,13][k];const c=['W','B','D','d3'][k];const step=k<2?8:16;
   for(let d=0;d<360;d+=step){const x=FX+rx*Math.cos(rad(d)),y=FY-2+ry*Math.sin(rad(d));(Math.sin(rad(d))<0?back:front).push(()=>{if(k===0&&d%24===0)plus(x,y,1,'W','L');else set(x,y,c);});}}
  // 4) rising stars: 3px cross / 5px for big gold ones, then 2px, then 1px
  if(h>=5&&h<=11){rise.forEach(s=>{const k=h-5-s.s;if(k<0||k>5)return;const x=FX+s.x,y=CY+s.y*0.6-k*3;const c=k<2?'W':(k<4?s.c:'D');
    front.push(()=>{if(k<2)plus(x,y,s.big?2:1,'W',s.big&&k===0?s.c:(k<1?'L':s.c));else if(k<4)plus(x,y,1,c,s.c==='G'?'O':'D');else sq(x,y,c);});});}
  back.forEach(f=>f());
  // body: flash = lighten 45% toward white (snapped to palette) + bright rim; glow = lighten 20%
  const f=fr[Math.floor(t/3)%8];const x0=FX-a.cx,y0=FY-a.fy-lift;const flash=h===5,glow=h===6;
  const al=(x,y)=>x>=0&&y>=0&&x<f.W&&y<f.H&&f.px[(y*f.W+x)*4+3]>0;
  for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3])continue;const X=x0+x,Y=y0+y;if(X<0||Y<0||X>=PW||Y>=PH)continue;const o=(Y*W+ox+X)*4;let r=f.px[k],g=f.px[k+1],b=f.px[k+2];const lum=(r+g+b)/3;
   const edge=!al(x-1,y)||!al(x+1,y)||!al(x,y-1)||!al(x,y+1);
   if(flash){if(edge&&lum<40)[r,g,b]=hx(C.B);else if(lum>=40)[r,g,b]=lighten(r,g,b,0.45);}
   else if(glow){if(edge&&lum<40&&y<f.H*0.55)[r,g,b]=hx(C.D);else if(lum>=40)[r,g,b]=lighten(r,g,b,0.2);}
   v[o]=r;v[o+1]=g;v[o+2]=b;v[o+3]=255;}
  front.forEach(f=>f());}});
fs.writeFileSync(out,buf);console.log(out,N,'ticks; heal',HEAL*0.04,'s');
