// Fantasy Kingdom - Save UI art generator (stylized medieval, shares the QuestUI pipeline)
// Run: node Tools/SaveUIArt/generate.mjs
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';

const OUT = 'D:/unity/FantasyKingdom/Unity/Assets/Resources/SaveUI/Art';
const SHEET_DIR = 'D:/WorkBuddy/2026-12-10-13-35-20/save-ui';
fs.mkdirSync(OUT, { recursive: true });
fs.mkdirSync(SHEET_DIR, { recursive: true });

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

/* ------------------------------ extra helpers ----------------------------- */
const OUTLINE = col('#241A12');
function iconCanvas() { return new Cv(96, 96, 4); }
function scalePts(pts, cx, cy, k) { return pts.map(p => [cx + (p[0] - cx) * k, cy + (p[1] - cy) * k]); }
function outlined(cv, pts, fill, ow = 3) { cv.fillPoly(pts, fill); cv.strokePoly(pts, ow, OUTLINE, true); }
function line(cv, x1, y1, x2, y2, w, c) { cv.strokePoly([[x1, y1], [x2, y2]], w, c); }

const rgbaCache = new WeakMap();
function srcRGBA(src) { let s = rgbaCache.get(src); if (!s) { s = src.rgba(); rgbaCache.set(src, s); } return s; }

// Bilinear, alpha weighted composite of a finished sprite onto another canvas.
function blit(dst, src, x, y, w, h, opacity = 1) {
  const s = srcRGBA(src), sw = src.w, sh = src.h;
  dst.forRect(x, y, w, h, (lx, ly, px, py) => {
    const u = clamp(((lx - x) / w) * sw - 0.5, 0, sw - 1), v = clamp(((ly - y) / h) * sh - 0.5, 0, sh - 1);
    const x0 = Math.floor(u), y0 = Math.floor(v), fx = u - x0, fy = v - y0;
    const x1 = Math.min(sw - 1, x0 + 1), y1 = Math.min(sh - 1, y0 + 1);
    const wts = [[(y0 * sw + x0) * 4, (1 - fx) * (1 - fy)], [(y0 * sw + x1) * 4, fx * (1 - fy)], [(y1 * sw + x0) * 4, (1 - fx) * fy], [(y1 * sw + x1) * 4, fx * fy]];
    let r = 0, g = 0, b = 0, a = 0;
    for (const [i, wt] of wts) { const al = s[i + 3] / 255; r += s[i] * al * wt; g += s[i + 1] * al * wt; b += s[i + 2] * al * wt; a += al * wt; }
    if (a <= 0.002) return;
    dst.blend(px, py, [r / a, g / a, b / a, a * 255 * opacity]);
  });
}
function glowOf(w, h, draw, sigma) { const g = new Cv(w, h, 2); draw(g); g.blur(sigma); return g; }

