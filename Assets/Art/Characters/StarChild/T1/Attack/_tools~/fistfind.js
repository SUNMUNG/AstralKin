const dec=require('./pngdec.js');const dir=process.argv[2];
const skin=(r,g,b)=>r>180&&r>g+20&&g>b-10&&b<200; // warm skin tones
for(let i=0;i<9;i++){const f=dec(`${dir}/${i}.png`);let x0=999,x1=-1,y0=999,y1=-1;const pts=[];
 for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3])continue;x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);}
 for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3])continue;if(y<y0+30||y>y0+50)continue;if(skin(f.px[k],f.px[k+1],f.px[k+2]))pts.push([x,y]);}
 // cluster
 const seen=new Set(),cl=[];const key=p=>p[0]+','+p[1];const S=new Map(pts.map(p=>[key(p),p]));
 for(const p of pts){if(seen.has(key(p)))continue;const q=[p],c=[];seen.add(key(p));while(q.length){const a=q.pop();c.push(a);for(let dy=-2;dy<=2;dy++)for(let dx=-2;dx<=2;dx++){const k=(a[0]+dx)+','+(a[1]+dy);if(S.has(k)&&!seen.has(k)){seen.add(k);q.push(S.get(k));}}}cl.push(c);}
 const cx=(x0+x1)/2;console.log(i,`bbox x${x0}-${x1} y${y0}-${y1} cx${cx}`,cl.filter(c=>c.length>=3).map(c=>{const mx=c.reduce((s,p)=>s+p[0],0)/c.length,my=c.reduce((s,p)=>s+p[1],0)/c.length;return `[${mx.toFixed(0)},${my.toFixed(0)}]n${c.length}`;}).join(' '));}
