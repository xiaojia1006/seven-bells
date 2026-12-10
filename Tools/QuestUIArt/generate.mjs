// Fantasy Kingdom - Quest UI art generator (stylized low-poly medieval)
// Run: node Tools/QuestUIArt/generate.mjs
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';

const OUT = 'D:/unity/FantasyKingdom/Unity/Assets/Resources/QuestUI/Art';
const SHEET_DIR = 'D:/WorkBuddy/2026-12-09-15-21-09/quest-ui';
fs.mkdirSync(OUT, { recursive: true });
fs.mkdirSync(SHEET_DIR, { recursive: true });

/* ---------------------------------- utils --------------------------------- */
const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
const lerp = (a, b, t) => a + (b - a) * t;
const smooth = t => { t = clamp(t, 0, 1); return t * t * (3 - 2 * t); };

function rgb(h) {
  h = h.replace('#', '');
  return [parseInt(h.slice(0, 2), 16), parseInt(h.slice(2, 4), 16), parseInt(h.slice(4, 6), 16)];
}
const col = (h, a = 255) => { const c = rgb(h); return [c[0], c[1], c[2], a]; };
const mix = (c1, c2, t) => [
  lerp(c1[0], c2[0], t), lerp(c1[1], c2[1], t), lerp(c1[2], c2[2], t),
  lerp(c1[3] ?? 255, c2[3] ?? 255, t)
];
const shade = (c, t) => (t >= 0 ? mix(c, [255, 248, 232, c[3] ?? 255], t) : mix(c, [18, 10, 6, c[3] ?? 255], -t));
const alpha = (c, a) => [c[0], c[1], c[2], a];

function mulberry32(a) {
  return function () {
    a |= 0; a = (a + 0x6D2B79F5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
function hash2(x, y, seed) {
  let h = Math.imul(x, 374761393) ^ Math.imul(y, 668265263) ^ Math.imul(seed, 1442695041);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}
function vnoise(x, y, seed = 1) {
  const xi = Math.floor(x), yi = Math.floor(y), xf = x - xi, yf = y - yi;
  const u = smooth(xf), v = smooth(yf);
  const a = hash2(xi, yi, seed), b = hash2(xi + 1, yi, seed);
  const c = hash2(xi, yi + 1, seed), d = hash2(xi + 1, yi + 1, seed);
  return lerp(lerp(a, b, u), lerp(c, d, u), v);
}
function fbm(x, y, oct = 4, seed = 1) {
  let s = 0, amp = 0.5, f = 1, norm = 0;
  for (let i = 0; i < oct; i++) { s += vnoise(x * f, y * f, seed + i * 17) * amp; norm += amp; amp *= 0.5; f *= 2.03; }
  return s / norm;
}

function segDist(px, py, x1, y1, x2, y2) {
  const dx = x2 - x1, dy = y2 - y1;
  const l2 = dx * dx + dy * dy;
  let t = l2 > 0 ? ((px - x1) * dx + (py - y1) * dy) / l2 : 0;
  t = clamp(t, 0, 1);
  return Math.hypot(px - (x1 + t * dx), py - (y1 + t * dy));
}

/* --------------------------------- canvas --------------------------------- */
class Cv {
  constructor(w, h, s = 3) {
    this.w = w; this.h = h; this.s = s;
    this.W = Math.round(w * s); this.H = Math.round(h * s);
    this.d = new Float32Array(this.W * this.H * 4);
  }
  blend(x, y, c) {
    if (x < 0 || y < 0 || x >= this.W || y >= this.H) return;
    const a = (c[3] ?? 255) / 255; if (a <= 0) return;
    const i = (y * this.W + x) * 4, d = this.d;
    const da = d[i + 3] / 255, oa = a + da * (1 - a);
    if (oa <= 0) return;
    d[i] = (c[0] * a + d[i] * da * (1 - a)) / oa;
    d[i + 1] = (c[1] * a + d[i + 1] * da * (1 - a)) / oa;
    d[i + 2] = (c[2] * a + d[i + 2] * da * (1 - a)) / oa;
    d[i + 3] = oa * 255;
  }
  forRect(x, y, w, h, cb) {
    const s = this.s;
    const x0 = Math.max(0, Math.floor(x * s)), x1 = Math.min(this.W, Math.ceil((x + w) * s));
    const y0 = Math.max(0, Math.floor(y * s)), y1 = Math.min(this.H, Math.ceil((y + h) * s));
    for (let py = y0; py < y1; py++) {
      const ly = (py + 0.5) / s;
      for (let px = x0; px < x1; px++) cb((px + 0.5) / s, ly, px, py);
    }
  }
  fillRect(x, y, w, h, c) {
    this.forRect(x, y, w, h, (lx, ly, px, py) => this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c));
  }
  fillRoundRect(x, y, w, h, r, c) {
    const cx = x + w / 2, cy = y + h / 2, hw = w / 2, hh = h / 2;
    this.forRect(x, y, w, h, (lx, ly, px, py) => {
      const dx = Math.abs(lx - cx) - (hw - r), dy = Math.abs(ly - cy) - (hh - r);
      const d = Math.hypot(Math.max(dx, 0), Math.max(dy, 0)) + Math.min(Math.max(dx, dy), 0) - r;
      if (d <= 0) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  strokeRoundRect(x, y, w, h, r, width, c) {
    const cx = x + w / 2, cy = y + h / 2, hw = w / 2, hh = h / 2;
    const pad = width;
    this.forRect(x - pad, y - pad, w + pad * 2, h + pad * 2, (lx, ly, px, py) => {
      const dx = Math.abs(lx - cx) - (hw - r), dy = Math.abs(ly - cy) - (hh - r);
      const d = Math.hypot(Math.max(dx, 0), Math.max(dy, 0)) + Math.min(Math.max(dx, dy), 0) - r;
      if (Math.abs(d) <= width / 2) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  fillCircle(cx, cy, r, c) {
    this.forRect(cx - r, cy - r, r * 2, r * 2, (lx, ly, px, py) => {
      if (Math.hypot(lx - cx, ly - cy) <= r) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  strokeCircle(cx, cy, r, width, c) {
    this.forRect(cx - r - width, cy - r - width, (r + width) * 2, (r + width) * 2, (lx, ly, px, py) => {
      const d = Math.abs(Math.hypot(lx - cx, ly - cy) - r);
      if (d <= width / 2) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  fillEllipse(cx, cy, rx, ry, rot, c) {
    const cs = Math.cos(-rot), sn = Math.sin(-rot), m = Math.max(rx, ry) + 2;
    this.forRect(cx - m, cy - m, m * 2, m * 2, (lx, ly, px, py) => {
      const dx = lx - cx, dy = ly - cy;
      const u = dx * cs - dy * sn, v = dx * sn + dy * cs;
      if ((u * u) / (rx * rx) + (v * v) / (ry * ry) <= 1) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  strokeEllipse(cx, cy, rx, ry, rot, width, c) {
    const cs = Math.cos(-rot), sn = Math.sin(-rot), m = Math.max(rx, ry) + width + 2;
    const k = Math.min(rx, ry);
    this.forRect(cx - m, cy - m, m * 2, m * 2, (lx, ly, px, py) => {
      const dx = lx - cx, dy = ly - cy;
      const u = dx * cs - dy * sn, v = dx * sn + dy * cs;
      const d = Math.abs(Math.sqrt((u * u) / (rx * rx) + (v * v) / (ry * ry)) - 1) * k;
      if (d <= width / 2) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  fillPoly(pts, c) {
    let minX = 1e9, minY = 1e9, maxX = -1e9, maxY = -1e9;
    for (const p of pts) { minX = Math.min(minX, p[0]); maxX = Math.max(maxX, p[0]); minY = Math.min(minY, p[1]); maxY = Math.max(maxY, p[1]); }
    this.forRect(minX, minY, maxX - minX, maxY - minY, (lx, ly, px, py) => {
      let inside = false;
      for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
        const xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
        if ((yi > ly) !== (yj > ly) && lx < ((xj - xi) * (ly - yi)) / (yj - yi) + xi) inside = !inside;
      }
      if (inside) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  strokePoly(pts, width, c, closed = false) {
    const segs = [];
    for (let i = 0; i < pts.length - 1; i++) segs.push([pts[i], pts[i + 1]]);
    if (closed) segs.push([pts[pts.length - 1], pts[0]]);
    let minX = 1e9, minY = 1e9, maxX = -1e9, maxY = -1e9;
    for (const p of pts) { minX = Math.min(minX, p[0]); maxX = Math.max(maxX, p[0]); minY = Math.min(minY, p[1]); maxY = Math.max(maxY, p[1]); }
    const pad = width;
    this.forRect(minX - pad, minY - pad, maxX - minX + pad * 2, maxY - minY + pad * 2, (lx, ly, px, py) => {
      let best = 1e9;
      for (const sgm of segs) best = Math.min(best, segDist(lx, ly, sgm[0][0], sgm[0][1], sgm[1][0], sgm[1][1]));
      if (best <= width / 2) this.blend(px, py, typeof c === 'function' ? c(lx, ly) : c);
    });
  }
  blur(sigma) {
    const rad = Math.max(1, Math.round(sigma * this.s));
    const W = this.W, H = this.H, d = this.d;
    let a = new Float32Array(W * H * 4);
    for (let i = 0; i < W * H; i++) {
      const al = d[i * 4 + 3] / 255;
      a[i * 4] = d[i * 4] * al; a[i * 4 + 1] = d[i * 4 + 1] * al; a[i * 4 + 2] = d[i * 4 + 2] * al; a[i * 4 + 3] = d[i * 4 + 3];
    }
    const boxH = (src) => {
      const dst = new Float32Array(src.length);
      for (let y = 0; y < H; y++) {
        for (let ch = 0; ch < 4; ch++) {
          let sum = 0;
          for (let x = -rad; x <= rad; x++) sum += src[(y * W + clamp(x, 0, W - 1)) * 4 + ch];
          for (let x = 0; x < W; x++) {
            dst[(y * W + x) * 4 + ch] = sum / (rad * 2 + 1);
            const outX = clamp(x - rad, 0, W - 1), inX = clamp(x + rad + 1, 0, W - 1);
            sum += src[(y * W + inX) * 4 + ch] - src[(y * W + outX) * 4 + ch];
          }
        }
      }
      return dst;
    };
    const boxV = (src) => {
      const dst = new Float32Array(src.length);
      for (let x = 0; x < W; x++) {
        for (let ch = 0; ch < 4; ch++) {
          let sum = 0;
          for (let y = -rad; y <= rad; y++) sum += src[(clamp(y, 0, H - 1) * W + x) * 4 + ch];
          for (let y = 0; y < H; y++) {
            dst[(y * W + x) * 4 + ch] = sum / (rad * 2 + 1);
            const outY = clamp(y - rad, 0, H - 1), inY = clamp(y + rad + 1, 0, H - 1);
            sum += src[(inY * W + x) * 4 + ch] - src[(outY * W + x) * 4 + ch];
          }
        }
      }
      return dst;
    };
    for (let p = 0; p < 3; p++) { a = boxH(a); a = boxV(a); }
    for (let i = 0; i < W * H; i++) {
      const al = a[i * 4 + 3] / 255;
      if (al > 0.001) {
        d[i * 4] = a[i * 4] / al; d[i * 4 + 1] = a[i * 4 + 1] / al; d[i * 4 + 2] = a[i * 4 + 2] / al;
      } else { d[i * 4] = 0; d[i * 4 + 1] = 0; d[i * 4 + 2] = 0; }
      d[i * 4 + 3] = a[i * 4 + 3];
    }
  }
  rgba() {
    const s = this.s, W = this.w, H = this.h;
    const out = new Uint8Array(W * H * 4);
    for (let y = 0; y < H; y++) {
      for (let x = 0; x < W; x++) {
        let r = 0, g = 0, b = 0, a = 0;
        for (let sy = 0; sy < s; sy++) {
          for (let sx = 0; sx < s; sx++) {
            const i = (((y * s + sy) * this.W) + (x * s + sx)) * 4;
            const al = this.d[i + 3] / 255;
            r += this.d[i] * al; g += this.d[i + 1] * al; b += this.d[i + 2] * al; a += al;
          }
        }
        const n = s * s, av = a / n;
        const o = (y * W + x) * 4;
        out[o] = av > 0.001 ? clamp(r / n / av, 0, 255) : 0;
        out[o + 1] = av > 0.001 ? clamp(g / n / av, 0, 255) : 0;
        out[o + 2] = av > 0.001 ? clamp(b / n / av, 0, 255) : 0;
        out[o + 3] = clamp(av * 255, 0, 255);
      }
    }
    return out;
  }
}

/* ---------------------------------- png ---------------------------------- */
const CRC_TABLE = (() => {
  const t = new Int32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c;
  }
  return t;
})();
function crc32(buf) {
  let c = 0xFFFFFFFF;
  for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xFF] ^ (c >>> 8);
  return (c ^ 0xFFFFFFFF) >>> 0;
}
function chunk(type, data) {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(body));
  return Buffer.concat([len, body, crc]);
}
function encodePNG(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) {
    raw[y * (w * 4 + 1)] = 0;
    Buffer.from(rgba.buffer, rgba.byteOffset + y * w * 4, w * 4).copy(raw, y * (w * 4 + 1) + 1);
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4);
  ihdr[8] = 8; ihdr[9] = 6; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
    chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))
  ]);
}
function save(cv, name) {
  const buf = encodePNG(cv.w, cv.h, cv.rgba());
  fs.writeFileSync(path.join(OUT, name + '.png'), buf);
  console.log('  ' + name + '  ' + cv.w + 'x' + cv.h + '  ' + (buf.length / 1024).toFixed(1) + 'KB');
}

/* -------------------------------- palette -------------------------------- */
const C = {
  ink: col('#241A12'),
  inkSoft: col('#4A3626'),
  parchment: col('#EAD9B4'),
  parchmentLight: col('#F6EBCF'),
  parchmentDark: col('#C6AB7C'),
  woodDark: col('#3A2315'),
  wood: col('#5C3A24'),
  woodLight: col('#7E5334'),
  goldDark: col('#8E6220'),
  gold: col('#D9A445'),
  goldLight: col('#F6D98F'),
  crimson: col('#8C2F2A'),
  crimsonDark: col('#561B18'),
  teal: col('#2E6C77'),
  tealDark: col('#1E4C55'),
  green: col('#4E7A45'),
  greenLight: col('#7FA45C'),
  steel: col('#CBD4DA'),
  steelDark: col('#7C8A93'),
  cream: col('#F7EBD0')
};

/* ------------------------------- components ------------------------------- */
function woodBase(cv, w, h) {
  cv.fillRect(0, 0, w, h, (x, y) => {
    const t = y / h;
    let base = mix(mix(C.wood, C.woodLight, 0.25), C.woodDark, t * 0.8);
    const n = (fbm(x / 34, y / 34, 4, 11) - 0.5) * 14;
    return [base[0] + n, base[1] + n * 0.85, base[2] + n * 0.65, 255];
  });
}

function makeWoodPanel() {
  const w = 192, h = 192, r = 14;
  const cv = new Cv(w, h, 3);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const t = y / h;
    let base = mix(col('#7A4C2C'), col('#422716'), smooth(t * 1.1));
    // broad warm light across the top third
    base = mix(base, col('#8A5A37'), Math.max(0, 1 - t * 2.2) * 0.35);
    const n = (fbm(x / 46, y / 46, 4, 11) - 0.5) * 16;
    // faint horizontal grain, very low contrast so slicing does not notice
    const grain = Math.sin(y * 1.7 + fbm(x / 18, y / 30, 3, 23) * 7) * 3.5;
    return [base[0] + n + grain, base[1] + n * 0.85 + grain, base[2] + n * 0.65 + grain, 255];
  });
  // outer rim
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, r, 4, C.ink);
  cv.strokeRoundRect(4.5, 4.5, w - 9, h - 9, r - 2, 2, alpha(shade(C.woodLight, 0.35), 150));
  // bevel light top / shadow bottom
  cv.strokeRoundRect(8, 8, w - 16, h - 16, r - 3, 3.5, alpha(shade(C.woodLight, 0.30), 120));
  cv.strokeRoundRect(8, h - 15, w - 16, 13, 6, 4, alpha(C.ink, 130));
  // carved gold pinstripe
  cv.strokeRoundRect(19, 19, w - 38, h - 38, r - 6, 2, alpha(C.goldDark, 195));
  cv.strokeRoundRect(21.5, 21.5, w - 43, h - 43, r - 7, 1.2, alpha(C.goldLight, 95));
  // inner shadow toward the page
  for (let i = 0; i < 4; i++) {
    cv.strokeRoundRect(26 + i * 2, 26 + i * 2, w - 52 - i * 4, h - 52 - i * 4, r - 8, 2.6, alpha(C.ink, 40 - i * 7));
  }
  // corner studs (survive 9-slicing, they sit inside the corner regions)
  for (const [sx, sy] of [[20, 20], [w - 20, 20], [20, h - 20], [w - 20, h - 20]]) {
    cv.fillCircle(sx, sy, 8, alpha(C.ink, 210));
    cv.fillCircle(sx, sy, 6.2, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - sy + 6) / 12)));
    cv.strokeCircle(sx, sy, 6.2, 1.4, alpha(C.ink, 170));
    cv.fillCircle(sx - 2, sy - 2.4, 1.8, alpha([255, 250, 235], 170));
  }
  return cv;
}

function makeWoodCap() {
  const w = 192, h = 112, r = 12;
  const cv = new Cv(w, h, 3);
  woodBase(cv, w, h);
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, r, 4, C.ink);
  cv.strokeRoundRect(6, 6, w - 12, h - 12, r - 3, 2, alpha(shade(C.woodLight, 0.25), 90));
  cv.fillRect(10, h - 16, w - 20, 3, alpha(C.goldDark, 200));
  cv.fillRect(10, h - 13, w - 20, 1.5, alpha(C.goldLight, 90));
  cv.strokeRoundRect(14, 14, w - 28, h - 34, r - 5, 1.5, alpha(C.goldDark, 60));
  return cv;
}

function makeParchment() {
  const w = 192, h = 192;
  const cv = new Cv(w, h, 3);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const mott = (fbm(x / 40, y / 40, 4, 31) - 0.5);
    const fine = (vnoise(x / 3.4, y / 3.4, 77) - 0.5);
    const fibre = (vnoise(x / 1.6, y / 11, 91) - 0.5) * 0.5;
    const weave = (vnoise(x / 9, y / 2.2, 55) - 0.5) * 0.4;
    let base = mix(col('#F2E3C2'), col('#DDC49A'), (x / w) * 0.22 + (y / h) * 0.38);
    const wob = (fbm(x / 13, y / 13, 3, 5) - 0.5) * 12;
    const edge = Math.min(x, y, w - x, h - y) + wob;
    const burn = 1 - smooth(edge / 30);
    base = mix(base, col('#A87F4C'), burn * 0.55);
    base = mix(base, col('#7A552C'), Math.pow(burn, 3) * 0.45);
    const v = 1 + mott * 0.07 + fine * 0.035 + fibre * 0.02 + weave * 0.015;
    return [base[0] * v, base[1] * v * 0.998, base[2] * v * 0.99, 255];
  });
  // stains
  const rnd = mulberry32(90210);
  for (let i = 0; i < 8; i++) {
    const cx = 20 + rnd() * (w - 40), cy = 20 + rnd() * (h - 40), rad = 12 + rnd() * 34;
    cv.fillCircle(cx, cy, rad, (x, y) => {
      const d = Math.hypot(x - cx, y - cy) / rad;
      return alpha(col('#8E6B3F'), 9 * Math.pow(1 - d, 2));
    });
  }
  cv.strokeRoundRect(1, 1, w - 2, h - 2, 4, 2, alpha(col('#6B4A26'), 150));
  cv.strokeRoundRect(4, 4, w - 8, h - 8, 3, 0.8, alpha(col('#F8EDD2'), 60));
  return cv;
}

function makeParchmentInset() {
  const w = 128, h = 128;
  const cv = new Cv(w, h, 3);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const base = mix(C.parchment, C.parchmentDark, 0.18 + (y / h) * 0.18);
    const m = (fbm(x / 30, y / 30, 3, 61) - 0.5) * 12;
    return [base[0] + m, base[1] + m * 0.9, base[2] + m * 0.75, 255];
  });
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, 5, 2, alpha(col('#6B4A26'), 130));
  for (let i = 0; i < 3; i++) {
    cv.strokeRoundRect(4 + i * 2, 4 + i * 2, w - 8 - i * 4, h - 8 - i * 4, 4, 2.4, alpha(col('#5A3E22'), 26 - i * 6));
  }
  return cv;
}

function plate(w, h, base, light, dark, goldRim = false) {
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 8, (x, y) => {
    const t = y / h;
    let c = mix(light, base, smooth(t * 1.35));
    c = mix(c, dark, smooth((t - 0.62) / 0.38) * 0.85);
    const n = (fbm(x / 24, y / 24, 3, 91) - 0.5) * 7;
    return [c[0] + n, c[1] + n, c[2] + n, 255];
  });
  // top gloss
  cv.fillRoundRect(5, 4, w - 10, h * 0.42, 6, (x, y) => alpha([255, 250, 235], 34 - (y / (h * 0.42)) * 30));
  cv.strokeRoundRect(2, 2, w - 4, h - 4, 7.5, 3, C.ink);
  cv.strokeRoundRect(5.5, 5.5, w - 11, h - 11, 6, 1.4, alpha(C.goldLight, 120));
  cv.strokeRoundRect(4, h - 8, w - 8, 6, 3, 2, alpha(C.ink, 110));
  if (goldRim) cv.strokeRoundRect(9, 9, w - 18, h - 18, 5, 1.2, alpha(C.goldDark, 70));
  return cv;
}

function makeGoldButton() {
  return plate(128, 96, C.gold, C.goldLight, C.goldDark, true);
}
function makeStoneButton() {
  return plate(128, 96, col('#6C757C'), col('#8E979D'), col('#3E464C'), false);
}

function makeRowSelect() {
  const w = 96, h = 64;
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 5, (x, y) => alpha(C.goldLight, 16 + (1 - x / w) * 26));
  cv.fillRect(0, h - 1.5, w, 1.5, alpha(C.gold, 110));
  return cv;
}