function rrPath(x, y, w, h, r, step = 2) {
  const pts = [];
  const arc = (cx, cy, a0, a1) => {
    const n = Math.max(4, Math.ceil((Math.abs(a1 - a0) * r) / step));
    for (let i = 0; i <= n; i++) { const a = a0 + ((a1 - a0) * i) / n; pts.push([cx + Math.cos(a) * r, cy + Math.sin(a) * r]); }
  };
  pts.push([x + r, y]); pts.push([x + w - r, y]); arc(x + w - r, y + r, -Math.PI / 2, 0);
  pts.push([x + w, y + h - r]); arc(x + w - r, y + h - r, 0, Math.PI / 2);
  pts.push([x + r, y + h]); arc(x + r, y + h - r, Math.PI / 2, Math.PI);
  pts.push([x, y + r]); arc(x + r, y + r, Math.PI, Math.PI * 1.5);
  pts.push([x + r, y]);
  return pts;
}
function dashedPath(cv, pts, width, c, dash, gap) {
  let acc = 0, seg = [], on = true, target = dash;
  const flush = () => { if (seg.length > 1) cv.strokePoly(seg, width, c); seg = []; };
  for (let i = 0; i < pts.length - 1; i++) {
    const [x1, y1] = pts[i], [x2, y2] = pts[i + 1];
    const len = Math.hypot(x2 - x1, y2 - y1);
    if (len <= 0) continue;
    let t = 0;
    while (t < len - 1e-6) {
      const stepLen = Math.min(target - acc, len - t);
      const a = [x1 + ((x2 - x1) * t) / len, y1 + ((y2 - y1) * t) / len];
      const b = [x1 + ((x2 - x1) * (t + stepLen)) / len, y1 + ((y2 - y1) * (t + stepLen)) / len];
      if (on) { if (seg.length === 0) seg.push(a); seg.push(b); }
      t += stepLen; acc += stepLen;
      if (acc >= target - 1e-6) { flush(); on = !on; acc = 0; target = on ? dash : gap; }
    }
  }
  flush();
}
function diamond(cv, cx, cy, r, base, light, ow = 1.6) {
  const pts = [[cx, cy - r], [cx + r, cy], [cx, cy + r], [cx - r, cy]];
  cv.fillPoly(pts, (lx, ly) => mix(light, base, smooth((ly - cy + r) / (2 * r))));
  if (ow > 0) cv.strokePoly(pts, ow, C.ink, true);
}
function stud(cv, x, y, r) {
  cv.fillCircle(x, y, r + 1.6, alpha(C.ink, 215));
  cv.fillCircle(x, y, r, (lx, ly) => mix(C.goldLight, C.goldDark, smooth((ly - y + r) / (2 * r))));
  cv.fillCircle(x - r * 0.3, y - r * 0.38, Math.max(0.8, r * 0.3), alpha([255, 250, 235], 170));
}
function tileFill(cv, x, y, w, h, r, top, bot, seed = 11) {
  cv.fillRoundRect(x, y, w, h, r, (lx, ly) => {
    const t = (ly - y) / h;
    const c = mix(top, bot, smooth(t));
    const n = (fbm(lx / 40, ly / 40, 4, seed) - 0.5) * 12;
    const grain = Math.sin(ly * 1.6 + fbm(lx / 20, ly / 32, 3, seed + 9) * 6) * 2.4;
    return [c[0] + n + grain, c[1] + n * 0.85 + grain, c[2] + n * 0.7 + grain, 255];
  });
}

/* ------------------------------- components ------------------------------- */
function panel(w, h, r, o = {}) {
  const { top = col('#3E2C1E'), bot = col('#1F1610'), trim = C.goldDark, trimLight = C.goldLight, studs = true, inset = 14, seed = 11, doubleTrim = true } = o;
  const cv = new Cv(w, h, 3);
  tileFill(cv, 0, 0, w, h, r, top, bot, seed);
  cv.fillRoundRect(6, 6, w - 12, h * 0.42, Math.max(3, r - 4), (lx, ly) => alpha([255, 246, 226], 20 * (1 - (ly - 6) / (h * 0.42))));
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, r, 3.4, C.ink);
  cv.strokeRoundRect(5, 5, w - 10, h - 10, Math.max(3, r - 2.5), 1.6, alpha(shade(C.woodLight, 0.35), 140));
  const tr = Math.max(3, r - inset * 0.5);
  cv.strokeRoundRect(inset, inset, w - inset * 2, h - inset * 2, tr, 2, alpha(trim, 215));
  if (doubleTrim) cv.strokeRoundRect(inset + 3, inset + 3, w - inset * 2 - 6, h - inset * 2 - 6, Math.max(2, tr - 2), 1, alpha(trimLight, 95));
  for (let i = 0; i < 4; i++) {
    const p = inset + 6 + i * 2;
    cv.strokeRoundRect(p, p, w - p * 2, h - p * 2, Math.max(2, tr - 4), 2.6, alpha(C.ink, 46 - i * 8));
  }
  if (studs) for (const [sx, sy] of [[inset + 2, inset + 2], [w - inset - 2, inset + 2], [inset + 2, h - inset - 2], [w - inset - 2, h - inset - 2]]) stud(cv, sx, sy, 4.6);
  return cv;
}
function plate(w, h, r, base, light, dark, goldRim) {
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, r, (lx, ly) => {
    const t = ly / h;
    let c = mix(light, base, smooth(t * 1.35));
    c = mix(c, dark, smooth((t - 0.62) / 0.38) * 0.85);
    const n = (fbm(lx / 24, ly / 24, 3, 91) - 0.5) * 7;
    return [c[0] + n, c[1] + n, c[2] + n, 255];
  });
  cv.fillRoundRect(5, 4, w - 10, h * 0.42, Math.max(2, r - 2), (lx, ly) => alpha([255, 250, 235], 34 - ((ly - 4) / (h * 0.42)) * 30));
  cv.strokeRoundRect(2, 2, w - 4, h - 4, Math.max(2, r - 1), 3, C.ink);
  cv.strokeRoundRect(5.5, 5.5, w - 11, h - 11, Math.max(2, r - 3), 1.4, alpha(C.goldLight, 120));
  cv.strokeRoundRect(4, h - 8, w - 8, 6, 3, 2, alpha(C.ink, 110));
  if (goldRim) cv.strokeRoundRect(9, 9, w - 18, h - 18, Math.max(2, r - 5), 1.2, alpha(C.goldDark, 70));
  return cv;
}
function roundPlate(w, base, light, dark, ring) {
  const cv = new Cv(w, w, 4);
  const cx = w / 2, cy = w / 2, r = w / 2 - 2;
  cv.fillCircle(cx, cy, r, C.ink);
  cv.fillCircle(cx, cy, r - 3, (lx, ly) => {
    const t = (ly - (cy - r)) / (2 * r);
    let c = mix(light, base, smooth(t * 1.2));
    c = mix(c, dark, smooth((t - 0.55) / 0.45) * 0.8);
    const n = (fbm(lx / 18, ly / 18, 3, 61) - 0.5) * 7;
    return [c[0] + n, c[1] + n, c[2] + n, 255];
  });
  cv.fillEllipse(cx, cy - r * 0.42, r * 0.72, r * 0.42, 0, alpha([255, 248, 232], 36));
  cv.strokeCircle(cx, cy, r - 6, 1.6, alpha(ring, 170));
  return cv;
}

