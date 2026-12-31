// Shared plumbing: messages to and from the Windows side, DOM helper, config, theme.
import { designs } from './scenes.js';
const host = window.chrome.webview;
const waiting = new Map(), subs = new Map(), last = new Map();
let seq = Date.now() * 1000; // never reuses an id from before a reload, whose replies can still arrive

/** Run a command on the Windows side. Rejects with a readable message. */
export const call = (cmd, args = {}) => new Promise((ok, no) => {
  waiting.set(++seq, { ok, no });
  host.postMessage({ id: seq, cmd, args });
});

/** Listen for live data: stats, media, audio, weather, orca, strip, wallpaper, theme, config, push:<channel>.
 *  Replays the latest value at once. Returns a function that stops listening. */
export function on(type, fn) {
  if (!subs.has(type)) subs.set(type, new Set());
  subs.get(type).add(fn);
  if (last.has(type)) fn(last.get(type));
  return () => subs.get(type).delete(fn);
}
export function emit(type, data) {
  last.set(type, data);
  for (const fn of subs.get(type) ?? []) try { fn(data); } catch (e) { report(e); }
}
host.addEventListener('message', ({ data: m }) => {
  if (m.type !== 'reply') return emit(m.type, m.data);
  const w = waiting.get(m.id); if (!w) return; waiting.delete(m.id);
  m.data.ok ? w.ok(m.data.result) : w.no(new Error(m.data.error));
});

export const report = e => call('ui.log', { text: String(e?.stack ?? e) }).catch(() => {});
addEventListener('error', e => report(e.error ?? e.message));
addEventListener('unhandledrejection', e => { report(e.reason); toast(e.reason?.message ?? e.reason); });

let toastTimer;
export function toast(text) {
  const t = document.getElementById('toast');
  t.textContent = text; t.classList.add('on');
  clearTimeout(toastTimer); toastTimer = setTimeout(() => t.classList.remove('on'), 4500);
}

/** el('div.card', {onclick, title}, child, 'text'): strings always become text, never HTML. */
export function el(tag, props = {}, ...kids) {
  const [name, ...cls] = tag.split('.');
  const n = document.createElement(name || 'div');
  if (cls.length) n.className = cls.join(' ');
  for (const [k, v] of Object.entries(props ?? {})) {
    if (v == null || v === false) continue;
    if (k === 'style') Object.assign(n.style, v);
    else if (k.startsWith('on') || k in n) n[k] = v;
    else n.setAttribute(k, v);
  }
  n.append(...kids.flat().filter(k => k != null && k !== false));
  return n;
}

const PATHS = {
  game: 'M7 7h10a5 5 0 015 5c0 3-1 6-3 6-1.600 0-2.500-2-4-2H9c-1.500 0-2.400 2-4 2-2 0-3-3-3-6a5 5 0 015-5zm0 2.500V11H5.500v1.500H7V14h1.500v-1.500H10V11H8.500V9.500zM16 10a1.200 1.200 0 100 2.400 1.200 1.200 0 000-2.400z', home: 'M12 4l9 8h-2.500v8H14v-5h-4v5H5.500v-8H3z',
  play: 'M8 5v14l11-7z', pause: 'M7 5h4v14H7zM13 5h4v14h-4z', next: 'M6 5l9 7-9 7zM16 5h2v14h-2z', prev: 'M18 5l-9 7 9 7zM6 5h2v14H6z',
  search: 'M10 4a6 6 0 104 10.5l5 5 1.5-1.5-5-5A6 6 0 0010 4zm0 2a4 4 0 110 8 4 4 0 010-8z', edit: 'M4 16.5V20h3.5L18 9.5 14.5 6zM16 4.5L19.5 8l1.2-1.200a1 1 0 000-1.400l-2.1-2.100a1 1 0 00-1.4 0z',
  agents: 'M12 2a2 2 0 011 3.700V7h4a3 3 0 013 3v7a3 3 0 01-3 3H7a3 3 0 01-3-3v-7a3 3 0 013-3h4V5.700A2 2 0 0112 2zM8.5 11.5a1.5 1.5 0 100 3 1.5 1.5 0 000-3zm7 0a1.5 1.5 0 100 3 1.5 1.5 0 000-3z',
  picture: 'M4 5h16v14H4zm2 2v8l4-4 3 3 2-2 3 3V7zm9 1.5a1.5 1.5 0 110 3 1.5 1.5 0 010-3z', columns: 'M3 5h5v14H3zm7 0h7v14h-7zm9 0h2v14h-2z', control: 'M4 7h9v2H4zm13 0h3v2h-3zm-3-1.5h2v5h-2zM4 15h3v2H4zm7 0h9v2h-9zm-3-1.5h2v5H8z',
  close: 'M6 7.400L7.4 6 12 10.6 16.6 6 18 7.4 13.4 12l4.6 4.6-1.4 1.400L12 13.4 7.4 18 6 16.6 10.6 12z', plus: 'M11 5h2v6h6v2h-6v6h-2v-6H5v-2h6z', send: 'M3 20l18-8L3 4v6l12 2-12 2z', cog: 'M10.5 3h3l.5 2.3 1.8.8 2-1.3 2.1 2.1-1.3 2 .8 1.8 2.3.5v3l-2.3.5-.8 1.8 1.3 2-2.1 2.1-2-1.3-1.8.8-.5 2.300h-3l-.5-2.3-1.8-.8-2 1.3-2.1-2.1 1.3-2-.8-1.800L2.3 13.5v-3l2.3-.5.8-1.8-1.3-2 2.1-2.1 2 1.3 1.8-.8zM12 9a3 3 0 100 6 3 3 0 000-6z',
};
export function icon(name) {
  const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg'), p = document.createElementNS(s.namespaceURI, 'path');
  s.setAttribute('viewBox', '0 0 24 24'); s.classList.add('i'); s.setAttribute('aria-hidden', 'true'); p.setAttribute('d', PATHS[name]); s.append(p);
  return s;
}
export const btn = (ic, label, onclick, cls = '') => el('button.ib' + cls, { onclick, title: label, 'aria-label': label }, icon(ic));

