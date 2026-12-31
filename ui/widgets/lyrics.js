export default { name: 'Lyrics', about: 'Time-synced lines from lrclib.net', size: [460, 300], defaults: { offset: 0 }, settings: [{ key: 'offset', label: 'Shift (tenths of a second)', type: 'range', min: -50, max: 50 }],
  mount(root, { opts, on, every, call, el }) {
    let m, at, key, lines = [], cur = -2;
    const draw = i => root.replaceChildren(...[-3, -2, -1, 0, 1, 2, 3].map(d => el('p' + (d ? '' : '.cur'), { style: { opacity: d ? 1 - Math.abs(d) * .24 : 1 } }, lines[i + d]?.text || '\u00a0')));
    on('media', async x => { m = x; at = Date.now(); const k = x?.title ? x.title + x.artist : ''; if (k === key) return; key = k; lines = []; cur = -2; root.replaceChildren(); if (!k) return;
      try { const r = await call('media.lyrics', { title: x.title, artist: x.artist, album: x.album }); if (key === k) lines = r.lines; } catch { /* offline or not found: stay empty */ } });
    every(150, () => { if (!lines.length) return; const p = m.pos + (m.playing ? (Date.now() - at) / 1000 : 0) - opts.offset / 10; let i = lines.findLastIndex(l => l.t <= p); if (i !== cur) draw(cur = i); }); } };