function makeChip() {
  const w = 96, h = 48;
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 10, alpha(col('#2A1C12'), 165));
  cv.strokeRoundRect(1, 1, w - 2, h - 2, 9.5, 1.5, alpha(C.gold, 130));
  return cv;
}

function makeRuleGold() {
  const cv = new Cv(64, 8, 4);
  cv.fillRect(0, 2.5, 64, 2, (x) => mix(alpha(C.goldDark, 60), alpha(C.gold, 210), Math.sin((x / 64) * Math.PI)));
  return cv;
}

function makeRuleFrame() {
  const w = 96, h = 96, b = 22;
  const cv = new Cv(w, h, 3);
  cv.strokeRoundRect(b, b, w - b * 2, h - b * 2, 4, 1.6, alpha(C.gold, 120));
  cv.strokeRoundRect(b - 3.5, b - 3.5, w - (b - 3.5) * 2, h - (b - 3.5) * 2, 5, 0.9, alpha(C.goldDark, 80));
  // corner diamonds
  for (const [x, y] of [[b, b], [w - b, b], [b, h - b], [w - b, h - b]]) {
    cv.fillPoly([[x, y - 4], [x + 4, y], [x, y + 4], [x - 4, y]], alpha(C.gold, 210));
  }
  return cv;
}

function makeRibbonBanner() {
  const w = 360, h = 100;
  const cv = new Cv(w, h, 3);
  const body = [[2, 4], [w - 2, 4], [w - 44, h / 2], [w - 2, h - 4], [2, h - 4], [44, h / 2]];
  cv.fillPoly(body, (x, y) => {
    const t = y / h;
    let c = mix(shade(C.crimson, 0.12), C.crimsonDark, smooth(t * 1.15));
    const n = (fbm(x / 30, y / 26, 3, 33) - 0.5) * 10;
    return [c[0] + n, c[1] + n * 0.6, c[2] + n * 0.6, 255];
  });
  // fold shadow near notches
  cv.fillPoly([[2, 4], [52, 4], [44, h / 2], [2, h - 4]], alpha(C.crimsonDark, 120));
  cv.fillPoly([[w - 2, 4], [w - 52, 4], [w - 44, h / 2], [w - 2, h - 4]], alpha(C.crimsonDark, 120));
  cv.fillRect(0, 4, w, 3, alpha(col('#D98C6E'), 90));
  cv.strokePoly(body, 3, C.ink, true);
  const inner = [[7, 9], [w - 7, 9], [w - 48, h / 2], [w - 7, h - 9], [7, h - 9], [48, h / 2]];
  cv.strokePoly(inner, 1.4, alpha(C.goldLight, 150), true);
  return cv;
}

function makeTagRibbon() {
  const w = 220, h = 68;
  const cv = new Cv(w, h, 3);
  const body = [[1.5, 3], [w - 26, 3], [w - 2, h / 2], [w - 26, h - 3], [1.5, h - 3]];
  cv.fillPoly(body, (x, y) => {
    let c = mix(C.crimson, C.crimsonDark, smooth(y / h));
    const n = (fbm(x / 22, y / 22, 3, 17) - 0.5) * 8;
    return [c[0] + n, c[1] + n * 0.5, c[2] + n * 0.5, 255];
  });
  cv.strokePoly(body, 2.6, C.ink, true);
  cv.strokePoly([[5, 6], [w - 28, 6], [w - 8, h / 2], [w - 28, h - 6], [5, h - 6]], 1.1, alpha(C.goldLight, 130), true);
  return cv;
}

function makeMedallion() {
  const w = 128, h = 128, cx = 64, cy = 64;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(cx, cy, 55, C.ink);
  cv.fillCircle(cx, cy, 52, (x, y) => {
    const a = Math.atan2(y - cy, x - cx);
    const g = 0.5 + 0.5 * Math.sin(a + 0.8);
    return mix(C.goldDark, C.goldLight, 0.35 + g * 0.55);
  });
  // punch a clean anti-aliased hole
  cv.forRect(0, 0, w, h, (lx, ly, px, py) => {
    const d = Math.hypot(lx - cx, ly - cy);
    if (d < 42) {
      const t = smooth((42 - d) / 1.6);
      const i = (py * cv.W + px) * 4;
      cv.d[i + 3] *= 1 - t;
    }
  });
  cv.strokeCircle(cx, cy, 42, 1.8, alpha(C.ink, 210));
  for (const a of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) {
    cv.fillCircle(cx + Math.cos(a) * 47, cy + Math.sin(a) * 47, 3, alpha(C.goldLight, 220));
  }
  return cv;
}

function makeDiscParchment() {
  const w = 128, h = 128, cx = 64, cy = 64;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(cx, cy, 53, C.ink);
  cv.fillCircle(cx, cy, 50, (x, y) => {
    const base = mix(C.parchmentLight, C.parchmentDark, 0.25 + (y / h) * 0.35);
    const n = (fbm(x / 20, y / 20, 3, 44) - 0.5) * 10;
    return [base[0] + n, base[1] + n * 0.9, base[2] + n * 0.8, 255];
  });
  cv.strokeCircle(cx, cy, 46, 1.6, alpha(C.goldDark, 130));
  return cv;
}