function makeWindowPanel() { return panel(512, 384, 18, { inset: 16, seed: 11 }); }
function makeWindowHeader() {
  const cv = panel(512, 96, 14, { inset: 9, studs: false, seed: 21 });
  cv.fillRect(20, 72, 472, 2, alpha(C.goldDark, 210));
  cv.fillRect(20, 75.5, 472, 1, alpha(C.goldLight, 90));
  diamond(cv, 256, 74, 9, C.gold, C.goldLight);
  diamond(cv, 204, 74, 4.5, C.gold, C.goldLight, 1.2);
  diamond(cv, 308, 74, 4.5, C.gold, C.goldLight, 1.2);
  return cv;
}
function makeWindowFooter() {
  const cv = panel(512, 72, 14, { inset: 9, studs: false, seed: 27 });
  cv.fillRect(20, 20, 472, 2, alpha(C.goldDark, 200));
  cv.fillRect(20, 23.5, 472, 1, alpha(C.goldLight, 80));
  return cv;
}
function makeModalSmall() {
  const cv = panel(384, 224, 14, { inset: 12, studs: false, seed: 44 });
  diamond(cv, 192, 26, 8, col('#B44A42'), col('#E88E7C'));
  cv.fillRect(44, 44, 296, 1.4, alpha(C.goldDark, 150));
  return cv;
}
function makeTooltipBg() {
  const cv = new Cv(256, 128, 3);
  tileFill(cv, 2, 2, 252, 124, 8, col('#35271B'), col('#1B130D'), 71);
  cv.strokeRoundRect(2, 2, 252, 124, 8, 2.6, C.ink);
  cv.strokeRoundRect(6, 6, 244, 116, 6, 1.2, alpha(col('#8E7A55'), 170));
  return cv;
}
function makeBackdropDim() { const cv = new Cv(64, 64, 1); cv.fillRect(0, 0, 64, 64, col('#0A0705', 172)); return cv; }

