import { call, on, el, btn, icon, config, save, applyTheme, toast, ago } from './core.js';
import { library } from './games.js';
import { agentPanel, SOURCES } from './agents.js';
import { scenes, designs, thumbs } from './scenes.js';
import { pinned, pan, drawMap } from './world.js';
import { modes } from './quality.js';
import { types, addWidget, usePreset, setQuality, tools, setEditing, mountWidget, mountAll, hits, editing } from './main.js';

const root = document.getElementById('panels');
let open = null, stop = [];
export const panelOpen = () => !!open;
export function closePanel() { stop.forEach(f => f()); stop = []; open = null; root.replaceChildren(); document.body.classList.remove('veiled'); hits(); }
export function openPanel(name, arg) {
  closePanel(); open = name;
  const p = el('aside.panel.' + name, { role: 'dialog', 'aria-label': name }); root.append(p);
  document.body.classList.toggle('veiled', ['launcher', 'wallpapers', 'games', 'map'].includes(name));
  P[name](p, arg); hits();
}
export const togglePanel = (name, want = open !== name) => want ? openPanel(name) : closePanel();
document.getElementById('veil').onclick = () => { closePanel(); call('ui.peek', { state: 'off' }); };
const live = (t, f) => stop.push(on(t, f));
const head = (title, ...extra) => el('div.head', {}, el('h2', {}, title), ...extra, btn('close', 'Close', () => { if (editing) setEditing(false); closePanel(); call('ui.peek', { state: 'off' }); }));
const range = (label, min, max, value, oninput) => { const o = el('output', {}, value); return el('label.row', {}, el('span', {}, label), el('input', { type: 'range', min, max, value, oninput: e => { o.textContent = e.target.value; oninput(+e.target.value); } }), o); };

/** Weather city: only what is typed is looked up, never where the PC is. */
const city = () => {
  const out = el('div.list'), q = el('input', { placeholder: config.weather?.place || 'Type your city', 'aria-label': 'Weather city', onkeydown: e => { if (e.key === 'Enter') find(); } });
  const pick = c => { config.weather = { place: c.place, lat: c.lat, lon: c.lon, metric: c.metric }; save(); q.value = ''; q.placeholder = c.place; out.replaceChildren(el('p.sub', {}, `Showing weather for ${c.place}, ${c.country ?? ''}`)); };
  const find = async () => { if (!q.value.trim()) return; try { const l = await call('weather.find', { name: q.value }); out.replaceChildren(...(l.length ? l.map(c => el('button', { onclick: () => pick(c) }, `${c.place}, ${c.country ?? ''}`)) : [el('p.empty', {}, 'No town by that name.')])); } catch (e) { toast(e.message); } };
  return el('div', {}, el('div.row', {}, q, el('button', { onclick: find }, 'Find')), out, el('p.sub', {}, 'Weather data by Open-Meteo.com, CC BY 4.0'));
};