function makeCrest() {
  const w = 176, h = 176;
  const cv = new Cv(w, h, 4);
  const shield = [[88, 18], [150, 42], [142, 106], [88, 158], [34, 106], [26, 42]];
  cv.fillPoly(shield, C.ink);
  const s2 = shield.map(p => [88 + (p[0] - 88) * 0.94, 88 + (p[1] - 88) * 0.94]);
  cv.fillPoly(s2, (x, y) => mix(C.goldLight, C.goldDark, smooth(y / h)));
  const s3 = shield.map(p => [88 + (p[0] - 88) * 0.82, 88 + (p[1] - 88) * 0.80]);
  cv.fillPoly(s3, (x, y) => mix(col('#3C7E8B'), C.tealDark, smooth((y - 30) / 130)));
  // crown
  const crown = [[60, 74], [60, 52], [72, 62], [88, 44], [104, 62], [116, 52], [116, 74]];
  cv.fillPoly(crown, C.goldLight);
  cv.strokePoly(crown, 3, C.ink, true);
  cv.fillRect(58, 73, 60, 9, C.gold);
  cv.fillRect(58, 73, 60, 3, alpha(C.goldLight, 180));
  cv.fillCircle(60, 48, 4.5, C.goldLight);
  cv.fillCircle(88, 59, 4.5, C.goldLight);
  cv.fillCircle(116, 48, 4.5, C.goldLight);
  // chevron
  cv.strokePoly([[56, 100], [88, 120], [120, 100]], 5, C.gold);
  cv.strokePoly([[56, 100], [88, 120], [120, 100]], 1.5, alpha(C.goldLight, 200));
  return cv;
}

/* ---------------------------------- icons --------------------------------- */
const OUTLINE = col('#241A12');
function iconCanvas() { return new Cv(96, 96, 4); }
function scalePts(pts, cx, cy, k) { return pts.map(p => [cx + (p[0] - cx) * k, cy + (p[1] - cy) * k]); }
function outlined(cv, pts, fill, ow = 3) {
  cv.fillPoly(pts, fill);
  cv.strokePoly(pts, ow, OUTLINE, true);
}

function iconCrown() {
  const cv = iconCanvas();
  const pts = [[18, 70], [18, 40], [32, 52], [48, 26], [64, 52], [78, 40], [78, 70]];
  outlined(cv, pts, (x, y) => mix(C.goldLight, C.gold, smooth(y / 96)));
  cv.fillRect(16.5, 67, 63, 12, C.gold);
  cv.strokePoly([[16.5, 67], [79.5, 67], [79.5, 79], [16.5, 79]], 3, OUTLINE, true);
  cv.fillRect(19, 69, 58, 3, alpha(C.goldLight, 180));
  cv.fillCircle(18, 37, 5, C.goldLight); cv.strokeCircle(18, 37, 5, 2.4, OUTLINE);
  cv.fillCircle(48, 23, 5, C.goldLight); cv.strokeCircle(48, 23, 5, 2.4, OUTLINE);
  cv.fillCircle(78, 37, 5, C.goldLight); cv.strokeCircle(78, 37, 5, 2.4, OUTLINE);
  for (const x of [33, 48, 63]) cv.fillCircle(x, 73, 2.4, alpha(C.ink, 170));
  return cv;
}

function iconScroll() {
  const cv = iconCanvas();
  cv.fillRect(26, 20, 44, 56, C.parchmentLight);
  cv.strokePoly([[26, 20], [70, 20], [70, 76], [26, 76]], 3, OUTLINE, true);
  // rolls
  cv.fillCircle(24, 22, 8, C.parchmentDark); cv.strokeCircle(24, 22, 8, 3, OUTLINE);
  cv.fillCircle(72, 74, 8, C.parchmentDark); cv.strokeCircle(72, 74, 8, 3, OUTLINE);
  // text lines
  for (let i = 0; i < 5; i++) cv.fillRect(34, 32 + i * 8, 28 - (i % 2) * 8, 2.4, alpha(col('#7A5B33'), 190));
  // ribbon
  cv.fillRect(44, 76, 12, 14, C.crimson);
  cv.fillPoly([[44, 90], [50, 84], [56, 90]], OUTLINE);
  return cv;
}

function iconCoin() {
  const cv = iconCanvas();
  cv.fillCircle(48, 48, 32, OUTLINE);
  cv.fillCircle(48, 48, 29, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 20) / 60)));
  cv.strokeCircle(48, 48, 21, 2.5, alpha(C.goldDark, 220));
  cv.fillPoly([[48, 32], [52, 44], [65, 44], [54, 52], [58, 65], [48, 57], [38, 65], [42, 52], [31, 44], [44, 44]], alpha(C.goldDark, 200));
  cv.fillCircle(40, 36, 5, alpha([255, 255, 255], 45));
  return cv;
}

function iconSword() {
  const cv = iconCanvas();
  const blade = [[48, 8], [57, 24], [57, 60], [48, 68], [39, 60], [39, 24]];
  outlined(cv, blade, (x, y) => mix(col('#EEF3F6'), C.steelDark, smooth((y - 8) / 60)));
  cv.fillPoly([[48, 14], [52, 24], [52, 58], [48, 62]], alpha([255, 255, 255], 110));
  // guard
  cv.fillRoundRect(28, 60, 40, 8, 3, C.gold);
  cv.strokePoly([[28, 60], [68, 60], [68, 68], [28, 68]], 2.6, OUTLINE, true);
  // grip
  cv.fillRoundRect(43.5, 67, 9, 16, 3, C.woodLight);
  cv.strokePoly([[43.5, 67], [52.5, 67], [52.5, 83], [43.5, 83]], 2.4, OUTLINE, true);
  // pommel
  cv.fillCircle(48, 86, 5.5, C.gold); cv.strokeCircle(48, 86, 5.5, 2.4, OUTLINE);
  return cv;
}

function iconShield() {
  const cv = iconCanvas();
  const sh = [[48, 10], [80, 22], [76, 56], [48, 84], [20, 56], [16, 22]];
  cv.fillPoly(sh, C.ink);
  cv.fillPoly(scalePts(sh, 48, 48, 0.93), (x, y) => mix(C.goldLight, C.goldDark, smooth(y / 90)));
  cv.fillPoly(scalePts(sh, 48, 48, 0.76), (x, y) => mix(col('#3E8492'), C.tealDark, smooth((y - 16) / 70)));
  cv.strokePoly([[30, 42], [48, 56], [66, 42]], 5, C.goldLight);
  cv.strokePoly([[30, 42], [48, 56], [66, 42]], 1.6, alpha(C.ink, 160));
  return cv;
}

function iconHerb() {
  const cv = iconCanvas();
  cv.strokePoly([[48, 84], [48, 40]], 5, col('#3F5F32'));
  // left leaf
  cv.fillEllipse(33, 50, 16, 9, -0.65, C.greenLight);
  cv.strokeEllipse(33, 50, 16, 9, -0.65, 3, OUTLINE);
  cv.strokePoly([[46, 58], [34, 55], [22, 57]], 1.4, alpha(col('#3F5F32'), 140));
  // right leaf
  cv.fillEllipse(64, 44, 16, 9, 0.55, C.green);
  cv.strokeEllipse(64, 44, 16, 9, 0.55, 3, OUTLINE);
  cv.strokePoly([[48, 52], [58, 48], [70, 48]], 1.4, alpha(col('#2C4524'), 140));
  // top leaf
  cv.fillEllipse(48, 28, 9, 14, 0, C.greenLight);
  cv.strokeEllipse(48, 28, 9, 14, 0, 3, OUTLINE);
  cv.strokePoly([[48, 18], [48, 40]], 1.4, alpha(col('#3F5F32'), 170));
  return cv;
}

function iconSkull() {
  const cv = iconCanvas();
  cv.fillCircle(48, 42, 27, C.cream); cv.strokeCircle(48, 42, 27, 3, OUTLINE);
  cv.fillRoundRect(33, 60, 30, 20, 6, C.cream);
  cv.strokePoly([[33, 66], [33, 80], [63, 80], [63, 66]], 2.6, OUTLINE);
  cv.fillEllipse(39, 44, 7, 9, 0.15, OUTLINE);
  cv.fillEllipse(57, 44, 7, 9, -0.15, OUTLINE);
  cv.fillPoly([[48, 52], [44, 60], [52, 60]], OUTLINE);
  for (const x of [39, 45, 51, 57]) cv.fillRect(x - 1.2, 66, 2.4, 9, alpha(OUTLINE, 220));
  return cv;
}

function iconGem() {
  const cv = iconCanvas();
  const top = [[30, 38], [40, 22], [56, 22], [66, 38]];
  const all = [...top, [70, 50], [48, 80], [26, 50]];
  cv.fillPoly(all, C.ink);
  cv.fillPoly(scalePts(all, 48, 48, 0.94), C.tealDark);
  cv.fillPoly(scalePts(top, 48, 40, 0.94), col('#63C2CE'));
  cv.fillPoly([[26, 50], [70, 50], [48, 80]], col('#2E8996'));
  cv.fillPoly([[40, 22], [48, 50], [26, 50], [30, 38]], col('#8AD8DF'));
  cv.fillPoly([[48, 50], [56, 22], [66, 38], [70, 50]], col('#4FAEBB'));
  cv.strokePoly(all, 2, alpha(OUTLINE, 200), true);
  cv.strokePoly(top, 1.4, alpha([255, 255, 255], 90));
  return cv;
}

function iconCart() {
  const cv = iconCanvas();
  // wheels
  for (const cx of [32, 66]) {
    cv.fillCircle(cx, 70, 13, C.wood); cv.strokeCircle(cx, 70, 13, 2.6, OUTLINE);
    cv.strokeCircle(cx, 70, 5, 2, alpha(C.gold, 210));
    for (let i = 0; i < 4; i++) {
      const a = i * Math.PI / 4;
      cv.strokePoly([[cx - Math.cos(a) * 11, 70 - Math.sin(a) * 11], [cx + Math.cos(a) * 11, 70 + Math.sin(a) * 11]], 1.6, alpha(C.woodDark, 220));
    }
  }
  // bed
  const bed = [[18, 42], [80, 42], [74, 62], [24, 62]];
  outlined(cv, bed, (x, y) => mix(C.woodLight, C.wood, smooth((y - 42) / 22)));
  for (let i = 0; i < 4; i++) cv.fillRect(24 + i * 14, 42, 2, 20, alpha(C.woodDark, 120));
  // sacks
  cv.fillCircle(38, 36, 10, col('#C9AE7E')); cv.strokeCircle(38, 36, 10, 2.2, OUTLINE);
  cv.fillCircle(54, 33, 12, col('#D9C091')); cv.strokeCircle(54, 33, 12, 2.2, OUTLINE);
  cv.fillCircle(68, 37, 9, col('#BE9F6B')); cv.strokeCircle(68, 37, 9, 2.2, OUTLINE);
  // shaft
  cv.strokePoly([[80, 46], [90, 40]], 4, C.woodDark);
  return cv;
}

function iconPaw() {
  const cv = iconCanvas();
  const pad = col('#9A6B42');
  cv.fillEllipse(48, 62, 19, 16, 0, pad);
  cv.strokeEllipse(48, 62, 19, 16, 0, 3, OUTLINE);
  const toes = [[29, 40, 8, 10, -0.35], [43, 31, 8, 11, -0.1], [57, 31, 8, 11, 0.1], [71, 40, 8, 10, 0.35]];
  for (const [x, y, rx, ry, r] of toes) {
    cv.fillEllipse(x, y, rx, ry, r, pad);
    cv.strokeEllipse(x, y, rx, ry, r, 2.6, OUTLINE);
  }
  return cv;
}

function iconMap() {
  const cv = iconCanvas();
  const pts = [[16, 28], [38, 20], [60, 28], [80, 20], [80, 70], [60, 78], [38, 70], [16, 78]];
  outlined(cv, pts, (x, y) => mix(C.parchmentLight, C.parchmentDark, smooth((y - 20) / 60)));
  cv.strokePoly([[38, 20], [38, 70]], 1.6, alpha(col('#8A6A3E'), 190));
  cv.strokePoly([[60, 28], [60, 78]], 1.6, alpha(col('#8A6A3E'), 190));
  // path
  const pathPts = [[24, 62], [32, 52], [44, 54], [52, 44], [62, 40], [70, 32]];
  cv.strokePoly(pathPts, 2.6, alpha(C.crimson, 220));
  // X
  cv.strokePoly([[64, 26], [74, 36]], 3, C.crimson);
  cv.strokePoly([[74, 26], [64, 36]], 3, C.crimson);
  return cv;
}

function iconHourglass() {
  const cv = iconCanvas();
  cv.fillRoundRect(26, 12, 44, 8, 3, C.wood); cv.strokePoly([[26, 12], [70, 12], [70, 20], [26, 20]], 2.4, OUTLINE, true);
  cv.fillRoundRect(26, 76, 44, 8, 3, C.wood); cv.strokePoly([[26, 76], [70, 76], [70, 84], [26, 84]], 2.4, OUTLINE, true);
  const glass = [[32, 20], [64, 20], [50, 48], [64, 76], [32, 76], [46, 48]];
  cv.fillPoly(glass, alpha(col('#BFE3E8'), 90));
  cv.strokePoly(glass, 2.6, OUTLINE, true);
  cv.fillPoly([[35, 24], [61, 24], [48, 44]], col('#E4C98A'));
  cv.fillPoly([[48, 54], [58, 76], [38, 76]], col('#D9B570'));
  cv.fillPoly([[48, 46], [52, 54], [44, 54]], col('#E4C98A'));
  cv.fillPoly([[40, 22], [46, 22], [48, 40]], alpha([255, 255, 255], 110));
  return cv;
}

