// export the confirmed v2 basic-attack body frames into the Unity test folder (TEMP). node exportatk.js <repoRoot>
const dec=require('./pngdec.js'),fs=require('fs'),zlib=require('zlib'),crypto=require('crypto');const root=process.argv[2];
const OUT=root+'/Assets/_Test/SH/EmptyHand_TEMP/Attack';
const clean=f=>{const o=Buffer.from(f.px);for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3])continue;let n=0;for(let dy=-1;dy<=1;dy++)for(let dx=-1;dx<=1;dx++){if(!dx&&!dy)continue;const X=x+dx,Y=y+dy;if(X<0||Y<0||X>=f.W||Y>=f.H)continue;if(f.px[(Y*f.W+X)*4+3])n++;}if(!n)o[k+3]=0;}f.px=o;return f;};
const anc=f=>{let x0=999,x1=-1,y1=-1;for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++)if(f.px[(y*f.W+x)*4+3]){x0=Math.min(x0,x);x1=Math.max(x1,x);y1=Math.max(y1,y);}return{cx:Math.round((x0+x1)/2),fy:y1};};
// [hit, dir name, source clip folder, frame list]
const J=[
 ['Hit1','south-east','ex4/h1',[1,3,4,5]],['Hit2','south-east','ex4/h2',[1,3,5,6,7,8]],['Hit3','south-east','h3c_out/sword',[1,2,3,4,5,6,7,8,9,10]],
 ['Hit1','south','ex4/S_h1',[1,4,5,6,7]],['Hit2','south','ex4/S_h2',[1,2,4,5,6,7]],['Hit3','south','md3_out/h3_S/sw',[1,2,3,4,5,6,7,8,9,10]],
 ['Hit1','east','ex4/E_h1b',[0,4,5,6,7]],['Hit2','east','ex4/E_h2',[0,4,5,6,8]],['Hit3','east','md3_out/h3_E/sw',[1,2,3,4,5,6,7,8,9,10]],
 ['Hit1','north-east','ex4/NE_h2',[0,3,4,5,6]],['Hit2','north-east',[['ex4/NE_h2',6],['ex4/NE_h1',6],['ex4/NE_h1',7],['ex4/NE_h1',8]]],['Hit3','north-east','md3_out/h3_NE/sw',[1,2,3,4,5,6,7,8,9,10]],
 ['Hit1','north','ex4/N_h1',[1,5,6,7,8]],['Hit2','north','ex4/N_h2',[1,2,4,5,6,7]],['Hit3','north','md3_out/h3_N/sw',[1,2,3,4,5,6,7,8,9,10]]];
const crcT=[];for(let n=0;n<256;n++){let c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;crcT[n]=c>>>0;}
const crc=d=>{let c=~0;for(const x of d)c=crcT[(c^x)&255]^(c>>>8);return(~c)>>>0;};
const ch=(t,d)=>{const l=Buffer.alloc(4);l.writeUInt32BE(d.length);const td=Buffer.concat([Buffer.from(t),d]);const c=Buffer.alloc(4);c.writeUInt32BE(crc(td));return Buffer.concat([l,td,c]);};
const png=(W,H,px)=>{const raw=Buffer.alloc((W*4+1)*H);for(let y=0;y<H;y++)px.copy(raw,y*(W*4+1)+1,y*W*4,(y+1)*W*4);const ih=Buffer.alloc(13);ih.writeUInt32BE(W,0);ih.writeUInt32BE(H,4);ih[8]=8;ih[9]=6;return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),ch('IHDR',ih),ch('IDAT',zlib.deflateSync(raw,{level:9})),ch('IEND',Buffer.alloc(0))]);};
const guid=()=>crypto.randomBytes(16).toString('hex');
const meta=(py)=>`fileFormatVersion: 2
guid: ${guid()}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 9
  spritePivot: {x: 0.5, y: ${py}}
  spritePixelsToUnits: 32
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
`;
const folderMeta=()=>`fileFormatVersion: 2\nguid: ${guid()}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n`;
const mkdir=p=>{if(!fs.existsSync(p)){fs.mkdirSync(p,{recursive:true});fs.writeFileSync(p+'.meta',folderMeta());}};
mkdir(OUT);let clipped=0,n=0;const table=[];
for(const j of J){const [hit,dir]=j;const list=j.length===4?j[3].map(f=>[j[2],f]):j[2];mkdir(`${OUT}/${hit}`);
 const idle=dec(`${root}/Assets/_Test/SH/EmptyHand_TEMP/Idle/${dir}_TEMP.png`);const ia=anc(idle);
 const big=hit==='Hit3';const CW=big?144:80,CH=big?144:80,ox=big?32:0,oy=big?28:0;
 list.forEach(([src,fi],i)=>{const a=anc(dec(`${src}/0.png`));const f=clean(dec(`${src}/${fi}.png`));const dx=ia.cx-a.cx+ox,dy=ia.fy-a.fy+oy;const px=Buffer.alloc(CW*CH*4);
  for(let y=0;y<f.H;y++)for(let x=0;x<f.W;x++){const k=(y*f.W+x)*4;if(!f.px[k+3])continue;const X=x+dx,Y=y+dy;if(X<0||Y<0||X>=CW||Y>=CH){clipped++;continue;}f.px.copy(px,(Y*CW+X)*4,k,k+4);px[(Y*CW+X)*4+3]=255;}
  const name=`${OUT}/${hit}/${dir}_${String(i).padStart(2,'0')}_TEMP.png`;if(!fs.existsSync(name+'.meta'))fs.writeFileSync(name+'.meta',meta(big?'0.5':'0.45'));fs.writeFileSync(name,png(CW,CH,px));n++;
  table.push(`${hit}\t${dir}\t${String(i).padStart(2,'0')}\t${src.replace('ex4/','').replace('md3_out/','').replace('h3c_out/','')}#${fi}\t${CW}x${CH}`);});}
fs.writeFileSync(OUT+'/_tools~/frames_TEMP.tsv','hit\tdir\tout\tsource#frame\tcanvas\n'+table.join('\n')+'\n');
console.log('frames',n,'clipped px',clipped);
