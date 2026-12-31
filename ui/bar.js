// The top bar. It runs in its own window (bar.html), so it can stay above apps while the desktop stays below them.
import { call, on, el, btn, sky, setConfig, applyTheme } from './core.js';

const togglePanel = panel => call('ui.toggle', { panel });

const ring = name => {
  const n = el('span.ring', { title: name }, el('i'), el('b', {}, '–'));
  return { n, set: v => { n.style.setProperty('--v', v); n.lastChild.textContent = Math.round(v); } };
};
function mountBar(root, tools) {
  const cpu = ring('CPU %'), gpu = ring('GPU %'), ram = ring('RAM %'), disk = ring('System drive %');
  const song = el('button.song', { onclick: () => call('media.cmd', { act: 'toggle' }), title: 'Play or pause' });
  const time = el('span.time'), wx = el('span'), strip = el('div.strip'), badge = el('em');
  const agents = btn('agents', 'Agents (Ctrl+Alt+A)', () => togglePanel('agents')); agents.append(badge);
  const games = btn('game', 'Games (Ctrl+Alt+G)', () => togglePanel('games')); agents.hidden = !tools.agents; games.hidden = !tools.games;
  root.append(
    el('div.l', {}, btn('search', 'Apps (Ctrl+Alt+F)', () => togglePanel('launcher')), btn('home', 'Map of the desktop', () => togglePanel('map')), strip),
    el('div.c', {}, cpu.n, gpu.n, ram.n, disk.n, song, time, wx),
    el('div.r', {}, agents, games, btn('picture', 'Wallpapers', () => togglePanel('wallpapers')), btn('control', 'Controls', () => togglePanel('controls')),
      btn('edit', 'Edit desktop (Ctrl+Alt+E)', () => togglePanel('edit'))));
  on('stats', s => { cpu.set(s.cpu); if (s.gpu) gpu.set(s.gpu.load); else gpu.n.hidden = true; ram.set(s.ram); const d = s.disks[0]; if (d) disk.set(d.used / d.total * 100); });
  on('media', m => { song.hidden = !m?.title; song.textContent = m?.title ? `${m.playing ? '▶' : '❚❚'}\uFE0E ${m.title} · ${m.artist}` : ''; });
  on('weather', w => { wx.textContent = w.data ? `${sky(w.data.current.weather_code)[1]} ${Math.round(w.data.current.temperature_2m)}°${w.metric ? 'C' : 'F'}` : ''; });
  on('orca', o => { const n = o.agents?.filter(a => a.state === 'blocked' || a.state === 'waiting').length ?? 0, k = o.agents?.filter(a => a.state === 'working').length ?? 0; badge.textContent = n || k || ''; badge.className = n ? 'need' : ''; });
  // The strip map: one block per window column, click to scroll there.
  on('strip', s => strip.replaceChildren(btn('columns', 'Scrolling windows on or off (Ctrl+Alt+S)', () => call('strip', { act: 'toggle' }), s.on ? '.on' : ''),
    ...s.cols.map((c, i) => el('button.col' + (i === s.focus ? '.on' : ''), { style: { width: 14 + c.width * 46 + 'px' }, title: c.titles.join('\n'), onclick: () => call('strip', { act: 'goto', arg: i }) }, c.apps[0]))));
  const tick = () => { const d = new Date(); time.textContent = `${d.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })} · ${d.toLocaleDateString([], { weekday: 'short', month: 'short', day: 'numeric' })}`; };
  tick(); setInterval(tick, 5000);
}

on('config', c => { setConfig(c); applyTheme(); });
Promise.all([call('config.get'), call('tools').catch(() => ({ agents: true, games: true }))]).then(([cfg, tools]) => { setConfig(cfg); applyTheme(); mountBar(document.getElementById('bar'), tools); });