function iconStar() {
  const cv = iconCanvas();
  const pts = [];
  for (let i = 0; i < 10; i++) {
    const a = -Math.PI / 2 + i * Math.PI / 5;
    const r = i % 2 === 0 ? 38 : 16;
    pts.push([48 + Math.cos(a) * r, 50 + Math.sin(a) * r]);
  }
  cv.fillPoly(pts, (x, y) => mix(C.goldLight, C.gold, smooth((y - 12) / 70)));
  cv.strokePoly(pts, 3.2, OUTLINE, true);
  cv.fillPoly([[48, 14], [52, 44], [48, 50], [30, 40]], alpha([255, 255, 255], 55));
  return cv;
}

function makeRoundPlate(w, base, light, dark, ringColor) {
  const cv = new Cv(w, w, 4);
  const cx = w / 2, cy = w / 2, r = w / 2 - 2;
  cv.fillCircle(cx, cy, r, C.ink);
  cv.fillCircle(cx, cy, r - 3, (x, y) => {
    const t = (y - (cy - r)) / (2 * r);
    let c = mix(light, base, smooth(t * 1.2));
    c = mix(c, dark, smooth((t - 0.55) / 0.45) * 0.8);
    const n = (fbm(x / 18, y / 18, 3, 61) - 0.5) * 7;
    return [c[0] + n, c[1] + n, c[2] + n, 255];
  });
  // top gloss
  cv.fillEllipse(cx, cy - r * 0.42, r * 0.72, r * 0.42, 0, alpha([255, 248, 232], 36));
  cv.strokeCircle(cx, cy, r - 6, 1.6, alpha(ringColor, 170));
  cv.strokeCircle(cx, cy, r - 9, 1.0, alpha(C.ink, 60));
  return cv;
}

function makeCloseButton() {
  const w = 72;
  const cv = makeRoundPlate(w, C.crimson, col('#B44A42'), col('#561B18'), C.goldLight);
  const c = w / 2;
  cv.strokePoly([[c - 11, c - 11], [c + 11, c + 11]], 8, C.ink);
  cv.strokePoly([[c + 11, c - 11], [c - 11, c + 11]], 8, C.ink);
  cv.strokePoly([[c - 11, c - 11], [c + 11, c + 11]], 4.6, C.cream);
  cv.strokePoly([[c + 11, c - 11], [c - 11, c + 11]], 4.6, C.cream);
  return cv;
}

function makeHudButton() {
  return makeRoundPlate(128, C.gold, C.goldLight, C.goldDark, C.goldLight);
}

function makeKeyCap() {
  const w = 56, h = 56;
  const cv = new Cv(w, h, 4);
  cv.fillRoundRect(2, 2, w - 4, h - 4, 10, C.ink);
  cv.fillRoundRect(5, 5, w - 10, h - 13, 8, col('#3A2A1C'));
  cv.fillRoundRect(5, 5, w - 10, h - 16, 8, (x, y) => mix(col('#6B4E33'), col('#4A3422'), smooth(y / h)));
  cv.strokeRoundRect(5, 5, w - 10, h - 16, 8, 1.2, alpha(C.goldLight, 90));
  return cv;
}

/* -------------------------------- shop icons ------------------------------ */
function potionIcon(liquid, liquidDark) {
  const cv = iconCanvas();
  // neck
  cv.fillRect(41, 22, 14, 22, alpha(col('#CFE3E6'), 120));
  cv.strokePoly([[41, 22], [55, 22], [55, 44], [41, 44]], 3, OUTLINE, true);
  // body
  cv.fillCircle(48, 62, 25, OUTLINE);
  cv.fillCircle(48, 62, 22, alpha(col('#DCEBEE'), 90));
  cv.fillCircle(48, 62, 22, (x, y) => {
    if (y < 54) return alpha([0, 0, 0], 0);
    return mix(liquid, liquidDark, smooth((y - 54) / 30));
  });
  // liquid surface line
  cv.fillRect(27, 53, 42, 2.5, alpha(shade(liquid, 0.35), 220));
  cv.fillCircle(48, 62, 22, alpha([0, 0, 0], 0));
  cv.strokeCircle(48, 62, 22, 3, OUTLINE);
  cv.fillEllipse(39, 52, 6, 9, -0.4, alpha([255, 255, 255], 70));
  // cork
  cv.fillRoundRect(38, 14, 20, 10, 3, col('#9A6B42'));
  cv.strokePoly([[38, 14], [58, 14], [58, 24], [38, 24]], 2.6, OUTLINE, true);
  // bubbles
  cv.fillCircle(54, 70, 2.4, alpha([255, 255, 255], 120));
  cv.fillCircle(46, 76, 1.8, alpha([255, 255, 255], 110));
  return cv;
}

function iconHelmet() {
  const cv = iconCanvas();
  // plume
  cv.fillEllipse(48, 14, 9, 10, 0, C.crimson);
  cv.strokeEllipse(48, 14, 9, 10, 0, 2.6, OUTLINE);
  // dome
  const dome = [];
  for (let i = 0; i <= 24; i++) {
    const a = Math.PI + (i / 24) * Math.PI;
    dome.push([48 + Math.cos(a) * 30, 46 + Math.sin(a) * 28]);
  }
  dome.push([78, 52], [18, 52]);
  outlined(cv, dome, (x, y) => mix(col('#E6EDF1'), C.steelDark, smooth((y - 18) / 40)));
  // cheek guards
  cv.fillPoly([[18, 52], [34, 52], [30, 80], [22, 78]], (x, y) => mix(col('#C9D3D9'), C.steelDark, smooth((y - 50) / 32)));
  cv.strokePoly([[18, 52], [34, 52], [30, 80], [22, 78]], 2.6, OUTLINE, true);
  cv.fillPoly([[78, 52], [62, 52], [66, 80], [74, 78]], (x, y) => mix(col('#C9D3D9'), C.steelDark, smooth((y - 50) / 32)));
  cv.strokePoly([[78, 52], [62, 52], [66, 80], [74, 78]], 2.6, OUTLINE, true);
  // gold band
  cv.fillRect(17, 44, 62, 8, C.gold);
  cv.strokePoly([[17, 44], [79, 44], [79, 52], [17, 52]], 2.6, OUTLINE, true);
  cv.fillRect(19, 46, 58, 2.4, alpha(C.goldLight, 190));
  // visor slit
  cv.fillRoundRect(36, 56, 24, 7, 3, OUTLINE);
  cv.fillPoly([[48, 24], [44, 40], [52, 40]], alpha([255, 255, 255], 80));
  return cv;
}

function iconArmor() {
  const cv = iconCanvas();
  const body = [[30, 22], [42, 18], [48, 26], [54, 18], [66, 22], [78, 34], [70, 44], [66, 40],
  [66, 80], [48, 86], [30, 80], [30, 40], [26, 44], [18, 34]];
  outlined(cv, body, (x, y) => mix(col('#DCE5EA'), C.steelDark, smooth((y - 18) / 68)));
  // chest ridge
  cv.strokePoly([[48, 28], [48, 84]], 1.6, alpha(C.steelDark, 190));
  // gold trim
  cv.strokePoly([[30, 40], [30, 80], [48, 86], [66, 80], [66, 40]], 2.4, C.gold);
  cv.fillPoly([[42, 18], [48, 26], [54, 18], [52, 14], [44, 14]], C.gold);
  cv.strokePoly([[42, 18], [48, 26], [54, 18], [52, 14], [44, 14]], 2.2, OUTLINE, true);
  // belt
  cv.fillRect(30, 60, 36, 7, col('#6B4526'));
  cv.strokePoly([[30, 60], [66, 60], [66, 67], [30, 67]], 2.2, OUTLINE, true);
  cv.fillRect(44, 59, 8, 9, C.gold);
  cv.strokePoly([[44, 59], [52, 59], [52, 68], [44, 68]], 2, OUTLINE, true);
  cv.fillPoly([[32, 28], [44, 24], [44, 52], [32, 50]], alpha([255, 255, 255], 60));
  return cv;
}

function iconBoots() {
  const cv = iconCanvas();
  const boot = [[30, 18], [52, 18], [52, 54], [74, 62], [78, 78], [28, 78], [28, 60]];
  outlined(cv, boot, (x, y) => mix(col('#8A5C36'), col('#4E3019'), smooth((y - 18) / 62)));
  cv.fillRect(28, 74, 50, 7, col('#3A2315'));
  cv.strokePoly([[28, 74], [78, 74], [78, 81], [28, 81]], 2.4, OUTLINE, true);
  cv.fillRect(28, 16, 26, 10, C.gold);
  cv.strokePoly([[28, 16], [54, 16], [54, 26], [28, 26]], 2.4, OUTLINE, true);
  cv.fillRect(30, 18, 22, 2.6, alpha(C.goldLight, 190));
  for (let i = 0; i < 3; i++) cv.fillRect(40, 34 + i * 9, 12, 2.4, alpha(col('#3A2315'), 200));
  cv.fillPoly([[32, 28], [38, 28], [38, 56], [32, 56]], alpha([255, 255, 255], 45));
  return cv;
}

function iconGloves() {
  const cv = iconCanvas();
  const palm = [[28, 40], [30, 22], [38, 20], [40, 38], [44, 18], [52, 18], [53, 38],
  [58, 22], [65, 24], [63, 44], [70, 40], [74, 46], [66, 62], [64, 82], [32, 82], [30, 60]];
  outlined(cv, palm, (x, y) => mix(col('#9A6B42'), col('#5A3A1F'), smooth((y - 20) / 64)));
  cv.fillRect(30, 70, 36, 13, col('#6B4526'));
  cv.strokePoly([[30, 70], [66, 70], [66, 83], [30, 83]], 2.4, OUTLINE, true);
  cv.fillRect(32, 72, 32, 2.4, alpha(C.goldLight, 120));
  cv.fillCircle(48, 52, 5, alpha(C.gold, 190));
  cv.strokeCircle(48, 52, 5, 1.6, alpha(OUTLINE, 150));
  return cv;
}

function iconBow() {
  const cv = iconCanvas();
  const limb = [];
  for (let i = 0; i <= 28; i++) {
    const t = i / 28, a = -1.15 + t * 2.3;
    limb.push([34 + Math.cos(a) * 34, 48 + Math.sin(a) * 40]);
  }
  cv.strokePoly(limb, 9, OUTLINE);
  cv.strokePoly(limb, 5.5, col('#7A4C2C'));
  cv.strokePoly(limb, 1.6, alpha(col('#B98A5E'), 200));
  // string
  cv.strokePoly([limb[0], limb[limb.length - 1]], 1.6, alpha(col('#F2E3C2'), 230));
  // grip
  cv.strokePoly(limb.slice(12, 17), 7, col('#3A2315'));
  // arrow
  cv.strokePoly([[20, 48], [72, 48]], 3, OUTLINE);
  cv.strokePoly([[20, 48], [72, 48]], 1.6, col('#D9C091'));
  cv.fillPoly([[72, 42], [86, 48], [72, 54]], OUTLINE);
  cv.fillPoly([[73, 44], [83, 48], [73, 52]], col('#D8DEE6'));
  cv.fillPoly([[18, 42], [26, 48], [18, 54]], C.crimson);
  return cv;
}

function iconStaff() {
  const cv = iconCanvas();
  cv.strokePoly([[36, 84], [58, 26]], 8, OUTLINE);
  cv.strokePoly([[36, 84], [58, 26]], 5, col('#7A4C2C'));
  cv.strokePoly([[36, 84], [58, 26]], 1.6, alpha(col('#B98A5E'), 190));
  // head ornament
  cv.strokePoly([[50, 20], [58, 10], [68, 18], [62, 30]], 5, OUTLINE);
  cv.strokePoly([[50, 20], [58, 10], [68, 18], [62, 30]], 2.6, C.gold);
  const gem = [[60, 12], [68, 20], [60, 28], [52, 20]];
  cv.fillPoly(gem, col('#63C2CE'));
  cv.strokePoly(gem, 2.2, OUTLINE, true);
  cv.fillPoly([[60, 14], [65, 20], [60, 20]], alpha([255, 255, 255], 120));
  cv.fillCircle(34, 86, 4, C.gold);
  cv.strokeCircle(34, 86, 4, 2, OUTLINE);
  return cv;
}

function iconDagger() {
  const cv = iconCanvas();
  const blade = [[78, 14], [62, 20], [30, 52], [44, 66], [76, 32]];
  outlined(cv, blade, (x, y) => mix(col('#EEF3F6'), C.steelDark, smooth((y - 14) / 52)));
  cv.fillPoly([[76, 18], [62, 24], [36, 50], [42, 56]], alpha([255, 255, 255], 90));
  // guard
  cv.strokePoly([[26, 46], [50, 70]], 9, OUTLINE);
  cv.strokePoly([[26, 46], [50, 70]], 5.5, C.gold);
  // grip
  cv.strokePoly([[34, 62], [20, 76]], 9, OUTLINE);
  cv.strokePoly([[34, 62], [20, 76]], 5.5, col('#6B4526'));
  cv.fillCircle(18, 78, 4.6, C.gold);
  cv.strokeCircle(18, 78, 4.6, 2.2, OUTLINE);
  return cv;
}

