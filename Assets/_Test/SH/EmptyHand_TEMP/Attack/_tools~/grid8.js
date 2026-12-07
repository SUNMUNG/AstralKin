const fs=require('fs');const rd=p=>{const b=fs.readFileSync(p);return{W:b.readInt32LE(0),H:b.readInt32LE(4),N:b.readInt32LE(8),b};};
const P={SE:rd('ex5/SE.raw'),S:rd('ex5/S.raw'),E:rd('ex5/E.raw'),NE:rd('ex5/NE.raw'),N:rd('ex5/N.raw')};
const lay=[['NE',1,'N',0,'NE',0],['E',1,null,0,'E',0],['SE',1,'S',0,'SE',0]];
const pw=176,g=2,W=pw*3+g*2,H=W,N=P.S.N;const out=Buffer.alloc(12+W*H*4*N);out.writeInt32LE(W,0);out.writeInt32LE(H,4);out.writeInt32LE(N,8);
for(let t=0;t<N;t++){const o=12+t*W*H*4;for(let i=0;i<W*H;i++){out[o+i*4]=0x1b;out[o+i*4+1]=0x33;out[o+i*4+2]=0x4d;out[o+i*4+3]=255;}
 lay.forEach((row,r)=>{for(let c=0;c<3;c++){const k=row[c*2],m=row[c*2+1];if(!k)continue;const p=P[k];const po=12+t*pw*pw*4;
  for(let y=0;y<pw;y++)for(let x=0;x<pw;x++){const sx=m?pw-1-x:x;const s=po+(y*pw+sx)*4;const d=o+((r*(pw+g)+y)*W+c*(pw+g)+x)*4;p.b.copy(out,d,s,s+4);}}});}
fs.writeFileSync(process.argv[2],out);console.log(W,H,N);
