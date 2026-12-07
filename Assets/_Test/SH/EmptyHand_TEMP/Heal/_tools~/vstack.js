// node vstack.js a.raw b.raw out.raw  (stack frames vertically, 2px gap color 1b334d)
const fs=require('fs');const [,,A,B,O]=process.argv;const a=fs.readFileSync(A),b=fs.readFileSync(B);
const W=a.readInt32LE(0),H=a.readInt32LE(4),N=a.readInt32LE(8),H2=H*2+2;const o=Buffer.alloc(12+W*H2*4*N);o.writeInt32LE(W,0);o.writeInt32LE(H2,4);o.writeInt32LE(N,8);
for(let t=0;t<N;t++){const base=12+t*W*H2*4;a.copy(o,base,12+t*W*H*4,12+(t+1)*W*H*4);for(let p=0;p<W*2;p++){const q=base+W*H*4+p*4;o[q]=0x1b;o[q+1]=0x33;o[q+2]=0x4d;o[q+3]=255;}b.copy(o,base+W*(H+2)*4,12+t*W*H*4,12+(t+1)*W*H*4);}
fs.writeFileSync(O,o);console.log(O,W,H2,N);