function iconAxe() {
  const cv = iconCanvas();
  cv.strokePoly([[28, 84], [60, 18]], 9, OUTLINE);
  cv.strokePoly([[28, 84], [60, 18]], 5.5, col('#7A4C2C'));
  cv.strokePoly([[28, 84], [60, 18]], 1.6, alpha(col('#B98A5E'), 190));
  const head = [[44, 16], [78, 12], [84, 42], [64, 44], [56, 32]];
  outlined(cv, head, (x, y) => mix(col('#E6EDF1'), C.steelDark, smooth((y - 12) / 34)));
  cv.fillPoly([[78, 12], [84, 42], [76, 43], [70, 16]], alpha([255, 255, 255], 80));
  cv.strokePoly([[64, 44], [56, 32], [44, 16]], 2, alpha(C.gold, 220));
  cv.fillCircle(28, 86, 4, C.gold);
  cv.strokeCircle(28, 86, 4, 2, OUTLINE);
  return cv;
}

function iconRing() {
  const cv = iconCanvas();
  cv.strokeEllipse(48, 56, 24, 22, 0, 12, OUTLINE);
  cv.strokeEllipse(48, 56, 24, 22, 0, 7.5, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 32) / 50)));
  cv.strokeEllipse(48, 56, 24, 22, 0, 1.6, alpha([255, 250, 235], 130));
  const gem = [[48, 16], [62, 28], [48, 40], [34, 28]];
  cv.fillPoly(gem, col('#8C3FB5'));
  cv.strokePoly(gem, 3, OUTLINE, true);
  cv.fillPoly([[48, 19], [58, 28], [48, 28]], alpha([255, 255, 255], 120));
  cv.fillPoly([[34, 28], [48, 28], [48, 40]], col('#6C2C8E'));
  return cv;
}

function iconAmulet() {
  const cv = iconCanvas();
  const beads = [];
  for (let i = 0; i <= 22; i++) {
    const t = i / 22, a = Math.PI * (0.06 + t * 0.88);
    beads.push([48 + Math.cos(a) * 31, 40 - Math.sin(a) * 24]);
  }
  for (const [bx, by] of beads) {
    cv.fillCircle(bx, by, 3.4, OUTLINE);
    cv.fillCircle(bx, by, 2.1, C.gold);
  }
  const pend = [[48, 38], [70, 60], [48, 88], [26, 60]];
  cv.fillPoly(pend, (x, y) => mix(col('#63C2CE'), C.tealDark, smooth((y - 38) / 50)));
  cv.strokePoly(pend, 3, OUTLINE, true);
  cv.fillPoly([[48, 42], [62, 60], [48, 60]], alpha([255, 255, 255], 110));
  cv.fillPoly([[26, 60], [48, 60], [48, 88]], alpha(col('#1E4C55'), 120));
  cv.strokePoly([[48, 38], [70, 60], [48, 88], [26, 60]], 1.2, alpha(C.goldLight, 150), true);
  cv.fillCircle(48, 34, 4.4, C.gold);
  cv.strokeCircle(48, 34, 4.4, 2, OUTLINE);
  return cv;
}

function iconBook() {
  const cv = iconCanvas();
  const cover = [[22, 22], [66, 18], [74, 26], [74, 74], [30, 78], [22, 70]];
  outlined(cv, cover, (x, y) => mix(col('#8C3B33'), col('#561B18'), smooth((y - 18) / 60)));
  cv.fillPoly([[22, 70], [30, 78], [74, 74], [74, 68], [30, 72], [22, 64]], col('#EAD9B4'));
  cv.strokePoly([[22, 70], [30, 78], [74, 74]], 2, OUTLINE);
  cv.strokePoly([[22, 64], [30, 72], [74, 68]], 1.4, alpha(col('#8A6A3E'), 200));
  // emblem
  cv.fillCircle(48, 44, 11, C.gold);
  cv.strokeCircle(48, 44, 11, 2.2, OUTLINE);
  cv.fillPoly([[48, 36], [51, 43], [58, 43], [52, 47], [54, 54], [48, 50], [42, 54], [44, 47], [38, 43], [45, 43]], alpha(C.goldDark, 220));
  // clasp
  cv.fillRect(68, 42, 8, 10, C.gold);
  cv.strokePoly([[68, 42], [76, 42], [76, 52], [68, 52]], 2, OUTLINE, true);
  return cv;
}

function iconKey() {
  const cv = iconCanvas();
  cv.strokeCircle(32, 32, 15, 10, OUTLINE);
  cv.strokeCircle(32, 32, 15, 6, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 16) / 34)));
  cv.strokePoly([[42, 42], [76, 76]], 10, OUTLINE);
  cv.strokePoly([[42, 42], [76, 76]], 6, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 40) / 40)));
  cv.strokePoly([[62, 62], [72, 52]], 8, OUTLINE);
  cv.strokePoly([[62, 62], [72, 52]], 4.5, C.gold);
  cv.strokePoly([[70, 70], [80, 60]], 8, OUTLINE);
  cv.strokePoly([[70, 70], [80, 60]], 4.5, C.gold);
  cv.fillCircle(28, 28, 3, alpha([255, 255, 255], 120));
  return cv;
}

function iconBarrel() {
  const cv = iconCanvas();
  const body = [];
  for (let i = 0; i <= 16; i++) {
    const t = i / 16, y = 18 + t * 60;
    body.push([26 - Math.sin(t * Math.PI) * 6, y]);
  }
  for (let i = 16; i >= 0; i--) {
    const t = i / 16, y = 18 + t * 60;
    body.push([70 + Math.sin(t * Math.PI) * 6, y]);
  }
  outlined(cv, body, (x, y) => mix(col('#9A6B42'), col('#5A3A1F'), smooth((y - 18) / 60)));
  for (const x of [34, 44, 54, 64]) cv.fillRect(x - 1, 20, 2, 56, alpha(col('#3A2315'), 130));
  for (const y of [28, 62]) {
    cv.fillRect(21, y, 54, 7, col('#6E777E'));
    cv.strokePoly([[21, y], [75, y], [75, y + 7], [21, y + 7]], 2, OUTLINE, true);
    cv.fillRect(23, y + 1.5, 50, 1.6, alpha([255, 255, 255], 70));
  }
  cv.fillEllipse(48, 18, 22, 5, 0, col('#7A4C2C'));
  cv.strokeEllipse(48, 18, 22, 5, 0, 2.4, OUTLINE);
  return cv;
}

function iconBread() {
  const cv = iconCanvas();
  cv.fillEllipse(48, 52, 34, 22, 0, (x, y) => mix(col('#E4B871'), col('#A8712F'), smooth((y - 30) / 44)));
  cv.strokeEllipse(48, 52, 34, 22, 0, 3, OUTLINE);
  for (let i = 0; i < 3; i++) {
    cv.strokePoly([[30 + i * 14, 38], [40 + i * 14, 58]], 3.4, alpha(col('#7A4C1E'), 210));
  }
  cv.fillEllipse(40, 42, 12, 5, -0.3, alpha([255, 245, 220], 70));
  return cv;
}

function iconOre() {
  const cv = iconCanvas();
  const rock = [[16, 70], [26, 46], [44, 38], [62, 44], [80, 62], [72, 80], [24, 80]];
  outlined(cv, rock, (x, y) => mix(col('#8A8478'), col('#4A443A'), smooth((y - 38) / 44)));
  const c1 = [[34, 34], [46, 16], [56, 34], [46, 52]];
  cv.fillPoly(c1, col('#63C2CE'));
  cv.strokePoly(c1, 2.6, OUTLINE, true);
  cv.fillPoly([[46, 18], [54, 34], [46, 34]], alpha([255, 255, 255], 110));
  const c2 = [[56, 44], [66, 30], [72, 46], [64, 58]];
  cv.fillPoly(c2, col('#3E8C9A'));
  cv.strokePoly(c2, 2.4, OUTLINE, true);
  const c3 = [[24, 58], [32, 48], [38, 60], [30, 68]];
  cv.fillPoly(c3, col('#8AD8DF'));
  cv.strokePoly(c3, 2.2, OUTLINE, true);
  return cv;
}

function iconCloth() {
  const cv = iconCanvas();
  const roll = [[24, 30], [66, 22], [74, 66], [32, 76]];
  outlined(cv, roll, (x, y) => mix(col('#C24E44'), col('#7A2A25'), smooth((y - 22) / 56)));
  cv.fillEllipse(28, 53, 9, 23, 0.2, col('#8C2F2A'));
  cv.strokeEllipse(28, 53, 9, 23, 0.2, 2.6, OUTLINE);
  cv.strokeEllipse(28, 53, 4, 12, 0.2, 1.6, alpha(col('#D98C6E'), 190));
  for (const y of [38, 52, 66]) {
    cv.strokePoly([[36, y], [72, y - 6]], 2, alpha(C.gold, 170));
  }
  return cv;
}

/* -------------------------------- shop parts ------------------------------ */
function makeSlot(rarity) {
  const w = 136, h = 136, b = 26;
  const cv = new Cv(w, h, 3);
  const tone = {
    common: [col('#8E8372'), col('#5E564A')],
    rare: [col('#4B9AA8'), col('#25606C')],
    epic: [col('#9A63C4'), col('#5B3280')],
    legendary: [col('#F0C262'), col('#A8741F')]
  }[rarity];
  // recess
  cv.fillRoundRect(0, 0, w, h, 10, (x, y) => {
    const base = mix(col('#3A2A1C'), col('#22160D'), (x + y) / (w + h));
    const n = (fbm(x / 22, y / 22, 3, 71) - 0.5) * 8;
    return [base[0] + n, base[1] + n, base[2] + n, 255];
  });
  // inner shadow
  for (let i = 0; i < 4; i++) {
    cv.strokeRoundRect(10 + i * 2, 10 + i * 2, w - 20 - i * 4, h - 20 - i * 4, 7, 2.6, alpha([0, 0, 0], 40 - i * 8));
  }
  // rarity frame
  cv.strokeRoundRect(4, 4, w - 8, h - 8, 8, 6, alpha(C.ink, 230));
  cv.strokeRoundRect(4, 4, w - 8, h - 8, 8, 3.4, (x, y) => mix(tone[0], tone[1], smooth((x + y) / (w + h))));
  cv.strokeRoundRect(6.5, 6.5, w - 13, h - 13, 6.5, 1.2, alpha([255, 250, 235], 90));
  // corner studs
  for (const [sx, sy] of [[b - 14, b - 14], [w - b + 14, b - 14], [b - 14, h - b + 14], [w - b + 14, h - b + 14]]) {
    cv.fillPoly([[sx, sy - 5], [sx + 5, sy], [sx, sy + 5], [sx - 5, sy]], tone[0]);
    cv.strokePoly([[sx, sy - 5], [sx + 5, sy], [sx, sy + 5], [sx - 5, sy]], 1.4, C.ink, true);
  }
  return cv;
}

function makePlaque() {
  const w = 224, h = 84, r = 12;
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, r, (x, y) => {
    const base = mix(col('#3A2718'), col('#1E130B'), smooth((y / h) * 1.1));
    const n = (fbm(x / 26, y / 26, 3, 121) - 0.5) * 9;
    return [base[0] + n, base[1] + n * 0.9, base[2] + n * 0.75, 255];
  });
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, r, 3, C.ink);
  cv.strokeRoundRect(5, 5, w - 10, h - 10, r - 3, 1.8, alpha(C.gold, 190));
  cv.strokeRoundRect(7.5, 7.5, w - 15, h - 15, r - 4, 1, alpha(C.goldLight, 70));
  cv.strokeRoundRect(9, 9, w - 18, h - 18, r - 5, 3, alpha([0, 0, 0], 60));
  return cv;
}

function makeShopCrest() {
  const w = 176, h = 176;
  const cv = new Cv(w, h, 4);
  const shield = [[88, 18], [150, 42], [142, 106], [88, 158], [34, 106], [26, 42]];
  cv.fillPoly(shield, C.ink);
  const s2 = shield.map(p => [88 + (p[0] - 88) * 0.94, 88 + (p[1] - 88) * 0.94]);
  cv.fillPoly(s2, (x, y) => mix(C.goldLight, C.goldDark, smooth(y / h)));
  const s3 = shield.map(p => [88 + (p[0] - 88) * 0.82, 88 + (p[1] - 88) * 0.80]);
  cv.fillPoly(s3, (x, y) => mix(col('#8C2F2A'), col('#4E1614'), smooth((y - 30) / 130)));
  // coin
  cv.fillCircle(88, 78, 30, C.ink);
  cv.fillCircle(88, 78, 27, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 50) / 56)));
  cv.strokeCircle(88, 78, 19, 2.4, alpha(C.goldDark, 230));
  cv.fillPoly([[88, 62], [92, 74], [105, 74], [94, 82], [98, 95], [88, 87], [78, 95], [82, 82], [71, 74], [84, 74]],
    alpha(C.goldDark, 220));
  cv.fillCircle(78, 66, 6, alpha([255, 255, 255], 45));
  return cv;
}

function makeGlyphMinus() {
  const w = 32, h = 32;
  const cv = new Cv(w, h, 4);
  cv.strokePoly([[9, 16], [23, 16]], 8, C.ink);
  cv.strokePoly([[9, 16], [23, 16]], 4.6, C.cream);
  return cv;
}
function makeGlyphPlus() {
  const w = 32, h = 32;
  const cv = new Cv(w, h, 4);
  cv.strokePoly([[9, 16], [23, 16]], 8, C.ink);
  cv.strokePoly([[16, 9], [16, 23]], 8, C.ink);
  cv.strokePoly([[9, 16], [23, 16]], 4.6, C.cream);
  cv.strokePoly([[16, 9], [16, 23]], 4.6, C.cream);
  return cv;
}