/** Size a canvas to w by h and clear it. Setting the size every frame would allocate a new picture each time. */
export const wipe = (c, w, h) => { if (c.width !== w || c.height !== h) { c.width = w; c.height = h; } else c.getContext('2d').clearRect(0, 0, w, h); };
export const pad = n => String(n).padStart(2, '0');
export const mmss = s => `${Math.floor(s / 60)}:${pad(Math.floor(s % 60))}`;
export const ago = ms => { const m = (Date.now() - ms) / 6e4; return m < 1 ? 'now' : m < 60 ? `${m | 0}m` : m < 1440 ? `${m / 60 | 0}h` : `${m / 1440 | 0}d`; };
const WMO = [[0, 'Clear', '☀'], [2, 'Partly cloudy', '⛅'], [3, 'Overcast', '☁'], [48, 'Fog', '🌫'], [57, 'Drizzle', '🌦'], [67, 'Rain', '🌧'], [77, 'Snow', '❄'], [82, 'Showers', '🌧'], [86, 'Snow showers', '🌨'], [99, 'Thunderstorm', '⛈']];
/** Weather code to [label, glyph]. The glyph is drawn as plain text so it takes the theme colour. */
export const sky = c => { const w = WMO.find(x => c <= x[0]) ?? WMO[2]; return [w[1], w[2] + '\uFE0E']; };

// ---- config
export let config = {};
export const setConfig = c => { config = c; };
let saveTimer;
export function save() {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(() => call('config.set', { config }).catch(e => toast(e.message)), 350);
  emit('config', config);
}

// ---- theme: accent from the wallpaper unless a colour is pinned
export function applyTheme() {
  const t = config.theme ?? {}, r = document.documentElement.style;
  const moving = designs[config.scene?.design]?.accent;
  const [h, s, l] = t.accent === 'auto' || !t.accent ? (config.scene?.kind && moving) || (last.get('wallpaper')?.accent ?? [195, 70, 64]) : t.accent;
  r.setProperty('--h', h); r.setProperty('--s', s + '%'); r.setProperty('--l', l + '%');
  r.setProperty('--card', (t.card ?? 45) / 100); r.setProperty('--radius', (t.radius ?? 14) + 'px'); r.setProperty('--ui', `"${t.font ?? 'Segoe UI Variable Display'}", "Segoe UI", sans-serif`);
  document.body.classList.toggle('dim', !!t.dim);
  emit('theme', { accent: `hsl(${h} ${s}% ${l}%)`, soft: `hsl(${h} ${s}% ${l}% / .35)` });
}
on('wallpaper', applyTheme);