function slotCard(variant) {
  const w = 384, h = 112, r = 10;
  const cv = new Cv(w, h, 3);
  const sel = variant === 'selected', empty = variant === 'empty';
  if (sel) blit(cv, glowOf(w, h, g => g.fillRoundRect(11, 11, w - 22, h - 22, r, alpha(C.gold, 165)), 6), 0, 0, w, h);
  tileFill(cv, 4, 4, w - 8, h - 8, r, empty ? col('#2B2018') : col('#44321F'), empty ? col('#17110C') : col('#231910'), 33);
  cv.fillRoundRect(8, 8, w - 16, h * 0.45, r - 3, (lx, ly) => alpha([255, 246, 226], 16 * (1 - (ly - 8) / (h * 0.45))));
  cv.strokeRoundRect(4, 4, w - 8, h - 8, r, 3, C.ink);
  if (empty) {
    dashedPath(cv, rrPath(13, 13, w - 26, h - 26, r - 4, 2), 1.6, alpha(col('#8E7A55'), 175), 9, 7);
  } else {
    cv.strokeRoundRect(9, 9, w - 18, h - 18, r - 3, sel ? 2.6 : 1.8, alpha(sel ? C.gold : C.goldDark, sel ? 255 : 205));
    cv.strokeRoundRect(11.5, 11.5, w - 23, h - 23, r - 4, 1, alpha(C.goldLight, sel ? 150 : 80));
  }
  if (sel) {
    const L = 22, o = 18;
    for (const [cx, cy, sx, sy] of [[o, o, 1, 1], [w - o, o, -1, 1], [o, h - o, 1, -1], [w - o, h - o, -1, -1]]) {
      const p = [[cx + sx * L, cy], [cx, cy], [cx, cy + sy * L]];
      cv.strokePoly(p, 3.6, C.ink);
      cv.strokePoly(p, 2, C.goldLight);
    }
  }
  return cv;
}
function thumbFrame(empty) {
  const w = 128, cv = new Cv(w, w, 3);
  cv.fillRoundRect(2, 2, w - 4, w - 4, 8, (lx, ly) => mix(col('#1C140E'), col('#0D0906'), smooth((ly - 2) / (w - 4))));
  for (let i = 0; i < 4; i++) cv.strokeRoundRect(7 + i * 2, 7 + i * 2, w - 14 - i * 4, w - 14 - i * 4, 6, 2.4, alpha(C.ink, 70 - i * 14));
  cv.strokeRoundRect(2, 2, w - 4, w - 4, 8, 2.8, alpha(C.goldDark, 235));
  cv.strokeRoundRect(4.6, 4.6, w - 9.2, w - 9.2, 6.6, 1, alpha(C.goldLight, 120));
  for (const [sx, sy] of [[11, 11], [w - 11, 11], [11, w - 11], [w - 11, w - 11]]) stud(cv, sx, sy, 2.6);
  if (empty) {
    dashedPath(cv, rrPath(24, 24, w - 48, w - 48, 5, 2), 1.6, alpha(col('#8E7A55'), 185), 8, 6);
    line(cv, 52, 64, 76, 64, 3, alpha(col('#8E7A55'), 195));
    line(cv, 64, 52, 64, 76, 3, alpha(col('#8E7A55'), 195));
  }
  return cv;
}
function makeDivider() {
  const cv = new Cv(256, 16, 4);
  const fade = lx => smooth(Math.min(lx, 256 - lx) / 90);
  cv.fillRect(0, 7, 256, 2, lx => alpha(C.gold, 205 * fade(lx)));
  cv.fillRect(0, 6, 256, 1, lx => alpha(C.goldLight, 90 * fade(lx)));
  diamond(cv, 128, 8, 6, C.gold, C.goldLight);
  cv.fillCircle(108, 8, 2, alpha(C.goldLight, 200));
  cv.fillCircle(148, 8, 2, alpha(C.goldLight, 200));
  return cv;
}
function makeTab(active) {
  const w = 160, h = 48;
  if (active) return plate(w, h, 8, C.gold, C.goldLight, C.goldDark, true);
  const cv = new Cv(w, h, 3);
  tileFill(cv, 2, 2, w - 4, h - 4, 8, col('#3A2A1D'), col('#1E150F'), 51);
  cv.strokeRoundRect(2, 2, w - 4, h - 4, 8, 2.6, C.ink);
  cv.strokeRoundRect(6, 6, w - 12, h - 12, 6, 1.2, alpha(C.goldDark, 120));
  return cv;
}

function makeButton(kind) {
  const w = 192, h = 64;
  if (kind === 'primary') return plate(w, h, 10, C.gold, C.goldLight, C.goldDark, true);
  if (kind === 'secondary') return plate(w, h, 10, col('#6A4628'), col('#8A5E38'), col('#3A2315'), true);
  if (kind === 'danger') return plate(w, h, 10, col('#8C2F2A'), col('#B44A42'), col('#561B18'), true);
  if (kind === 'ghost') return plate(w, h, 10, col('#4A4038'), col('#665A4E'), col('#2A231E'), false);
  const cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 10, (lx, ly) => {
    const c = mix(C.goldDark, mix(C.gold, C.goldDark, 0.5), smooth(ly / h));
    const n = (fbm(lx / 24, ly / 24, 3, 91) - 0.5) * 6;
    return [c[0] + n, c[1] + n, c[2] + n, 255];
  });
  for (let i = 0; i < 4; i++) cv.strokeRoundRect(6 + i * 2, 6 + i * 2, w - 12 - i * 4, h - 12 - i * 4, 8, 2.6, alpha(C.ink, 60 - i * 12));
  cv.strokeRoundRect(2, 2, w - 4, h - 4, 9, 3, C.ink);
  cv.strokeRoundRect(9, 9, w - 18, h - 18, 5, 1.2, alpha(C.goldLight, 70));
  return cv;
}
function makeBtnIcon() { return roundPlate(72, col('#6A4628'), col('#8A5E38'), col('#3A2315'), C.goldLight); }
function makeBtnClose() {
  const w = 56, cv = roundPlate(w, C.crimson, col('#B44A42'), col('#561B18'), C.goldLight), c = w / 2;
  cv.strokePoly([[c - 8, c - 8], [c + 8, c + 8]], 6.5, C.ink);
  cv.strokePoly([[c + 8, c - 8], [c - 8, c + 8]], 6.5, C.ink);
  cv.strokePoly([[c - 8, c - 8], [c + 8, c + 8]], 3.6, C.cream);
  cv.strokePoly([[c + 8, c - 8], [c - 8, c + 8]], 3.6, C.cream);
  return cv;
}