function makeBadgeRosette() {
  const w = 72, h = 72;
  const cv = new Cv(w, h, 4);
  const cx = 36, cy = 36;
  const pts = [];
  for (let i = 0; i < 36; i++) {
    const a = (i / 36) * Math.PI * 2;
    const r = i % 2 === 0 ? 32 : 27;
    pts.push([cx + Math.cos(a) * r, cy + Math.sin(a) * r]);
  }
  cv.fillPoly(pts, (x, y) => mix(col('#A83B34'), col('#6B1D18'), smooth((y - 6) / 60)));
  cv.strokePoly(pts, 2.4, C.ink, true);
  cv.strokeCircle(cx, cy, 22, 1.8, alpha(C.goldLight, 170));
  return cv;
}

/* ------------------------------ backpack parts ---------------------------- */
function makeSlotEmpty() {
  const w = 136, h = 136;
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 10, (x, y) => {
    const base = mix(col('#33241A'), col('#1C120B'), (x + y) / (w + h));
    const n = (fbm(x / 22, y / 22, 3, 71) - 0.5) * 8;
    return [base[0] + n, base[1] + n, base[2] + n, 255];
  });
  for (let i = 0; i < 4; i++) {
    cv.strokeRoundRect(8 + i * 2, 8 + i * 2, w - 16 - i * 4, h - 16 - i * 4, 7, 2.6, alpha([0, 0, 0], 44 - i * 9));
  }
  cv.strokeRoundRect(2, 2, w - 4, h - 4, 9, 3, alpha(C.ink, 235));
  cv.strokeRoundRect(4.5, 4.5, w - 9, h - 9, 7.5, 1.2, alpha(col('#8A6A45'), 90));
  return cv;
}

function makeSlotEquip() {
  const cv = makeSlotEmpty();
  const w = 136, h = 136, m = 12, k = 34;
  for (const [cx, cy, sx, sy] of [[m, m, 1, 1], [w - m, m, -1, 1], [m, h - m, 1, -1], [w - m, h - m, -1, -1]]) {
    const pts = [[cx, cy + sy * k], [cx, cy], [cx + sx * k, cy]];
    cv.strokePoly(pts, 6.4, alpha(C.ink, 225));
    cv.strokePoly(pts, 3.6, C.gold);
    cv.strokePoly(pts, 1.2, alpha(C.goldLight, 210));
  }
  return cv;
}

function makeSlotOverlay(tone, light) {
  const w = 136, h = 136;
  const cv = new Cv(w, h, 3);
  for (let i = 0; i < 5; i++) {
    cv.strokeRoundRect(4 + i, 4 + i, w - 8 - i * 2, h - 8 - i * 2, 10 - i * 0.5, 2.4, alpha(tone, 36 - i * 6));
  }
  cv.strokeRoundRect(4, 4, w - 8, h - 8, 10, 4.4, C.ink);
  cv.strokeRoundRect(4, 4, w - 8, h - 8, 10, 2.8, tone);
  cv.strokeRoundRect(5, 5, w - 10, h - 10, 9, 1, alpha(light, 210));
  for (const [cx, cy, sx, sy] of [[5, 5, 1, 1], [w - 5, 5, -1, 1], [5, h - 5, 1, -1], [w - 5, h - 5, -1, -1]]) {
    cv.strokePoly([[cx + sx * 6, cy + sy * 22], [cx + sx * 6, cy + sy * 6], [cx + sx * 22, cy + sy * 6]], 3, light);
  }
  return cv;
}

function makeTooltip() {
  const w = 128, h = 128, r = 8;
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, r, (x, y) => {
    const base = mix(col('#3A2718'), col('#1E130B'), smooth((y / h) * 1.1));
    const n = (fbm(x / 26, y / 26, 3, 121) - 0.5) * 9;
    return [base[0] + n, base[1] + n * 0.9, base[2] + n * 0.75, 255];
  });
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, r, 3, C.ink);
  cv.strokeRoundRect(5, 5, w - 10, h - 10, r - 2, 1.8, alpha(C.gold, 195));
  cv.strokeRoundRect(7.5, 7.5, w - 15, h - 15, r - 3, 1, alpha(C.goldLight, 65));
  return cv;
}

function makeBadgeEquipped() {
  const w = 44, h = 44, cx = 22, cy = 22;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(cx, cy, 20, C.ink);
  cv.fillCircle(cx, cy, 17.4, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 4) / 36)));
  cv.strokeCircle(cx, cy, 13.6, 1.4, alpha(C.goldDark, 210));
  cv.strokePoly([[13, 22], [20, 29], [32, 15]], 4.4, C.ink);
  return cv;
}

function makeBadgeLock() {
  const w = 44, h = 44, cx = 22, cy = 22;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(cx, cy, 20, C.ink);
  cv.fillCircle(cx, cy, 17.4, (x, y) => mix(col('#4A3422'), col('#24160D'), smooth((y - 4) / 36)));
  cv.strokeCircle(cx, cy, 17.4, 1.6, alpha(C.gold, 180));
  const sh = [];
  for (let i = 0; i <= 12; i++) { const a = Math.PI * (i / 12); sh.push([22 + Math.cos(a) * 6, 20 - Math.sin(a) * 6]); }
  cv.strokePoly(sh, 3.4, C.gold);
  cv.fillRoundRect(14, 20, 16, 12, 2.5, C.gold);
  cv.fillCircle(22, 25, 2, C.ink);
  return cv;
}

function makeBadgeNew() {
  const w = 32, h = 32;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(16, 16, 13, C.ink);
  cv.fillCircle(16, 16, 10.6, (x, y) => mix(C.goldLight, C.gold, smooth((y - 5) / 22)));
  cv.fillCircle(16, 16, 4.2, alpha([255, 252, 240], 235));
  return cv;
}

/* --------------------------- backpack silhouettes -------------------------- */
const SIL = alpha(col('#E3CDA4'), 74);
function silCanvas() { return new Cv(96, 96, 4); }

function silHead() {
  const cv = silCanvas();
  const dome = [];
  for (let i = 0; i <= 20; i++) { const a = Math.PI + (i / 20) * Math.PI; dome.push([48 + Math.cos(a) * 30, 48 + Math.sin(a) * 28]); }
  dome.push([78, 60], [18, 60]);
  cv.fillPoly(dome, SIL);
  cv.fillRect(30, 60, 36, 22, SIL);
  return cv;
}
function silChest() {
  const cv = silCanvas();
  cv.fillPoly([[30, 22], [42, 18], [48, 26], [54, 18], [66, 22], [78, 34], [70, 44], [66, 40],
  [66, 80], [48, 86], [30, 80], [30, 40], [26, 44], [18, 34]], SIL);
  return cv;
}
function silLegs() {
  const cv = silCanvas();
  cv.fillPoly([[26, 18], [70, 18], [74, 40], [66, 84], [52, 84], [48, 46], [44, 84], [30, 84], [22, 40]], SIL);
  return cv;
}
function silFeet() {
  const cv = silCanvas();
  cv.fillPoly([[30, 20], [52, 20], [52, 54], [74, 62], [78, 78], [28, 78], [28, 60]], SIL);
  return cv;
}
function silHands() {
  const cv = silCanvas();
  cv.fillPoly([[28, 40], [30, 22], [38, 20], [40, 38], [44, 18], [52, 18], [53, 38],
  [58, 22], [65, 24], [63, 44], [70, 40], [74, 46], [66, 62], [64, 82], [32, 82], [30, 60]], SIL);
  return cv;
}
function silWeapon() {
  const cv = silCanvas();
  cv.fillPoly([[78, 14], [62, 20], [32, 50], [46, 64], [76, 34]], SIL);
  cv.strokePoly([[26, 46], [50, 70]], 8, SIL);
  cv.strokePoly([[34, 62], [20, 76]], 7, SIL);
  cv.fillCircle(18, 78, 5, SIL);
  return cv;
}
function silShield() {
  const cv = silCanvas();
  cv.fillPoly([[48, 10], [80, 22], [76, 56], [48, 84], [20, 56], [16, 22]], SIL);
  return cv;
}
function silRing() {
  const cv = silCanvas();
  cv.strokeEllipse(48, 56, 24, 22, 0, 9, SIL);
  cv.fillPoly([[48, 16], [62, 28], [48, 40], [34, 28]], SIL);
  return cv;
}
function silAmulet() {
  const cv = silCanvas();
  const beads = [];
  for (let i = 0; i <= 20; i++) { const t = i / 20, a = Math.PI * (0.06 + t * 0.88); beads.push([48 + Math.cos(a) * 31, 40 - Math.sin(a) * 24]); }
  for (const [bx, by] of beads) cv.fillCircle(bx, by, 2.6, SIL);
  cv.fillPoly([[48, 38], [70, 60], [48, 88], [26, 60]], SIL);
  return cv;
}

/* ------------------------------ backpack icons ---------------------------- */
function iconBackpack() {
  const cv = iconCanvas();
  const hp = [];
  for (let i = 0; i <= 14; i++) { const a = Math.PI * (i / 14); hp.push([48 + Math.cos(a) * 13, 26 - Math.sin(a) * 12]); }
  cv.strokePoly(hp, 7.4, OUTLINE);
  cv.strokePoly(hp, 3.6, col('#6B4526'));
  cv.fillRoundRect(13, 52, 13, 27, 4, col('#7A4C2C'));
  cv.strokePoly([[13, 52], [26, 52], [26, 79], [13, 79]], 2.4, OUTLINE, true);
  cv.fillRoundRect(70, 52, 13, 27, 4, col('#7A4C2C'));
  cv.strokePoly([[70, 52], [83, 52], [83, 79], [70, 79]], 2.4, OUTLINE, true);
  cv.fillRoundRect(22, 28, 52, 56, 10, (x, y) => mix(col('#9A6B42'), col('#5A3A1F'), smooth((y - 28) / 56)));
  cv.fillRoundRect(22, 28, 52, 24, 10, (x, y) => mix(col('#B98A5E'), col('#7A4C2C'), smooth((y - 28) / 24)));
  cv.strokePoly([[23, 46], [36, 53], [60, 53], [73, 46]], 2.6, OUTLINE);
  cv.strokeRoundRect(22, 28, 52, 56, 10, 3, OUTLINE);
  for (const x of [33, 57]) {
    cv.fillRect(x, 52, 6, 30, col('#4E3019'));
    cv.strokePoly([[x, 52], [x + 6, 52], [x + 6, 82], [x, 82]], 2, OUTLINE, true);
  }
  cv.fillRoundRect(42, 50, 12, 14, 3, C.gold);
  cv.strokePoly([[42, 50], [54, 50], [54, 64], [42, 64]], 2.4, OUTLINE, true);
  cv.fillRect(45, 54, 6, 6, alpha(C.ink, 185));
  return cv;
}

function iconPouch() {
  const cv = iconCanvas();
  const sack = [[36, 32], [60, 32], [74, 52], [72, 78], [48, 86], [24, 78], [22, 52]];
  outlined(cv, sack, (x, y) => mix(col('#B98A5E'), col('#6B4526'), smooth((y - 32) / 54)));
  cv.fillPoly([[36, 26], [40, 13], [48, 19], [56, 13], [60, 26]], col('#9A6B42'));
  cv.strokePoly([[36, 26], [40, 13], [48, 19], [56, 13], [60, 26]], 2.4, OUTLINE, true);
  cv.fillRect(34, 25, 28, 8, C.crimson);
  cv.strokePoly([[34, 25], [62, 25], [62, 33], [34, 33]], 2.4, OUTLINE, true);
  cv.fillCircle(48, 60, 13.5, OUTLINE);
  cv.fillCircle(48, 60, 10.8, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 49) / 22)));
  cv.strokeCircle(48, 60, 6.6, 1.6, alpha(C.goldDark, 220));
  return cv;
}

function iconWeight() {
  const cv = iconCanvas();
  cv.strokeCircle(48, 24, 10, 8.4, OUTLINE);
  cv.strokeCircle(48, 24, 10, 4.8, col('#7C8A93'));
  const body = [[30, 36], [66, 36], [78, 82], [18, 82]];
  outlined(cv, body, (x, y) => mix(col('#9BA4AA'), col('#3E464C'), smooth((y - 36) / 46)));
  cv.fillPoly([[33, 40], [44, 40], [40, 78], [25, 78]], alpha([255, 255, 255], 55));
  cv.fillRect(40, 58, 16, 4, alpha(C.ink, 175));
  cv.fillRect(40, 66, 16, 3, alpha(C.ink, 125));
  return cv;
}

function iconSort() {
  const cv = iconCanvas();
  for (const [x, y, w] of [[22, 26, 42], [22, 44, 32], [22, 62, 22]]) {
    cv.strokePoly([[x, y], [x + w, y]], 9, OUTLINE);
    cv.strokePoly([[x, y], [x + w, y]], 5, C.goldLight);
  }
  cv.strokePoly([[72, 24], [72, 66]], 9, OUTLINE);
  cv.strokePoly([[72, 24], [72, 66]], 5, C.goldLight);
  cv.strokePoly([[62, 56], [72, 68], [82, 56]], 9, OUTLINE);
  cv.strokePoly([[62, 56], [72, 68], [82, 56]], 5, C.goldLight);
  return cv;
}

function iconFilter() {
  const cv = iconCanvas();
  const f = [[18, 22], [78, 22], [54, 50], [54, 78], [42, 72], [42, 50]];
  outlined(cv, f, (x, y) => mix(col('#E6EDF1'), C.steelDark, smooth((y - 22) / 56)));
  cv.fillPoly([[22, 25], [50, 25], [44, 36], [28, 36]], alpha([255, 255, 255], 85));
  cv.fillRect(40, 68, 16, 8, C.gold);
  cv.strokePoly([[40, 68], [56, 68], [56, 76], [40, 76]], 2, OUTLINE, true);
  return cv;
}

