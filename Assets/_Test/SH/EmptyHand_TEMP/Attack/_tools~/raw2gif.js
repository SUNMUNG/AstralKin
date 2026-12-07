// Minimal GIF encoder: raw RGBA frames (header: int32 W, H, N) -> animated GIF, scaled up.
// usage: node raw2gif.js in.raw out.gif scale delayCs
const fs = require('fs');
const [,, inPath, outPath, scaleArg, delayArg] = process.argv;
const scale = parseInt(scaleArg || '2', 10);
const delay = parseInt(delayArg || '3', 10); // centiseconds per frame
const buf = fs.readFileSync(inPath);
const W = buf.readInt32LE(0), H = buf.readInt32LE(4), N = buf.readInt32LE(8);
const frames = [];
for (let i = 0; i < N; i++) frames.push(buf.subarray(12 + i * W * H * 4, 12 + (i + 1) * W * H * 4));

// Global palette: count colors, keep top 255 (reduce to 5 bits/channel if too many).
function key(r, g, b, shift) { return ((r >> shift) << 16) | ((g >> shift) << 8) | (b >> shift); }
let shift = 0, counts;
for (;;) {
  counts = new Map();
  for (const f of frames) for (let p = 0; p < W * H * 4; p += 4) {
    const k = key(f[p], f[p + 1], f[p + 2], shift);
    counts.set(k, (counts.get(k) || 0) + 1);
  }
  if (counts.size <= 256 || shift >= 3) break;
  shift++;
}
const sorted = [...counts.entries()].sort((a, b) => b[1] - a[1]).slice(0, 256).map(e => e[0]);
const palette = sorted.map(k => [((k >> 16) & 255) << shift, ((k >> 8) & 255) << shift, (k & 255) << shift]);
while (palette.length < 256) palette.push([0, 0, 0]);
const index = new Map(sorted.map((k, i) => [k, i]));
const nearestCache = new Map();
function idx(r, g, b) {
  const k = key(r, g, b, shift);
  let i = index.get(k);
  if (i !== undefined) return i;
  i = nearestCache.get(k);
  if (i !== undefined) return i;
  let best = 0, bd = 1e9;
  for (let j = 0; j < sorted.length; j++) {
    const c = palette[j], d = (c[0] - r) ** 2 + (c[1] - g) ** 2 + (c[2] - b) ** 2;
    if (d < bd) { bd = d; best = j; }
  }
  nearestCache.set(k, best);
  return best;
}

function lzw(pixels, minCode) {
  const out = []; let cur = 0, bits = 0;
  const clear = 1 << minCode, eoi = clear + 1;
  let codeSize = minCode + 1, next = eoi + 1;
  let dict = new Map();
  const emit = c => { cur |= c << bits; bits += codeSize; while (bits >= 8) { out.push(cur & 255); cur >>>= 8; bits -= 8; } };
  emit(clear);
  let prefix = pixels[0];
  for (let i = 1; i < pixels.length; i++) {
    const k = pixels[i], dk = prefix * 4096 + k;
    const found = dict.get(dk);
    if (found !== undefined) { prefix = found; continue; }
    emit(prefix);
    if (next < 4096) {
      dict.set(dk, next++);
      if (next > (1 << codeSize) && codeSize < 12) codeSize++;
    } else { emit(clear); dict = new Map(); codeSize = minCode + 1; next = eoi + 1; }
    prefix = k;
  }
  emit(prefix); emit(eoi);
  if (bits > 0) out.push(cur & 255);
  return out;
}

const OW = W * scale, OH = H * scale;
const parts = [];
const hdr = Buffer.alloc(13);
hdr.write('GIF89a', 0); hdr.writeUInt16LE(OW, 6); hdr.writeUInt16LE(OH, 8); hdr[10] = 0xF7; hdr[11] = 0; hdr[12] = 0;
parts.push(hdr, Buffer.from(palette.flat()));
parts.push(Buffer.from([0x21, 0xFF, 0x0B, ...Buffer.from('NETSCAPE2.0'), 0x03, 0x01, 0, 0, 0]));
for (const f of frames) {
  const px = new Uint8Array(OW * OH);
  for (let y = 0; y < OH; y++) for (let x = 0; x < OW; x++) {
    const p = (((y / scale) | 0) * W + ((x / scale) | 0)) * 4;
    px[y * OW + x] = idx(f[p], f[p + 1], f[p + 2]);
  }
  parts.push(Buffer.from([0x21, 0xF9, 0x04, 0x00, delay & 255, delay >> 8, 0, 0]));
  const id = Buffer.alloc(10); id[0] = 0x2C; id.writeUInt16LE(OW, 5); id.writeUInt16LE(OH, 7); id[9] = 0;
  parts.push(id, Buffer.from([8]));
  const data = lzw(px, 8);
  for (let i = 0; i < data.length; i += 255) {
    const chunk = data.slice(i, i + 255);
    parts.push(Buffer.from([chunk.length, ...chunk]));
  }
  parts.push(Buffer.from([0]));
}
parts.push(Buffer.from([0x3B]));
fs.writeFileSync(outPath, Buffer.concat(parts));
console.log(`${outPath}: ${W}x${H} x${scale}, ${N} frames, colors=${counts.size} shift=${shift}`);
