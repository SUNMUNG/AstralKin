const fs=require('fs'),zlib=require('zlib');
function dec(p){const b=fs.readFileSync(p);let o=8,W,H,ct,bd,idat=[];while(o<b.length){const len=b.readUInt32BE(o),t=b.toString('ascii',o+4,o+8),d=b.subarray(o+8,o+8+len);if(t==='IHDR'){W=d.readUInt32BE(0);H=d.readUInt32BE(4);bd=d[8];ct=d[9];}else if(t==='IDAT')idat.push(d);else if(t==='PLTE')var pl=d;else if(t==='tRNS')var tr=d;o+=12+len;}
const raw=zlib.inflateSync(Buffer.concat(idat));const bpp={6:4,2:3,3:1,4:2,0:1}[ct];const st=W*bpp;const px=Buffer.alloc(W*H*4);let prev=Buffer.alloc(st);
for(let y=0;y<H;y++){const f=raw[y*(st+1)],line=Buffer.from(raw.subarray(y*(st+1)+1,(y+1)*(st+1)));for(let x=0;x<st;x++){const a=x>=bpp?line[x-bpp]:0,u=prev[x],c=x>=bpp?prev[x-bpp]:0;let v=line[x];if(f===1)v+=a;else if(f===2)v+=u;else if(f===3)v+=(a+u)>>1;else if(f===4){const p=a+u-c,pa=Math.abs(p-a),pb=Math.abs(p-u),pc=Math.abs(p-c);v+=(pa<=pb&&pa<=pc)?a:(pb<=pc?u:c);}line[x]=v&255;}
for(let x=0;x<W;x++){let r,g,bb,al;if(ct===6){[r,g,bb,al]=line.subarray(x*4,x*4+4);}else if(ct===3){const i=line[x];r=pl[i*3];g=pl[i*3+1];bb=pl[i*3+2];al=tr&&i<tr.length?tr[i]:255;}else{r=line[x*3];g=line[x*3+1];bb=line[x*3+2];al=255;}px.set([r,g,bb,al],(y*W+x)*4);}prev=line;}
return {W,H,px};}
module.exports=dec;