function iconLock() {
  const cv = iconCanvas();
  const sh = [];
  for (let i = 0; i <= 16; i++) { const a = Math.PI * (i / 16); sh.push([48 + Math.cos(a) * 16, 42 - Math.sin(a) * 18]); }
  cv.strokePoly(sh, 9.4, OUTLINE);
  cv.strokePoly(sh, 5, col('#8E979D'));
  cv.fillRoundRect(24, 40, 48, 40, 8, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 40) / 40)));
  cv.strokeRoundRect(24, 40, 48, 40, 8, 3, OUTLINE);
  cv.fillCircle(48, 56, 6, OUTLINE);
  cv.fillRect(45, 58, 6, 12, OUTLINE);
  cv.fillRect(28, 44, 40, 4, alpha([255, 255, 255], 70));
  return cv;
}

function iconTrash() {
  const cv = iconCanvas();
  const bin = [[26, 32], [70, 32], [64, 82], [32, 82]];
  outlined(cv, bin, (x, y) => mix(col('#9A6B42'), col('#5A3A1F'), smooth((y - 32) / 50)));
  for (const x of [38, 48, 58]) cv.fillRect(x - 1, 34, 2, 46, alpha(col('#3A2315'), 130));
  cv.fillRect(22, 26, 52, 8, col('#6B4526'));
  cv.strokePoly([[22, 26], [74, 26], [74, 34], [22, 34]], 2.6, OUTLINE, true);
  cv.fillRect(44, 19, 8, 7, col('#8E979D'));
  cv.strokePoly([[44, 19], [52, 19], [52, 26], [44, 26]], 2.2, OUTLINE, true);
  cv.strokePoly([[40, 46], [56, 62]], 5.4, alpha(C.ink, 200));
  cv.strokePoly([[56, 46], [40, 62]], 5.4, alpha(C.ink, 200));
  cv.strokePoly([[40, 46], [56, 62]], 3.4, C.crimson);
  cv.strokePoly([[56, 46], [40, 62]], 3.4, C.crimson);
  return cv;
}

function iconChest() {
  const cv = iconCanvas();
  const base = [[20, 44], [76, 44], [74, 80], [22, 80]];
  outlined(cv, base, (x, y) => mix(col('#9A6B42'), col('#5A3A1F'), smooth((y - 44) / 36)));
  const lid = [[20, 44], [24, 26], [72, 26], [76, 44]];
  outlined(cv, lid, (x, y) => mix(col('#B98A5E'), col('#7A4C2C'), smooth((y - 26) / 18)));
  for (const x of [34, 62]) {
    cv.fillRect(x - 3, 26, 6, 54, C.gold);
    cv.strokePoly([[x - 3, 26], [x + 3, 26], [x + 3, 80], [x - 3, 80]], 2, OUTLINE, true);
  }
  cv.fillRoundRect(42, 40, 12, 16, 3, C.gold);
  cv.strokePoly([[42, 40], [54, 40], [54, 56], [42, 56]], 2.4, OUTLINE, true);
  cv.fillRect(45, 46, 6, 6, alpha(C.ink, 190));
  return cv;
}

function makeCrestBag() {
  const w = 176, h = 176;
  const cv = new Cv(w, h, 4);
  const shield = [[88, 18], [150, 42], [142, 106], [88, 158], [34, 106], [26, 42]];
  cv.fillPoly(shield, C.ink);
  const s2 = shield.map(p => [88 + (p[0] - 88) * 0.94, 88 + (p[1] - 88) * 0.94]);
  cv.fillPoly(s2, (x, y) => mix(C.goldLight, C.goldDark, smooth(y / h)));
  const s3 = shield.map(p => [88 + (p[0] - 88) * 0.82, 88 + (p[1] - 88) * 0.80]);
  cv.fillPoly(s3, (x, y) => mix(col('#4A7048'), col('#26401F'), smooth((y - 30) / 130)));
  // backpack emblem
  const hp = [];
  for (let i = 0; i <= 12; i++) { const a = Math.PI * (i / 12); hp.push([88 + Math.cos(a) * 10, 58 - Math.sin(a) * 9]); }
  cv.strokePoly(hp, 5.4, C.ink);
  cv.strokePoly(hp, 2.6, C.gold);
  cv.fillRoundRect(64, 58, 48, 52, 9, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 58) / 52)));
  cv.strokeRoundRect(64, 58, 48, 52, 9, 3, C.ink);
  cv.fillRoundRect(64, 58, 48, 20, 9, alpha(C.goldLight, 200));
  cv.strokePoly([[65, 74], [76, 80], [100, 80], [111, 74]], 2.2, C.ink);
  cv.fillRoundRect(82, 78, 12, 13, 3, col('#8E6220'));
  cv.strokePoly([[82, 78], [94, 78], [94, 91], [82, 91]], 2.2, C.ink, true);
  return cv;
}

/* -------------------------------- health parts ---------------------------- */
function makeBarFrame() {
  const w = 320, h = 48;
  const cv = new Cv(w, h, 3);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const t = y / h;
    let base = mix(col('#7A4C2C'), col('#422716'), smooth(t * 1.1));
    base = mix(base, col('#8A5A37'), Math.max(0, 1 - t * 2.4) * 0.3);
    const n = (fbm(x / 40, y / 26, 3, 11) - 0.5) * 12;
    return [base[0] + n, base[1] + n * 0.85, base[2] + n * 0.65, 255];
  });
  cv.fillRect(0, 0, w, 3, C.ink);
  cv.fillRect(0, h - 3, w, 3, C.ink);
  cv.fillRect(0, 3, w, 2, alpha(shade(C.woodLight, 0.35), 150));
  cv.fillRect(0, h - 8, w, 5, alpha(C.ink, 110));
  // gold end caps
  for (const [x0, bw] of [[0, 40], [w - 40, 40]]) {
    cv.fillRect(x0, 0, bw, h, (x, y) => mix(C.goldLight, C.goldDark, smooth((y / h) * 1.05)));
    cv.fillRect(x0, 0, bw, 3, C.ink);
    cv.fillRect(x0, h - 3, bw, 3, C.ink);
    cv.fillRect(x0 + 4, 3, bw - 8, 2, alpha([255, 250, 235], 125));
    cv.fillRect(x0 + 4, h - 8, bw - 8, 5, alpha(C.goldDark, 135));
  }
  cv.fillRect(40, 0, 2.5, h, alpha(C.ink, 205));
  cv.fillRect(w - 42.5, 0, 2.5, h, alpha(C.ink, 205));
  for (const sx of [20, w - 20]) {
    cv.fillCircle(sx, h / 2, 8, alpha(C.ink, 215));
    cv.fillCircle(sx, h / 2, 6.2, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - h / 2 + 6) / 12)));
    cv.strokeCircle(sx, h / 2, 6.2, 1.4, alpha(C.ink, 170));
    cv.fillCircle(sx - 2, h / 2 - 2.4, 1.8, alpha([255, 250, 235], 170));
  }
  return cv;
}

function makeBarTrack() {
  const w = 320, h = 40;
  const cv = new Cv(w, h, 3);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const base = mix(col('#33241A'), col('#170E08'), smooth((y / h) * 1.1));
    const n = (fbm(x / 30, y / 22, 3, 71) - 0.5) * 8;
    return [base[0] + n, base[1] + n, base[2] + n, 255];
  });
  cv.fillRect(0, 0, w, 2.5, alpha(C.ink, 235));
  cv.fillRect(0, h - 2.5, w, 2.5, alpha(C.ink, 235));
  cv.fillRect(0, 2.5, w, 4, alpha([0, 0, 0], 70));
  cv.fillRect(0, h - 6, w, 3.5, alpha([255, 240, 215], 26));
  return cv;
}

function makeBarFill(light, base, dark) {
  const w = 320, h = 40;
  const cv = new Cv(w, h, 3);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const t = y / h;
    let c = mix(light, base, smooth(t * 1.3));
    c = mix(c, dark, smooth((t - 0.6) / 0.4) * 0.85);
    const n = (fbm(x / 34, y / 20, 3, 91) - 0.5) * 6;
    return [c[0] + n, c[1] + n, c[2] + n, 255];
  });
  cv.fillRect(0, 3, w, h * 0.3, alpha([255, 255, 255], 46));
  cv.fillRect(0, 3, w, 2, alpha([255, 255, 255], 70));
  cv.fillRect(0, h - 8, w, 5, alpha(dark, 150));
  cv.fillRect(0, 0, w, 2.5, alpha(C.ink, 235));
  cv.fillRect(0, h - 2.5, w, 2.5, alpha(C.ink, 235));
  return cv;
}

function makeBarTick() {
  const w = 6, h = 40;
  const cv = new Cv(w, h, 3);
  cv.fillRect(2, 2, 2, h - 4, alpha(C.ink, 92));
  return cv;
}

function iconHeart() {
  const cv = iconCanvas();
  const pts = [];
  for (let i = 0; i <= 60; i++) {
    const t = (i / 60) * Math.PI * 2;
    const x = 16 * Math.pow(Math.sin(t), 3);
    const y = -(13 * Math.cos(t) - 5 * Math.cos(2 * t) - 2 * Math.cos(3 * t) - Math.cos(4 * t));
    pts.push([48 + x * 2.1, 46 + y * 2.1]);
  }
  outlined(cv, pts, (x, y) => mix(col('#E8675A'), col('#8E1F18'), smooth((y - 16) / 66)));
  cv.fillEllipse(36, 36, 9, 6, -0.5, alpha([255, 255, 255], 85));
  return cv;
}

function makePortraitFrame() {
  const w = 168, h = 168, cx = 84, cy = 84;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(cx, cy, 82, C.ink);
  cv.fillCircle(cx, cy, 79, (x, y) => {
    const a = Math.atan2(y - cy, x - cx);
    const g = 0.5 + 0.5 * Math.sin(a + 0.8);
    return mix(C.goldDark, C.goldLight, 0.3 + g * 0.6);
  });
  cv.fillCircle(cx, cy, 66, C.ink);
  cv.fillCircle(cx, cy, 63, (x, y) => {
    const base = mix(col('#33241A'), col('#170E08'), (x + y) / 336);
    const n = (fbm(x / 24, y / 24, 3, 71) - 0.5) * 8;
    return [base[0] + n, base[1] + n, base[2] + n, 255];
  });
  for (let i = 0; i < 3; i++) cv.strokeCircle(cx, cy, 62 - i * 3, 3, alpha([0, 0, 0], 60 - i * 18));
  cv.strokeCircle(cx, cy, 65, 1.6, alpha(C.goldLight, 120));
  for (const a of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) {
    const sx = cx + Math.cos(a) * 72.5, sy = cy + Math.sin(a) * 72.5;
    cv.fillCircle(sx, sy, 4.6, alpha(C.ink, 205));
    cv.fillCircle(sx, sy, 3.2, alpha(C.goldLight, 235));
  }
  return cv;
}

function silPortrait() {
  const cv = new Cv(128, 128, 4);
  cv.fillCircle(64, 50, 24, SIL);
  cv.fillPoly([[22, 128], [28, 96], [46, 84], [82, 84], [100, 96], [106, 128]], SIL);
  return cv;
}

function makeLevelBadge() {
  const w = 84, h = 84, cx = 42, cy = 42;
  const cv = new Cv(w, h, 4);
  cv.fillCircle(cx, cy, 40, C.ink);
  cv.fillCircle(cx, cy, 37, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 4) / 76)));
  cv.fillCircle(cx, cy, 28, C.ink);
  cv.fillCircle(cx, cy, 26, (x, y) => mix(col('#3A2718'), col('#1E130B'), smooth(y / h)));
  cv.strokeCircle(cx, cy, 26, 1.4, alpha(C.goldLight, 110));
  return cv;
}

function makeVignetteHurt() {
  const w = 256, h = 256;
  const cv = new Cv(w, h, 2);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const d = Math.hypot((x - w / 2) / (w / 2), (y - h / 2) / (h / 2));
    return alpha(col('#8E1F18'), smooth((d - 0.45) / 0.85) * 140);
  });
  return cv;
}

function makeBuffSlot() {
  const w = 64, h = 64;
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 9, (x, y) => {
    const base = mix(col('#33241A'), col('#170E08'), (x + y) / 128);
    const n = (fbm(x / 16, y / 16, 3, 71) - 0.5) * 7;
    return [base[0] + n, base[1] + n, base[2] + n, 255];
  });
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, 8, 3, C.ink);
  cv.strokeRoundRect(4.5, 4.5, w - 9, h - 9, 6.5, 1.4, alpha(C.gold, 175));
  return cv;
}

