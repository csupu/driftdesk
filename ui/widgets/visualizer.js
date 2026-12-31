import { wipe } from '../core.js';
export default { name: 'Music bars', about: 'Reacts to whatever the PC is playing', size: [2560, 210], defaults: { style: 'Bars', edge: 'Bottom', gap: 'Open middle' },
  settings: [{ key: 'style', label: 'Style', type: 'choice', options: ['Bars', 'Wave'] }, { key: 'edge', label: 'Grows from', type: 'choice', options: ['Bottom', 'Top', 'Left', 'Right'] }, { key: 'gap', label: 'Layout', type: 'choice', options: ['Open middle', 'Full width'] }],
  mount(root, { opts, on, frame, el }) {
    const c = el('canvas'), g = c.getContext('2d'); root.append(c); let to = Array(64).fill(0), v = [...to], col = '#fff', idle = 0;
    on('audio', b => { to = b; idle = 0; }); on('theme', t => { col = t.accent; idle = 0; });
    frame(() => {
      if (idle++ > 60) return; const side = opts.edge === 'Left' || opts.edge === 'Right', W = root.clientWidth, H = root.clientHeight, L = side ? H : W, D = side ? W : H;
      v = v.map((x, i) => x + (to[i] / 100 - x) * .6); wipe(c, W, H);
      g.save(); if (opts.edge === 'Top') { g.translate(0, H); g.scale(1, -1); } if (opts.edge === 'Left') { g.translate(W, 0); g.rotate(Math.PI / 2); } if (opts.edge === 'Right') { g.translate(0, H); g.rotate(-Math.PI / 2); }
      g.fillStyle = col; const open = opts.gap === 'Open middle', n = Math.floor(L / 9), at = i => { let f = i / (n - 1); f = open ? Math.abs(f - .5) * 2 : f; if (open) f = f < .1 ? null : 1 - (f - .1) / .9; if (f === null) return 0; const p = f * 63, k = Math.floor(p); return v[k] + ((v[k + 1] ?? v[k]) - v[k]) * (p - k); };
      if (opts.style === 'Bars') for (let i = 0; i < n; i++) { const h = at(i) * D * .95; if (h > 1) { g.globalAlpha = .85; g.fillRect(i * 9 + 1, D - h, 6, h); } }
      else { g.globalAlpha = .6; g.beginPath(); g.moveTo(0, D); for (let i = 0; i < n; i++) g.lineTo(i * L / (n - 1), D - at(i) * D * .9); g.lineTo(L, D); g.fill(); }
      g.restore(); }); } };
