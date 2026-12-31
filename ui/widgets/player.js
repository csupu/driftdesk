import { btn, mmss } from '../core.js';
// Any player, through Windows' own media controls.
export default { name: 'Music player', about: 'Whatever is playing, with controls', size: [440, 140], interactive: true,
  mount(root, { on, every, call, el }) {
    let m, at = 0; const act = (a, pos) => call('media.cmd', { act: a, pos });
    const img = el('img', { alt: '' }), t = el('b'), a = el('small'), now = el('span'), end = el('span'), seek = el('input', { type: 'range', min: 0, max: 1000, value: 0, 'aria-label': 'Position', onchange: () => m?.len && act('seek', seek.value / 1000 * m.len) }), pp = el('span');
    root.append(el('div.card', {}, img, el('div.info', {}, el('div', {}, t, a), seek, el('div.ctl', {}, now, btn('prev', 'Previous', () => act('prev')), pp, btn('next', 'Next', () => act('next')), end))));
    let held = false; seek.onpointerdown = () => held = true; addEventListener('pointerup', () => held = false);
    const tick = () => { if (!m?.title) return; const p = Math.min(m.pos + (m.playing ? (Date.now() - at) / 1000 : 0), m.len || 1e9); now.textContent = mmss(p); if (!held) seek.value = m.len ? p / m.len * 1000 : 0; };
    let was; on('media', x => { m = x; at = Date.now(); t.textContent = x?.title || 'Nothing playing'; a.textContent = x?.title ? `${x.artist} · ${x.source}` : 'Start a song in any music app';
      if (img.src !== (x?.art ?? '')) x?.art ? img.src = x.art : img.removeAttribute('src'); end.textContent = x?.len ? mmss(x.len) : '';
      if (was !== !!x?.playing) { was = !!x?.playing; pp.replaceChildren(btn(was ? 'pause' : 'play', was ? 'Pause' : 'Play', () => act('toggle'))); } tick(); });
    every(500, tick); } };