/* ------------------------------- ui glyphs -------------------------------- */
function makeCheckBox() {
  const w = 44, h = 44;
  const cv = new Cv(w, h, 4);
  cv.fillRoundRect(2, 2, w - 4, h - 4, 7, alpha(col('#3A2818'), 120));
  cv.strokeRoundRect(2, 2, w - 4, h - 4, 7, 2.4, alpha(C.gold, 170));
  cv.strokeRoundRect(5, 5, w - 10, h - 10, 5, 1, alpha(C.goldLight, 60));
  return cv;
}
function makeCheckMark() {
  const w = 44, h = 44;
  const cv = new Cv(w, h, 4);
  const p = [[10, 23], [19, 33], [35, 12]];
  cv.strokePoly(p, 9, C.ink);
  cv.strokePoly(p, 5.5, C.goldLight);
  cv.strokePoly([[11, 22], [19, 31]], 2, alpha([255, 255, 255], 120));
  return cv;
}
function makeDiamond() {
  const w = 32, h = 32;
  const cv = new Cv(w, h, 4);
  const p = [[16, 3], [29, 16], [16, 29], [3, 16]];
  cv.fillPoly(p, C.gold);
  cv.strokePoly(p, 2.2, C.ink, true);
  cv.fillPoly([[16, 7], [24, 16], [16, 16]], alpha(C.goldLight, 200));
  return cv;
}
function makeChevron() {
  const w = 48, h = 30;
  const cv = new Cv(w, h, 4);
  const p = [[8, 8], [24, 22], [40, 8]];
  cv.strokePoly(p, 8, C.ink);
  cv.strokePoly(p, 4.5, C.goldLight);
  return cv;
}
function makeCloseX() {
  const w = 44, h = 44;
  const cv = new Cv(w, h, 4);
  cv.strokePoly([[12, 12], [32, 32]], 9, C.ink);
  cv.strokePoly([[32, 12], [12, 32]], 9, C.ink);
  cv.strokePoly([[12, 12], [32, 32]], 5, C.cream);
  cv.strokePoly([[32, 12], [12, 32]], 5, C.cream);
  return cv;
}
function makeSeal() {
  const w = 128, h = 128;
  const cv = new Cv(w, h, 4);
  const cx = 64, cy = 64;
  const pts = [];
  for (let i = 0; i < 72; i++) {
    const a = (i / 72) * Math.PI * 2;
    const r = 48 + (vnoise(i * 0.4, 3.1, 9) - 0.5) * 7;
    pts.push([cx + Math.cos(a) * r, cy + Math.sin(a) * r]);
  }
  cv.fillPoly(pts, (x, y) => mix(col('#A83B34'), col('#6B1D18'), smooth((y - 20) / 90)));
  cv.strokePoly(pts, 3, alpha(C.ink, 140), true);
  cv.strokeCircle(cx, cy, 36, 1.6, alpha(col('#F0A08E'), 90));
  const crown = [[46, 74], [46, 54], [56, 64], [64, 46], [72, 64], [82, 54], [82, 74]];
  cv.fillPoly(crown, alpha(col('#F1B49A'), 130));
  cv.fillRect(44, 73, 40, 6, alpha(col('#F1B49A'), 120));
  cv.fillCircle(40, 42, 9, alpha([255, 255, 255], 30));
  return cv;
}
function makeProgressBg() {
  const w = 96, h = 28;
  const cv = new Cv(w, h, 4);
  cv.fillRoundRect(1, 1, w - 2, h - 2, 8, alpha(col('#2A1B12'), 190));
  cv.strokeRoundRect(1, 1, w - 2, h - 2, 8, 2, alpha(C.ink, 220));
  cv.fillRoundRect(4, 3, w - 8, 4, 3, alpha(C.ink, 120));
  return cv;
}
function makeProgressFill() {
  const w = 96, h = 28;
  const cv = new Cv(w, h, 4);
  cv.fillRoundRect(1, 1, w - 2, h - 2, 8, (x, y) => mix(C.goldLight, C.goldDark, smooth((y - 2) / 24)));
  cv.fillRoundRect(3, 3, w - 6, 9, 5, alpha([255, 250, 230], 90));
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, 7.5, 1.4, alpha(col('#7A4E16'), 180));
  return cv;
}
function makeShadow() {
  const w = 192, h = 192, b = 56;
  const cv = new Cv(w, h, 2);
  cv.fillRoundRect(b * 0.6, b * 0.6, w - b * 1.2, h - b * 1.2, 26, alpha([0, 0, 0], 215));
  cv.blur(30);
  cv.forRect(0, 0, w, h, (lx, ly, px, py) => {
    const i = (py * cv.W + px) * 4;
    cv.d[i + 3] *= 0.72;
  });
  return cv;
}
function makeVignette() {
  const w = 256, h = 256;
  const cv = new Cv(w, h, 2);
  cv.fillRect(0, 0, w, h, (x, y) => {
    const d = Math.hypot((x - w / 2) / (w / 2), (y - h / 2) / (h / 2));
    const a = smooth((d - 0.35) / 0.9) * 150;
    return alpha([8, 5, 3], a);
  });
  return cv;
}
function makeCornerFlourish() {
  const w = 96, h = 96;
  const cv = new Cv(w, h, 4);
  const arc = (from, to, ctrl, n = 26) => {
    const out = [];
    for (let i = 0; i <= n; i++) {
      const t = i / n;
      out.push([(1 - t) ** 2 * from[0] + 2 * (1 - t) * t * ctrl[0] + t * t * to[0],
      (1 - t) ** 2 * from[1] + 2 * (1 - t) * t * ctrl[1] + t * t * to[1]]);
    }
    return out;
  };
  // main L rule: long arm down the left edge, corner, long arm along the top
  const arm = [
    [14, 90], [14, 46], ...arc([14, 46], [46, 14], [14, 14]), [90, 14]
  ];
  cv.strokePoly(arm, 6, alpha(C.ink, 200));
  cv.strokePoly(arm, 3.6, C.gold);
  cv.strokePoly(arm, 1.2, alpha(C.goldLight, 220));
  // companion inner line
  const arm2 = [
    [24, 88], [24, 50], ...arc([24, 50], [50, 24], [24, 24]), [88, 24]
  ];
  cv.strokePoly(arm2, 1.8, alpha(C.goldDark, 210));
  // diamond at the inner elbow
  const d = [[34, 34], [42, 42], [34, 50], [26, 42]];
  cv.fillPoly(d, C.gold);
  cv.strokePoly(d, 1.6, C.ink, true);
  cv.fillPoly([[34, 36], [39, 42], [34, 42]], alpha(C.goldLight, 210));
  // round finials at the tips
  for (const [x, y] of [[14, 88], [88, 14]]) {
    cv.fillCircle(x, y, 4.4, C.gold);
    cv.strokeCircle(x, y, 4.4, 1.4, C.ink);
    cv.fillCircle(x - 1.2, y - 1.2, 1.4, alpha(C.goldLight, 200));
  }
  return cv;
}
function makeLeafOrnament() {
  const w = 48, h = 48;
  const cv = new Cv(w, h, 4);
  cv.fillEllipse(24, 24, 7, 17, 0.7, C.gold);
  cv.strokePoly([[14, 34], [22, 26], [24, 14], [28, 22], [26, 32]], 1.4, alpha(C.goldLight, 200));
  return cv;
}

/* ---------------------------------- build --------------------------------- */
console.log('Generating Quest UI art -> ' + OUT);
const sprites = {};
const reg = (name, cv) => { sprites[name] = cv; save(cv, name); };

reg('wood_panel', makeWoodPanel());
reg('wood_cap', makeWoodCap());
reg('parchment', makeParchment());
reg('parchment_inset', makeParchmentInset());
reg('gold_button', makeGoldButton());
reg('stone_button', makeStoneButton());
reg('row_select', makeRowSelect());
reg('chip', makeChip());
reg('rule_gold', makeRuleGold());
reg('rule_frame', makeRuleFrame());
reg('ribbon_banner', makeRibbonBanner());
reg('tag_ribbon', makeTagRibbon());
reg('medallion', makeMedallion());
reg('disc_parchment', makeDiscParchment());
reg('crest', makeCrest());
reg('icon_crown', iconCrown());
reg('icon_scroll', iconScroll());
reg('icon_coin', iconCoin());
reg('icon_sword', iconSword());
reg('icon_shield', iconShield());
reg('icon_herb', iconHerb());
reg('icon_skull', iconSkull());
reg('icon_gem', iconGem());
reg('icon_cart', iconCart());
reg('icon_paw', iconPaw());
reg('icon_map', iconMap());
reg('icon_hourglass', iconHourglass());
reg('icon_star', iconStar());
reg('icon_potion_red', potionIcon(col('#C8422F'), col('#7E1F18')));
reg('icon_potion_blue', potionIcon(col('#3E86C4'), col('#1E4A7E')));
reg('icon_helmet', iconHelmet());
reg('icon_armor', iconArmor());
reg('icon_boots', iconBoots());
reg('icon_gloves', iconGloves());
reg('icon_bow', iconBow());
reg('icon_staff', iconStaff());
reg('icon_dagger', iconDagger());
reg('icon_axe', iconAxe());
reg('icon_ring', iconRing());
reg('icon_amulet', iconAmulet());
reg('icon_book', iconBook());
reg('icon_key', iconKey());
reg('icon_barrel', iconBarrel());
reg('icon_bread', iconBread());
reg('icon_ore', iconOre());
reg('icon_cloth', iconCloth());
reg('slot_common', makeSlot('common'));
reg('slot_rare', makeSlot('rare'));
reg('slot_epic', makeSlot('epic'));
reg('slot_legendary', makeSlot('legendary'));
reg('plaque', makePlaque());
reg('crest_shop', makeShopCrest());
reg('glyph_minus', makeGlyphMinus());
reg('glyph_plus', makeGlyphPlus());
reg('badge_rosette', makeBadgeRosette());
reg('slot_empty', makeSlotEmpty());
reg('slot_equip', makeSlotEquip());
reg('slot_selected', makeSlotOverlay(C.gold, C.goldLight));
reg('slot_drop_ok', makeSlotOverlay(col('#4E9A6A'), col('#A8DDB8')));
reg('slot_drop_bad', makeSlotOverlay(col('#B5453C'), col('#F0A79C')));
reg('tooltip', makeTooltip());
reg('badge_equipped', makeBadgeEquipped());
reg('badge_lock', makeBadgeLock());
reg('badge_new', makeBadgeNew());
reg('sil_head', silHead());
reg('sil_chest', silChest());
reg('sil_legs', silLegs());
reg('sil_feet', silFeet());
reg('sil_hands', silHands());
reg('sil_weapon', silWeapon());
reg('sil_shield', silShield());
reg('sil_ring', silRing());
reg('sil_amulet', silAmulet());
reg('icon_backpack', iconBackpack());
reg('icon_pouch', iconPouch());
reg('icon_weight', iconWeight());
reg('icon_sort', iconSort());
reg('icon_filter', iconFilter());
reg('icon_lock', iconLock());
reg('icon_trash', iconTrash());
reg('icon_chest', iconChest());
reg('crest_bag', makeCrestBag());
reg('bar_frame', makeBarFrame());
reg('bar_track', makeBarTrack());
reg('bar_fill_hp', makeBarFill(col('#EE7A6C'), col('#C0392B'), col('#7E1F18')));
reg('bar_fill_hp_low', makeBarFill(col('#FF9A8C'), col('#D8392B'), col('#8E1F18')));
reg('bar_fill_mana', makeBarFill(col('#7FC0EE'), col('#2E7FC4'), col('#173F6E')));
reg('bar_fill_stamina', makeBarFill(col('#C4DC78'), col('#6FA23C'), col('#3B5A1E')));
reg('bar_fill_ghost', makeBarFill(col('#F6EBCF'), col('#D8C49A'), col('#9C8458')));
reg('bar_tick', makeBarTick());
reg('icon_heart', iconHeart());
reg('portrait_frame', makePortraitFrame());
reg('sil_portrait', silPortrait());
reg('level_badge', makeLevelBadge());
reg('vignette_hurt', makeVignetteHurt());
reg('buff_slot', makeBuffSlot());
reg('close_button', makeCloseButton());
reg('hud_button', makeHudButton());
reg('key_cap', makeKeyCap());
reg('check_box', makeCheckBox());
reg('check_mark', makeCheckMark());
reg('diamond', makeDiamond());
reg('chevron', makeChevron());
reg('close_x', makeCloseX());
reg('seal', makeSeal());
reg('progress_bg', makeProgressBg());
reg('progress_fill', makeProgressFill());
reg('shadow', makeShadow());
reg('vignette', makeVignette());
reg('corner_flourish', makeCornerFlourish());

/* ------------------------------ contact sheet ----------------------------- */
const names = Object.keys(sprites);
const cols = 8, cell = 132;
const rows = Math.ceil(names.length / cols);
const sheet = new Cv(cols * cell, rows * cell, 2);
sheet.fillRect(0, 0, cols * cell, rows * cell, col('#1E1812'));
for (let i = 0; i < names.length; i++) {
  const cv = sprites[names[i]];
  const cx = (i % cols) * cell + cell / 2, cy = Math.floor(i / cols) * cell + cell / 2;
  const k = Math.min(1, (cell - 26) / Math.max(cv.w, cv.h));
  const dw = cv.w * k, dh = cv.h * k;
  sheet.fillRoundRect(cx - cell / 2 + 6, cy - cell / 2 + 6, cell - 12, cell - 12, 8, col('#2A2118'));
  // scaled composite from RGBA
  const src = cv.rgba();
  for (let y = 0; y < Math.floor(dh); y++) {
    for (let x = 0; x < Math.floor(dw); x++) {
      const sx = Math.min(cv.w - 1, Math.floor((x / dw) * cv.w));
      const sy = Math.min(cv.h - 1, Math.floor((y / dh) * cv.h));
      const i2 = (sy * cv.w + sx) * 4;
      const a2 = src[i2 + 3] / 255;
      if (a2 > 0.02) {
        sheet.fillRect(cx - dw / 2 + x, cy - dh / 2 + y, 1, 1, [src[i2], src[i2 + 1], src[i2 + 2], a2 * 255]);
      }
    }
  }
  sheet.strokeRoundRect(cx - cell / 2 + 6, cy - cell / 2 + 6, cell - 12, cell - 12, 8, 1, col('#3E3326'));
}
fs.writeFileSync(path.join(SHEET_DIR, 'art_contact.png'), encodePNG(sheet.w, sheet.h, sheet.rgba()));
console.log('Contact sheet -> ' + path.join(SHEET_DIR, 'art_contact.png'));
console.log('Done: ' + names.length + ' sprites');
