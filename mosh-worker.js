/* The mosher. Every frame is split into 16 pixel blocks. For each block it finds where the picture moved from and what changed.
   A normal player starts a new shot with a clean picture. Here the clean picture is held back, so the new shot's movement drags the old one. */
"use strict";
const B = 16, scratch = new Int16Array(384);
let W, H, bw, bh, prev, cur, out, old, mv, pmv, dirty = false, log = [], k = 0, first = 0, avg = 0, set = {}, phase = null;
const size = (w, h) => { W = w; H = h; bw = Math.ceil(W / B); bh = Math.ceil(H / B); const n = W * H * 1.5; prev = null; cur = new Uint8Array(n); out = new Uint8Array(n); old = new Uint8Array(n); mv = new Int8Array(bw * bh * 2); pmv = new Int8Array(bw * bh * 2); log = []; k = first = 0; dirty = false; phase = null; avg = 0; };

function toYuv(p, o) {
  const cw = W >> 1, u = W * H, v = u + (u >> 2);
  for (let i = 0, j = 0; i < u; i++, j += 4) o[i] = (77 * p[j] + 150 * p[j + 1] + 29 * p[j + 2]) >> 8;
  for (let y = 0, c = 0; y < H; y += 2) for (let x = 0, j = y * W * 4; x < W; x += 2, j += 8, c++) {
    const r = (p[j] + p[j + 4]) >> 1, g = (p[j + 1] + p[j + 5]) >> 1, b = (p[j + 2] + p[j + 6]) >> 1;
    o[u + c] = (((-43 * r - 85 * g + 128 * b) >> 8) + 128); o[v + c] = (((128 * r - 107 * g - 21 * b) >> 8) + 128);
  }
}
function toRgb(o, p) {
  const cw = W >> 1, U = W * H, V = U + (U >> 2);
  for (let y = 0, i = 0, j = 0; y < H; y++) { const c = (y >> 1) * cw; for (let x = 0; x < W; x++, i++, j += 4) {
    const l = o[i], u = o[U + c + (x >> 1)] - 128, v = o[V + c + (x >> 1)] - 128;
    p[j] = l + ((359 * v) >> 8); p[j + 1] = l - ((88 * u + 183 * v) >> 8); p[j + 2] = l + ((454 * u) >> 8); p[j + 3] = 255; } }
}
/* how different a block is from the last frame, shifted by dx, dy. Every other pixel is enough. */
function cost(x0, y0, dx, dy, best) {
  const x1 = Math.min(W, x0 + B), y1 = Math.min(H, y0 + B); if (x0 + dx < 0 || y0 + dy < 0 || x1 + dx > W || y1 + dy > H) return 1e9;
  let s = (Math.abs(dx) + Math.abs(dy)) * 2;
  for (let y = y0; y < y1; y += 2) { const a = y * W, b = (y + dy) * W + dx; for (let x = x0; x < x1; x += 2) { const d = cur[a + x] - prev[b + x]; s += d < 0 ? -d : d; } if (s >= best) return s; }
  return s;
}
function track() {
  let sum = 0, moved = 0, whole = 0; const t = pmv; pmv = mv; mv = t; const intra = new Uint8Array(bw * bh);
  for (let by = 0, i = 0; by < bh; by++) for (let bx = 0; bx < bw; bx++, i++) {
    const x = bx * B, y = by * B; let mx = 0, my = 0, best = cost(x, y, 0, 0, 1e9); const still = best;
    if (best > 190) {
      const go = (dx, dy) => { if (dx < -60 || dx > 60 || dy < -60 || dy > 60) return; const c = cost(x, y, dx, dy, best); if (c < best) { best = c; mx = dx; my = dy; } };
      if (bx) go(mv[i * 2 - 2], mv[i * 2 - 1]); if (by) { go(mv[(i - bw) * 2], mv[(i - bw) * 2 + 1]); if (bx + 1 < bw) go(mv[(i - bw + 1) * 2], mv[(i - bw + 1) * 2 + 1]); } go(pmv[i * 2], pmv[i * 2 + 1]);
      for (let r = 16; r >= 1; r >>= 1) for (let n = 0; n < (r > 4 ? 1 : 3); n++) { const cx = mx, cy = my; go(cx + r, cy); go(cx - r, cy); go(cx, cy + r); go(cx, cy - r); if (r > 2) { go(cx + r, cy + r); go(cx - r, cy - r); go(cx + r, cy - r); go(cx - r, cy + r); } if (mx === cx && my === cy) break; }
    }
    mv[i * 2] = mx; mv[i * 2 + 1] = my; if (best > 64 * 26) { intra[i] = 1; whole++; } sum += still; moved += Math.abs(mx) + Math.abs(my);
  }
  return { intra, diff: sum / (bw * bh * 64), moved: moved / (bw * bh), whole: whole / (bw * bh) };
}
/* what's left over after the movement, kept only for the blocks that need it */
function leftover(intra) {
  const list = [], q = 3 + set.damage * 3, cw = W >> 1, U = W * H, V = U + (U >> 2);
  for (let i = 0; i < bw * bh; i++) {
    const x0 = (i % bw) * B, y0 = (i / bw | 0) * B, dx = mv[i * 2], dy = mv[i * 2 + 1], r = scratch; let any = 0, n = 0; r.fill(0);
    const own = intra[i];
    for (let y = y0; y < y0 + B; y++) for (let x = x0; x < x0 + B; x++, n++) { if (x >= W || y >= H) continue; let d = cur[y * W + x]; if (!own) { d -= prev[(y + dy) * W + x + dx]; d = d > -q && d < q ? 0 : d; } r[n] = d; any |= d; }
    const hx = dx >> 1, hy = dy >> 1, ch = H >> 1;
    for (const P of [U, V]) for (let y = y0 >> 1; y < (y0 >> 1) + 8; y++) for (let x = x0 >> 1; x < (x0 >> 1) + 8; x++, n++) { if (x >= cw || y >= ch) continue; let d = cur[P + y * cw + x]; if (!own) { const sy = Math.max(0, Math.min(ch - 1, y + hy)), sx = Math.max(0, Math.min(cw - 1, x + hx)); d -= prev[P + sy * cw + sx]; d = d > -q && d < q ? 0 : d; } r[n] = d; any |= d; }
    if (any || own) list.push({ i, own, r: r.slice() });
  }
  return list;
}
/* push the picture we already have around with one frame's movement, then add what changed */
function apply(f) {
  const t = old; old = out; out = t; const cw = W >> 1, ch = H >> 1, U = W * H, V = U + (U >> 2), m = f.mv;
  for (let i = 0; i < bw * bh; i++) {
    const x0 = (i % bw) * B, y0 = (i / bw | 0) * B, dx = m[i * 2], dy = m[i * 2 + 1], w = Math.min(B, W - x0);
    for (let y = y0; y < Math.min(H, y0 + B); y++) { const s = Math.max(0, Math.min(H - 1, y + dy)) * W + Math.max(0, Math.min(W - w, x0 + dx)); out.set(old.subarray(s, s + w), y * W + x0); }
    const hx = dx >> 1, hy = dy >> 1, x2 = x0 >> 1, y2 = y0 >> 1, w2 = Math.min(8, cw - x2);
    for (const P of [U, V]) for (let y = y2; y < Math.min(ch, y2 + 8); y++) { const s = P + Math.max(0, Math.min(ch - 1, y + hy)) * cw + Math.max(0, Math.min(cw - w2, x2 + hx)); out.set(old.subarray(s, s + w2), P + y * cw + x2); }
  }
  for (const { i, own, r } of f.rest) {
    const x0 = (i % bw) * B, y0 = (i / bw | 0) * B; let n = 0;
    for (let y = y0; y < y0 + B; y++) for (let x = x0; x < x0 + B; x++, n++) if (x < W && y < H) { const j = y * W + x, a = own ? r[n] : out[j] + r[n]; out[j] = a < 0 ? 0 : a > 255 ? 255 : a; }
    for (const P of [U, V]) for (let y = y0 >> 1; y < (y0 >> 1) + 8; y++) for (let x = x0 >> 1; x < (x0 >> 1) + 8; x++, n++) if (x < cw && y < ch) { const j = P + y * cw + x, a = own ? r[n] : out[j] + r[n]; out[j] = a < 0 ? 0 : a > 255 ? 255 : a; }
  }
}
const at = (n) => log[Math.max(0, Math.min(log.length - 1, n - first))];
/* the stretch with the most movement in the last two seconds, or the one before it */
function strong(end, len, skip) {
  let best = -1, where = Math.max(first, end - len); for (let s = Math.max(first, end - 75 - skip); s + len <= end - skip; s++) { let t = 0; for (let j = s; j < s + len; j++) t += at(j).cut ? -99 : at(j).moved; if (t > best) { best = t; where = s; } } return where;
}
/* the same names and rules as the app, for the nine that only need the past */
function plan(style, start, reset, n, loop, beat) {
  const source = strong(start, loop, 0), other = strong(start, loop, loop * 2), back = Math.max(1, start - reset - 1);
  switch (style) {
    case "Drown": return (i) => source + Math.floor(i / beat) * 2 % loop;
    case "Stammer": { const r = Math.max(2, loop >> 1); return (i) => start + Math.floor(i / r); }
    case "Relapse": { const from = Math.max(reset + 1, start - Math.floor(beat)); return (i) => { const left = Math.max(1e-3, 1 - i / n), stage = Math.min(4, Math.floor(-Math.log2(left) + 1e-9)); return from + i % Math.max(1, Math.floor(beat / (1 << stage))); }; }
    case "Undertow": return (i) => start - 1 - i % back;
    case "Haunt": return (i) => back > 3 ? reset + 1 + i % back : source + i % loop;
    case "Pulse": return (i) => { const a = i % beat; return a < beat / 2 ? source + Math.floor(a) % Math.max(2, loop >> 1) : start + i; };
    case "Tide": { const span = Math.max(2, Math.min(Math.floor(2 * beat), back)), from = start - span; return (i) => { const a = i % (2 * span); return from + (a < span ? a : 2 * span - 1 - a); }; }
    case "Crowd": return (i) => i & 1 ? other + (i >> 1) % loop : start + i;
    default: return (i) => source + i % loop;
  }
}
function frame(px, time, fps) {
  toYuv(px, cur);
  if (!prev) { prev = new Uint8Array(cur); out.set(cur); toRgb(out, px); phase = null; return; }
  const t = track(), cut = t.diff > 14 && t.whole > .3 && t.diff > avg * 2.2; avg += (t.diff - avg) * .1;
  const f = { mv: new Int8Array(mv), rest: cut ? [] : leftover(t.intra), moved: t.moved, cut }; if (cut) f.mv.set(pmv);
  log.push(f); k++; while (log.length > 260) { log.shift(); first++; } const me = first + log.length - 1;
  const beat = 60 / set.bpm, span = set.every * 4 * beat, x = time - set.start, n = x < 0 ? -1 : Math.floor(x / span), into = x < 0 ? 0 : x - n * span, melt = Math.min(span, set.melt * 4 * beat);
  if (!phase || phase.n !== n) { phase = { n, reset: me, hold: 3 }; out.set(cur); dirty = false; }
  else if (n >= 0 && melt > 0 && into >= span - melt) {
    if (!phase.move) { phase.from = me; phase.move = plan(set.style, me, phase.reset, Math.max(1, Math.round(melt * fps)), Math.max(2, set.loop), Math.max(2, beat * fps)); }
    let j = Math.max(first, Math.min(me, Math.floor(phase.move(me - phase.from)))); if (at(j).cut) j = Math.max(first, j - 1); apply(at(j)); dirty = true;
  } else if (cut && me - phase.reset > phase.hold && set.smear > Math.random()) { apply(f); dirty = true; }
  else if (cut || !dirty) { out.set(cur); dirty = false; } else apply(f);
  prev.set(cur); toRgb(out, px);
}
onmessage = ({ data: d }) => {
  if (d.size) size(d.size[0], d.size[1]); if (d.set) set = d.set; if (d.reset) { prev = null; log = []; first = k = 0; dirty = false; phase = null; }
  if (d.px) { const t0 = performance.now(), px = new Uint8ClampedArray(d.px); frame(px, d.time, d.fps); postMessage({ px: d.px, id: d.id, ms: performance.now() - t0 }, [d.px]); }
};
