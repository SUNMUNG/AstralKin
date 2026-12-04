// node rawcrop.js in.raw out.png "t1,t2,.." x y w h scale cols
const fs=require('fs'),zlib=require('zlib');const [i,o,ts,X,Y,Wc,Hc,Sc,Co]=process.argv.slice(2);const b=fs.readFileSync(i);const W=b.readInt32LE(0),H=b.readInt32LE(4);
const T=ts.split(',').map(Number),x0=+X,y0=+Y,w=+Wc,h=+Hc,s=+Sc,cols=+Co||T.length;const rows=Math.ceil(T.length/cols);const OW=cols*(w*s+4),OH=rows*(h*s+4);const out=Buffer.alloc(OW*OH*3);
T.forEach((t,n)=>{const off=12+t*W*H*4;const ox=(n%cols)*(w*s+4),oy=(n/cols|0)*(h*s+4);for(let y=0;y<h*s;y++)for(let x=0;x<w*s;x++){const sx=x0+(x/s|0),sy=y0+(y/s|0);const p=off+(sy*W+sx)*4;const d=((oy+y)*OW+ox+x)*3;out[d]=b[p];out[d+1]=b[p+1];out[d+2]=b[p+2];}});
const raw=Buffer.alloc((OW*3+1)*OH);for(let y=0;y<OH;y++)out.copy(raw,y*(OW*3+1)+1,y*OW*3,(y+1)*OW*3);
const crc=(()=>{const t=[];for(let n=0;n<256;n++){let c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;t[n]=c>>>0;}return d=>{let c=~0;for(const x of d)c=t[(c^x)&255]^(c>>>8);return (~c)>>>0;};})();
const ch=(t,d)=>{const l=Buffer.alloc(4);l.writeUInt32BE(d.length);const td=Buffer.concat([Buffer.from(t),d]);const c=Buffer.alloc(4);c.writeUInt32BE(crc(td));return Buffer.concat([l,td,c]);};
const ih=Buffer.alloc(13);ih.writeUInt32BE(OW,0);ih.writeUInt32BE(OH,4);ih[8]=8;ih[9]=2;fs.writeFileSync(o,Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),ch('IHDR',ih),ch('IDAT',zlib.deflateSync(raw)),ch('IEND',Buffer.alloc(0))]));console.log(o,OW,OH);