function makeBadgeAutosave() {
  const cv = new Cv(120, 40, 4);
  const pts = [[8, 6], [112, 6], [112, 30], [104, 34], [16, 34], [8, 30]];
  cv.fillPoly(pts, (lx, ly) => mix(col('#B44A42'), C.crimsonDark, smooth((ly - 6) / 28)));
  cv.strokePoly(pts, 2.2, OUTLINE, true);
  cv.strokePoly([[12, 10], [108, 10], [108, 28], [12, 28]], 1, alpha(C.goldLight, 150), true);
  cv.fillCircle(24, 19, 5, C.goldLight);
  cv.strokeCircle(24, 19, 5, 1.6, OUTLINE);
  return cv;
}
function makeBarTrack() {
  const w = 192, h = 24, cv = new Cv(w, h, 3);
  cv.fillRoundRect(0, 0, w, h, 6, (lx, ly) => mix(col('#17100B'), col('#0D0806'), smooth(ly / h)));
  cv.strokeRoundRect(1.5, 1.5, w - 3, h - 3, 5.5, 2.4, alpha(C.goldDark, 225));
  cv.strokeRoundRect(4, 4, w - 8, h - 8, 4, 1.2, alpha(C.ink, 150));
  return cv;
}
function makeBarFill(top, base, dark) {
  const w = 192, h = 24, cv = new Cv(w, h, 3);
  cv.fillRoundRect(4, 4, w - 8, h - 8, 4, (lx, ly) => {
    const t = (ly - 4) / (h - 8);
    let c = mix(top, base, smooth(t * 1.2));
    c = mix(c, dark, smooth((t - 0.6) / 0.4) * 0.8);
    return c;
  });
  cv.fillRoundRect(6, 5, w - 12, (h - 8) * 0.4, 3, alpha([255, 250, 235], 40));
  return cv;
}

