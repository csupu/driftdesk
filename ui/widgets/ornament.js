// Dot-matrix 3D shapes that turn slowly and pulse with the bass.
import { wipe } from '../core.js';
const R = Math.random, shapes = {
  Heart: () => { for (;;) { const x = R() * 2.6 - 1.3, y = R() * 2.6 - 1.3, z = R() * 1.4 - .7, a = x * x + 2.25 * z * z + y * y - 1, f = a ** 3 - x * x * y ** 3 - .1125 * z * z * y ** 3; if (f < 0 && f > -.09) return [x * .8, -y * .8, z * .8]; } },
  Planet: () => { const t = R() * 6.283; if (R() < .3) { const r = 1.25 + R() * .3; return [Math.cos(t) * r * .72, Math.sin(t) * r * .2, Math.sin(t) * r * .72]; } const u = R() * 2 - 1, s = Math.sqrt(1 - u * u); return [Math.cos(t) * s * .62, u * .62, Math.sin(t) * s * .62]; },
  Jellyfish: () => { const t = R() * 6.283; if (R() < .5) { const u = R(), s = Math.sqrt(1 - u * u); return [Math.cos(t) * s * .62, -u * .55 - .25, Math.sin(t) * s * .62]; } const k = Math.round(t / 6.283 * 9) / 9 * 6.283, y = R() * 1.15; return [Math.cos(k) * .48 * (1 - y * .35) + Math.sin(y * 7 + k) * .06, y - .25, Math.sin(k) * .48 * (1 - y * .35)]; } };
export default { name: 'Ornament', about: 'Turning heart, planet or jellyfish', size: [260, 280], defaults: { shape: 'Jellyfish' }, settings: [{ key: 'shape', label: 'Shape', type: 'choice', options: Object.keys(shapes) }],
  mount(root, { opts, on, frame, el }) { const c = el('canvas'), g = c.getContext('2d'), p = Array.from({ length: 1500 }, shapes[opts.shape]); root.append(c); let col = '#fff', bass = 0, b = 0;
    on('theme', t => col = t.accent); on('audio', a => bass = (a[2] + a[3] + a[4] + a[5]) / 400);
    frame(t => { b += (bass - b) * .2; const W = root.clientWidth, H = root.clientHeight, k = Math.min(W, H) * .42 * (1 + b * .12), s = Math.sin(t / 2600), q = Math.cos(t / 2600); wipe(c, W, H); g.fillStyle = col;
      for (const [x, y, z] of p) { const X = x * q + z * s, Z = z * q - x * s; g.globalAlpha = .25 + (Z + 1) * .33; g.fillRect(W / 2 + X * k, H / 2 + (y + (opts.shape === 'Jellyfish' ? Math.sin(t / 900) * .05 : 0)) * k, 1.6, 1.6); } }); } };