const P = {
  // ---- shown once, on the first start
  welcome(p) {
    config.welcomed = true; save();
    p.append(head('Welcome to Driftdesk'), el('p', {}, 'Your widgets sit on the wallpaper, under your apps.'),
      el('h3', {}, 'Weather for which city?'), city(), el('p.sub', {}, 'You can skip this and set it later in Controls.'),
      el('h3', {}, 'Getting around'), el('p', {}, 'Ctrl+Alt+D brings Driftdesk in front of your apps and sends it back.'), el('p', {}, 'Ctrl+Alt+E lets you add, move and remove widgets.'), el('p', {}, 'Hold the right mouse button and drag to move around the infinite desktop.'), el('p', {}, 'Right-click the Driftdesk icon by the clock to change quality, start with Windows, or quit.'),
      el('p.sub', {}, 'The Weather widget sends the city’s position to open-meteo.com. The Lyrics widget sends song titles and artists to lrclib.net. Remove a widget to stop that.'),
      el('button.main', { onclick: () => { closePanel(); call('ui.peek', { state: 'off' }); } }, 'Start'));
  },

  // ---- app launcher
  async launcher(p) {
    const q = el('input', { placeholder: 'Search apps', 'aria-label': 'Search apps' }), list = el('div.apps');
    p.append(el('div.search', {}, icon('search'), q), list); q.focus();
    const apps = await call('apps.list'); let shown = [], sel = 0;
    const go = a => a && call('apps.launch', { id: a.id }).then(closePanel, e => toast(e.message));
    const draw = () => {
      const s = q.value.trim().toLowerCase();
      const rank = a => { const n = a.name.toLowerCase(); return n.startsWith(s) ? 0 : n.split(/\s+/).some(w => w.startsWith(s)) ? 1 : n.includes(s) ? 2 : 9; };
      shown = (s ? apps.filter(a => rank(a) < 9).sort((a, b) => rank(a) - rank(b)) : apps.filter(a => config.dock?.includes(a.name)).concat(apps.filter(a => !config.dock?.includes(a.name)))).slice(0, 8);
      sel = Math.min(sel, Math.max(shown.length - 1, 0));
      list.replaceChildren(...shown.map((a, i) => { const im = el('img', { alt: '' }); call('apps.icon', { id: a.id }).then(u => u && (im.src = u)); return el('button.app' + (i === sel ? '.on' : ''), { onclick: () => go(a) }, im, a.name); }));
      if (!shown.length) list.append(el('p.empty', {}, 'No app by that name.'));
      list.append(el('button.app', { onclick: () => call('apps.launch', { id: 'Flow Launcher' }).then(closePanel, e => toast(e.message)) }, 'Search files, the web and more in Flow Launcher'));
    };
    q.oninput = () => { sel = 0; draw(); };
    q.onkeydown = e => { if (e.key === 'ArrowDown') sel = Math.min(sel + 1, shown.length - 1); else if (e.key === 'ArrowUp') sel = Math.max(sel - 1, 0); else if (e.key === 'Enter') return go(shown[sel]); else return; e.preventDefault(); draw(); };
    draw();
  },

  // ---- games, from Playnite
  games(p) { library(p, { call, cover: 150, focus: true }); },

  // ---- the desktop map, large: click an area to go there
  map(p) {
    const m = el('div.mini');
    p.append(head('Desktop map', el('button', { onclick: () => { pan('home'); closePanel(); } }, 'Back to start')), el('div.fit', { onclick: closePanel }, m)); live('layout', () => drawMap(m));
  },

  // ---- agents: one tab per app
  agents(p) {
    const body = el('div.abody'), nav = el('div.tabs'); let stopTab = () => {};
    const show = s => { stopTab(); config.agentTab = s; save(); nav.replaceChildren(...['All', ...Object.keys(SOURCES)].map(k => el('button' + (k === s ? '.on' : ''), { onclick: () => show(k) }, k))); body.replaceChildren(); stopTab = agentPanel(body, { source: s, wide: true }); };
    stop.push(() => stopTab()); p.append(head('Agents', el('button', { onclick: () => call('orca.show') }, 'Open Orca')), nav, body); show(SOURCES[config.agentTab] ? config.agentTab : 'All');
  },

  // ---- moving wallpapers and colour designs
  designs(p) {
    const s = () => config.scene ?? {}, pics = thumbs(), body = el('div.ebody');
    const put = o => { config.scene = { ...s(), ...o }; applyTheme(); save(); };
    const draw = () => body.replaceChildren(el('div.gallery.designs', {}, Object.entries(designs).map(([n, d]) => el('button' + (s().design === n && s().kind ? '.on' : ''), { onclick: () => { config.theme = { ...config.theme, accent: 'auto', card: d.card, radius: d.radius, font: d.font }; put({ design: n, kind: d.kind, colors: [...d.colors] }); draw(); } }, el('img', { src: pics[n], alt: '' }), el('b', {}, n), el('small', {}, d.kind)))),
      s().kind ? el('div', {}, el('h3', {}, 'Make it yours'), el('label.row', {}, el('span', {}, 'Motion'), el('select', { onchange: e => put({ kind: e.target.value }) }, Object.keys(scenes).map(k => el('option', { selected: k === s().kind }, k)))),
        el('div.row', {}, el('span', {}, 'Colours'), ...s().colors.map((c, i) => el('input', { type: 'color', value: c, 'aria-label': ['Dark', 'Middle', 'Light'][i] + ' colour', onchange: e => { const colors = [...s().colors]; colors[i] = e.target.value; put({ colors }); } }))),
        range('Speed', 0, 300, s().speed ?? 100, v => put({ speed: v })), range('Sharpness', 30, 100, s().quality ?? 70, v => put({ quality: v })), range('Frames per second', 10, 60, s().fps ?? 30, v => put({ fps: v }))) : el('p.sub', {}, 'Pick one to start. It plays behind your icons and stops while an app fills the screen.'));
    p.append(head('Moving wallpapers', el('button', { onclick: () => { put({ kind: '' }); draw(); } }, 'Turn off'), el('button', { onclick: () => openPanel('wallpapers') }, 'More')), body); draw();
  },

  // ---- wallpapers
  async wallpapers(p) {
    const big = el('div.big'), rail = el('div.rail'), title = el('p.sub'); let kind = 'all', pick;
    p.append(big, title, rail);
    const w = await call('wall.list');
    const use = el('button.main', { onclick: async () => { use.disabled = true; try { await call('wall.set', { kind: pick.kind, path: pick.path }); if (config.scene?.kind) { config.scene.kind = ''; applyTheme(); save(); } toast(`Wallpaper: ${pick.title}`); } catch (e) { toast(e.message); } use.disabled = false; } }, 'Use this wallpaper');
    const choose = i => { pick = i; title.textContent = `${i.title} · ${i.kind === 'engine' ? 'Wallpaper Engine ' + i.type : 'picture'}`; big.replaceChildren(i.thumb ? el('img', { src: i.thumb, alt: i.title }) : i.title, use); rail.querySelectorAll('.on').forEach(n => n.classList.remove('on')); rail.querySelector(`[data-p="${CSS.escape(i.path)}"]`)?.classList.add('on'); };
    const draw = () => { const items = w.items.filter(i => kind === 'all' || i.kind === kind); rail.replaceChildren(...items.map(i => el('button', { 'data-p': i.path, title: i.title, onclick: () => choose(i) }, i.thumb ? el('img', { src: i.thumb, loading: 'lazy', alt: i.title }) : i.title))); if (items[0]) choose(items[0]); else big.replaceChildren('Put pictures in the wallpapers folder of this project.'); };
    const tab = (k, t) => el('button', { onclick: e => { kind = k; p.querySelectorAll('.tabs .on').forEach(n => n.classList.remove('on')); e.target.classList.add('on'); draw(); }, className: k === kind ? 'on' : '' }, t);
    p.append(el('div.tabs', {}, el('button', { onclick: () => openPanel('designs') }, 'Moving designs'), tab('all', 'All'), w.engine && tab('engine', 'Wallpaper Engine'), tab('image', 'Pictures'), w.engineRunning && ['pause', 'play', 'mute'].map(a => el('button', { onclick: () => call('wall.control', { act: a }).catch(e => toast(e.message)) }, a))));
    rail.onwheel = e => { rail.scrollLeft += e.deltaY; };
    draw();
  },

  // ---- quick controls
  async controls(p) {
    const vol = Math.round(await call('volume') * 100);
    const src = el('select', { onchange: e => { config.music = { ...config.music, source: e.target.value }; save(); } });
    live('media', m => { if (document.activeElement === src) return; const cur = config.music?.source ?? 'auto'; src.replaceChildren(...['auto', ...new Set([...(cur === 'auto' ? [] : [cur]), ...(m?.sources ?? [])])].map(s => el('option', { value: s, selected: s.toLowerCase() === cur.toLowerCase() }, s === 'auto' ? 'Whatever is playing' : s))); });
    const rain = el('div.list', {}, el('p.empty', {}, 'Looking for Rainmeter…'));
    const strip = el('button', { onclick: () => call('strip', { act: 'toggle' }) }); live('strip', s => { strip.textContent = s.on ? 'Turn scrolling windows off' : 'Turn scrolling windows on'; strip.className = s.on ? 'on' : ''; });
    const quality = el('div.list'), pick = () => quality.replaceChildren(...Object.entries(modes).map(([n, m]) => el('button' + (n === (config.quality ?? 'Full') ? '.on' : ''), { title: m.about, onclick: () => { setQuality(n); pick(); } }, `${n}: ${m.about}`))); pick();
    p.append(head('Controls'), el('h3', {}, 'Quality'), quality, el('h3', {}, 'Weather city'), city(), range('Volume', 0, 100, vol, v => call('volume', { set: v / 100 })), el('label.row', {}, el('span', {}, 'Music from'), src),
      el('label.row', {}, el('input', { type: 'checkbox', checked: config.barOverGames !== false, onchange: e => { config.barOverGames = e.target.checked; save(); } }), el('span', {}, 'Keep the top bar over full-screen games and video')),
      strip, el('p.sub', {}, 'Ctrl+Alt with the wheel or arrow keys scrolls. Up stacks a window into the column on its left, Down takes it out, W changes width.'),
      el('h3', {}, 'Rainmeter skins'), rain, el('button', { onclick: () => call('lock') }, 'Lock PC'));
    const draw = async () => {
      const r = await call('rain.list');
      if (!r.installed) return rain.replaceChildren(el('p.empty', {}, 'Rainmeter is not installed. Once it is, your skins show up here.'));
      rain.replaceChildren(...r.skins.map(s => el('button' + (s.active ? '.on' : ''), { onclick: async () => { await call('rain.bang', { bang: '!ToggleConfig', config: s.config, file: s.file }).catch(e => toast(e.message)); setTimeout(draw, 700); } }, `${s.config} / ${s.file}`)));
    };
    draw();
  },

  // ---- edit mode side panel
  edit(p) {
    const body = el('div.ebody');
    const tabs = {
      Widgets: () => el('div.gallery', {}, Object.entries(types).filter(([k]) => !(['orca', 'agents'].includes(k) && !tools.agents) && !(k === 'games' && !tools.games)).map(([k, t]) => el('button', { onclick: () => addWidget(k), title: t.about }, el('b', {}, t.name), el('small', {}, t.about)))),
      Look: () => { const t = config.theme ??= {}; const ch = f => v => { f(v); applyTheme(); save(); }; const a = Array.isArray(t.accent) ? t.accent : null;
        return el('div', {},
          el('label.row', {}, el('span', {}, 'Colour from wallpaper'), el('input', { type: 'checkbox', checked: !a, onchange: e => { t.accent = e.target.checked ? 'auto' : [195, 75, 64]; applyTheme(); save(); show('Look'); } })),
          a && [range('Hue', 0, 360, a[0], ch(v => a[0] = v)), range('Saturation', 0, 100, a[1], ch(v => a[1] = v)), range('Lightness', 30, 95, a[2], ch(v => a[2] = v))],
          range('Card darkness', 0, 95, t.card ?? 45, ch(v => t.card = v)), range('Corner radius', 0, 40, t.radius ?? 14, ch(v => t.radius = v)),
          el('label.row', {}, el('span', {}, 'Darken wallpaper'), el('input', { type: 'checkbox', checked: t.dim, onchange: e => { t.dim = e.target.checked; applyTheme(); save(); } })),
          el('label.row', {}, el('span', {}, 'Font'), el('select', { onchange: e => { t.font = e.target.value; applyTheme(); save(); } }, ['Segoe UI Variable Display', 'Bahnschrift', 'Yu Gothic UI', 'Consolas', 'Georgia'].map(f => el('option', { selected: f === t.font }, f))))); },
      Layouts: () => { const name = el('input', { placeholder: 'Name this layout' });
        return el('div', {}, el('div.list', {}, Object.keys(config.presets ?? {}).map(n => el('div.row', {}, el('button', { onclick: () => usePreset(n) }, n), btn('close', 'Delete layout ' + n, () => { delete config.presets[n]; save(); show('Layouts'); })))),
          el('div.row', {}, name, el('button.main', { onclick: () => { const n = name.value.trim(); if (!n) return name.focus(); (config.presets ??= {})[n] = structuredClone(config.widgets); save(); show('Layouts'); } }, 'Save current'))); },
    };
    const nav = el('div.tabs');
    const show = n => { nav.replaceChildren(...Object.keys(tabs).map(k => el('button' + (k === n ? '.on' : ''), { onclick: () => show(k) }, k)), el('button', { onclick: () => { setEditing(false); openPanel('designs'); } }, 'Moving wallpapers')); body.replaceChildren(tabs[n]()); };
    p.append(head('Edit desktop'), el('p.sub', {}, 'Drag a widget to move it, drag its corner to resize. Drag empty space to move around the infinite desktop.'), nav, body, el('button.main', { onclick: () => { setEditing(false); closePanel(); call('ui.peek', { state: 'off' }); } }, 'Done')); show('Widgets');
  },

  // ---- one widget's settings
  settings(p, w) {
    const t = types[w.type], o = { ...t.defaults, ...w.opts };
    const set = (k, v) => { w.opts = { ...w.opts, [k]: v }; save(); mountWidget(w); };
    const field = s => s.type === 'choice' ? el('label.row', {}, el('span', {}, s.label), el('select', { onchange: e => set(s.key, e.target.value) }, s.options.map(v => el('option', { selected: v === o[s.key] }, v))))
      : s.type === 'range' ? range(s.label, s.min, s.max, o[s.key], v => set(s.key, v))
      : s.type === 'check' ? el('label.row', {}, el('span', {}, s.label), el('input', { type: 'checkbox', checked: o[s.key], onchange: e => set(s.key, e.target.checked) }))
      : el('label.row.tall', {}, el('span', {}, s.label), el('textarea', { rows: s.rows ?? 2, onchange: e => set(s.key, e.target.value) }, o[s.key] ?? ''));
    p.append(el('div.head', {}, el('h2', {}, t.name), el('button', { onclick: () => openPanel('edit') }, 'Back')), ...(t.settings ?? []).map(field), el('label.row', {}, el('span', {}, 'Stays on screen'), el('input', { type: 'checkbox', checked: pinned(w), onchange: e => set('pin', e.target.checked) })), range('Opacity', 10, 100, o.opacity ?? 100, v => set('opacity', v)));
  },
};