/* ---------------------------------- icons --------------------------------- */
function bellGlyph(cv, cx, cy, k, fill, hi) {
  const P = (x, y) => [cx + (x - 48) * k, cy + (y - 48) * k];
  const body = [[48, 20], [59, 25], [63, 45], [71, 61], [25, 61], [33, 45], [37, 25]].map(p => P(p[0], p[1]));
  cv.fillPoly(body, fill);
  const clap = P(48, 68);
  cv.fillCircle(clap[0], clap[1], 5.5 * k, fill);
  const loop = P(48, 17);
  cv.strokeCircle(loop[0], loop[1], 4.2 * k, 2.4 * k, fill);
  if (hi) cv.fillPoly([[42, 26], [48, 25], [46, 55], [38, 55]].map(p => P(p[0], p[1])), hi);
}
function iconWaxSeal(broken) {
  const cv = iconCanvas();
  const pts = [];
  const N = 44;
  for (let i = 0; i < N; i++) {
    const a = (i / N) * Math.PI * 2;
    const rr = 38 + Math.sin(a * 5 + 0.6) * 3 + Math.sin(a * 9 + 1.7) * 1.6;
    pts.push([48 + Math.cos(a) * rr, 49 + Math.sin(a) * rr]);
  }
  cv.fillPoly(pts.map(p => [p[0] + 1.5, p[1] + 4]), alpha(C.ink, 130));
  cv.fillPoly(pts, (lx, ly) => {
    const d = Math.hypot(lx - 42, ly - 42) / 46;
    let c = mix(col('#D4554A'), col('#8C2F2A'), smooth(d));
    c = mix(c, col('#4E1714'), smooth((ly - 20) / 70) * 0.45);
    return c;
  });
  cv.strokePoly(pts, 2.4, OUTLINE, true);
  cv.strokeCircle(48, 49, 27, 2.4, alpha(col('#561B18'), 210));
  cv.strokeCircle(48, 49, 24.4, 1.1, alpha(col('#F0A797'), 130));
  bellGlyph(cv, 48, 50, 0.62, alpha(col('#5E1A17'), 235), alpha(col('#F0A797'), 110));
  cv.fillEllipse(35, 30, 12, 5.5, -0.5, alpha([255, 225, 210], 75));
  if (broken) {
    const crack = [[52, 12], [46, 28], [54, 40], [44, 54], [50, 68], [43, 86]];
    cv.strokePoly(crack, 3.4, alpha(col('#2A0D0B'), 225));
    cv.strokePoly(crack.map(p => [p[0] + 1.6, p[1]]), 1.4, alpha(col('#F6D0C4'), 190));
  }
  return cv;
}
function iconBell(dim) {
  const cv = iconCanvas();
  const light = dim ? col('#A0958A') : C.goldLight, base = dim ? col('#6E6257') : C.gold, dark = dim ? col('#3C342C') : C.goldDark;
  cv.strokeCircle(48, 18, 6.5, 5.4, OUTLINE);
  cv.strokeCircle(48, 18, 6.5, 3, base);
  const body = [[48, 21], [60, 26], [64, 47], [72, 63], [24, 63], [32, 47], [36, 26]];
  cv.fillPoly(scalePts(body, 48, 46, 1.12), OUTLINE);
  cv.fillPoly(body, (lx, ly) => mix(light, dark, smooth((ly - 22) / 42)));
  cv.strokePoly(body, 2.6, OUTLINE, true);
  cv.fillRect(25, 57, 46, 6.5, base);
  cv.strokePoly([[25, 57], [71, 57], [71, 63.5], [25, 63.5]], 2.2, OUTLINE, true);
  cv.fillCircle(48, 71, 6.6, OUTLINE);
  cv.fillCircle(48, 71, 4.6, dark);
  cv.fillPoly([[41, 28], [47, 27], [45, 54], [38, 54]], alpha([255, 255, 255], dim ? 40 : 85));
  return cv;
}
function iconQuill() {
  const cv = iconCanvas();
  const vane = [[78, 12], [62, 20], [44, 40], [34, 60], [38, 62], [52, 54], [68, 38]];
  cv.strokePoly([[80, 10], [30, 76]], 3.6, OUTLINE);
  cv.strokePoly([[80, 10], [30, 76]], 1.8, col('#C9B48A'));
  cv.fillPoly(vane, (lx, ly) => mix(col('#F7EBD0'), col('#C9B48A'), smooth((ly - 12) / 50)));
  cv.strokePoly(vane, 2.4, OUTLINE, true);
  for (let i = 0; i < 4; i++) line(cv, 70 - i * 9, 22 + i * 9, 62 - i * 9, 30 + i * 9, 1.2, alpha(col('#8E7A55'), 165));
  cv.fillPoly([[30, 76], [24, 84], [33, 80]], OUTLINE);
  cv.fillRoundRect(12, 72, 24, 16, 3, col('#2E6C77'));
  cv.strokePoly([[12, 72], [36, 72], [36, 88], [12, 88]], 2.2, OUTLINE, true);
  cv.fillRect(15, 75, 18, 2.4, alpha(col('#7FC0CE'), 160));
  return cv;
}
function iconScroll() {
  const cv = iconCanvas();
  cv.fillRect(26, 20, 44, 56, C.parchmentLight);
  cv.strokePoly([[26, 20], [70, 20], [70, 76], [26, 76]], 3, OUTLINE, true);
  cv.fillCircle(24, 22, 8, C.parchmentDark); cv.strokeCircle(24, 22, 8, 3, OUTLINE);
  cv.fillCircle(72, 74, 8, C.parchmentDark); cv.strokeCircle(72, 74, 8, 3, OUTLINE);
  for (let i = 0; i < 5; i++) cv.fillRect(34, 32 + i * 8, 28 - (i % 2) * 8, 2.4, alpha(col('#7A5B33'), 190));
  cv.fillRect(44, 76, 12, 12, C.crimson);
  cv.fillPoly([[44, 88], [50, 83], [56, 88]], OUTLINE);
  return cv;
}
function iconHourglass() {
  const cv = iconCanvas();
  cv.fillRoundRect(26, 12, 44, 8, 3, C.wood); cv.strokePoly([[26, 12], [70, 12], [70, 20], [26, 20]], 2.4, OUTLINE, true);
  cv.fillRoundRect(26, 76, 44, 8, 3, C.wood); cv.strokePoly([[26, 76], [70, 76], [70, 84], [26, 84]], 2.4, OUTLINE, true);
  const glass = [[32, 20], [64, 20], [50, 48], [64, 76], [32, 76], [46, 48]];
  cv.fillPoly(glass, alpha(col('#BFE3E8'), 95));
  cv.strokePoly(glass, 2.6, OUTLINE, true);
  cv.fillPoly([[35, 24], [61, 24], [48, 44]], col('#E4C98A'));
  cv.fillPoly([[48, 54], [58, 76], [38, 76]], col('#D9B570'));
  cv.fillPoly([[48, 46], [52, 54], [44, 54]], col('#E4C98A'));
  cv.fillPoly([[40, 22], [46, 22], [48, 40]], alpha([255, 255, 255], 110));
  return cv;
}
function iconClock() {
  const cv = iconCanvas();
  cv.fillCircle(48, 48, 37, OUTLINE);
  cv.fillCircle(48, 48, 34, (lx, ly) => mix(C.parchmentLight, C.parchmentDark, smooth((ly - 14) / 68)));
  cv.strokeCircle(48, 48, 28, 2, alpha(col('#8E6B3F'), 185));
  for (let i = 0; i < 12; i++) {
    const a = (i * Math.PI) / 6;
    line(cv, 48 + Math.cos(a) * 24, 48 + Math.sin(a) * 24, 48 + Math.cos(a) * 28.5, 48 + Math.sin(a) * 28.5, i % 3 === 0 ? 2.4 : 1.2, alpha(col('#6B4A26'), 205));
  }
  line(cv, 48, 48, 48, 29, 3.4, OUTLINE);
  line(cv, 48, 48, 62, 54, 3.4, OUTLINE);
  cv.fillCircle(48, 48, 4.2, C.crimson);
  return cv;
}
function iconMapMarker() {
  const cv = iconCanvas();
  const pin = [[48, 88], [30, 52], [26, 38], [32, 22], [48, 14], [64, 22], [70, 38], [66, 52]];
  cv.fillPoly(scalePts(pin, 48, 50, 1.08), OUTLINE);
  cv.fillPoly(pin, (lx, ly) => mix(col('#4E97A3'), C.tealDark, smooth((ly - 14) / 74)));
  cv.strokePoly(pin, 2.6, OUTLINE, true);
  cv.fillCircle(48, 38, 12.5, OUTLINE);
  cv.fillCircle(48, 38, 9.5, (lx, ly) => mix(C.goldLight, C.gold, smooth((ly - 29) / 18)));
  return cv;
}
function iconTrash() {
  const cv = iconCanvas();
  cv.fillPoly([[26, 30], [70, 30], [65, 82], [31, 82]], (lx, ly) => mix(C.woodLight, C.woodDark, smooth((ly - 30) / 52)));
  cv.strokePoly([[26, 30], [70, 30], [65, 82], [31, 82]], 2.8, OUTLINE, true);
  cv.fillRoundRect(22, 22, 52, 9, 3, C.wood);
  cv.strokePoly([[22, 22], [74, 22], [74, 31], [22, 31]], 2.6, OUTLINE, true);
  cv.fillRoundRect(42, 15, 12, 8, 2, C.woodDark);
  cv.strokePoly([[42, 15], [54, 15], [54, 23], [42, 23]], 2.2, OUTLINE, true);
  for (const x of [38, 48, 58]) line(cv, x, 35, x - (x - 48) * 0.12, 78, 1.4, alpha(C.ink, 120));
  line(cv, 38, 44, 58, 68, 5.2, C.crimson);
  line(cv, 58, 44, 38, 68, 5.2, C.crimson);
  return cv;
}
function iconLock() {
  const cv = iconCanvas();
  const shackle = [[34, 44], [34, 30], [40, 22], [48, 19], [56, 22], [62, 30], [62, 44]];
  cv.strokePoly(shackle, 9, OUTLINE);
  cv.strokePoly(shackle, 5.4, C.steelDark);
  cv.fillRoundRect(26, 42, 44, 36, 6, (lx, ly) => mix(C.goldLight, C.goldDark, smooth((ly - 42) / 36)));
  cv.strokeRoundRect(26, 42, 44, 36, 6, 2.8, OUTLINE);
  cv.fillCircle(48, 56, 5, OUTLINE);
  cv.fillRect(46, 58, 4, 10, OUTLINE);
  return cv;
}
function iconPlus() {
  const cv = iconCanvas();
  cv.fillCircle(48, 48, 34, OUTLINE);
  cv.fillCircle(48, 48, 31, (lx, ly) => mix(col('#8A5E38'), col('#3A2315'), smooth((ly - 17) / 62)));
  cv.strokeCircle(48, 48, 26, 1.6, alpha(C.goldLight, 150));
  cv.fillRoundRect(43, 28, 10, 40, 3, C.cream);
  cv.fillRoundRect(28, 43, 40, 10, 3, C.cream);
  return cv;
}
function iconCheck() {
  const cv = iconCanvas();
  cv.fillCircle(48, 48, 34, OUTLINE);
  cv.fillCircle(48, 48, 31, (lx, ly) => mix(col('#6FA23C'), col('#3B5A1E'), smooth((ly - 17) / 62)));
  cv.strokeCircle(48, 48, 26, 1.6, alpha(col('#C4DC78'), 160));
  cv.strokePoly([[30, 49], [43, 62], [67, 35]], 9, OUTLINE);
  cv.strokePoly([[30, 49], [43, 62], [67, 35]], 5.4, C.cream);
  return cv;
}
function iconWarning() {
  const cv = iconCanvas();
  const tri = [[48, 12], [86, 78], [10, 78]];
  cv.fillPoly(scalePts(tri, 48, 56, 1.1), OUTLINE);
  cv.fillPoly(tri, (lx, ly) => mix(col('#F6D98F'), col('#D99A2B'), smooth((ly - 12) / 66)));
  cv.strokePoly(tri, 3, OUTLINE, true);
  cv.fillRoundRect(44, 30, 8, 26, 3, OUTLINE);
  cv.fillCircle(48, 66, 4.6, OUTLINE);
  return cv;
}

/* -------------------------------- register -------------------------------- */
const sprites = {};
function reg(name, cv) { sprites[name] = cv; save(cv, name); }

reg('window_panel', makeWindowPanel());
reg('window_header', makeWindowHeader());
reg('window_footer', makeWindowFooter());
reg('modal_small', makeModalSmall());
reg('tooltip_bg', makeTooltipBg());
reg('backdrop_dim', makeBackdropDim());
reg('slot_card', slotCard('normal'));
reg('slot_card_selected', slotCard('selected'));
reg('slot_card_empty', slotCard('empty'));
reg('thumb_frame', thumbFrame(false));
reg('thumb_frame_empty', thumbFrame(true));
reg('divider_gold', makeDivider());
reg('tab_active', makeTab(true));
reg('tab_idle', makeTab(false));
reg('btn_primary', makeButton('primary'));
reg('btn_secondary', makeButton('secondary'));
reg('btn_danger', makeButton('danger'));
reg('btn_ghost', makeButton('ghost'));
reg('btn_primary_pressed', makeButton('pressed'));
reg('btn_icon', makeBtnIcon());
reg('btn_close', makeBtnClose());
reg('badge_autosave', makeBadgeAutosave());
reg('bar_track', makeBarTrack());
reg('bar_fill_gold', makeBarFill(col('#F6D98F'), col('#D9A445'), col('#8E6220')));
reg('icon_wax_seal', iconWaxSeal(false));
reg('icon_seal_broken', iconWaxSeal(true));
reg('icon_bell', iconBell(false));
reg('icon_bell_dim', iconBell(true));
reg('icon_quill', iconQuill());
reg('icon_scroll', iconScroll());
reg('icon_hourglass', iconHourglass());
reg('icon_clock', iconClock());
reg('icon_map_marker', iconMapMarker());
reg('icon_trash', iconTrash());
reg('icon_lock', iconLock());
reg('icon_plus', iconPlus());
reg('icon_check', iconCheck());
reg('icon_warning', iconWarning());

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
  blit(sheet, cv, cx - dw / 2, cy - dh / 2, dw, dh);
  sheet.strokeRoundRect(cx - cell / 2 + 6, cy - cell / 2 + 6, cell - 12, cell - 12, 8, 1, col('#3E3326'));
}
fs.writeFileSync(path.join(SHEET_DIR, 'art_contact.png'), encodePNG(sheet.w, sheet.h, sheet.rgba()));
fs.writeFileSync(path.join(SHEET_DIR, 'save-ui-manifest.json'), JSON.stringify(names.map(n => ({ name: n, width: sprites[n].w, height: sprites[n].h })), null, 2));
console.log('Contact sheet -> ' + path.join(SHEET_DIR, 'art_contact.png'));
console.log('Done: ' + names.length + ' sprites');
