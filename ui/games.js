// The Playnite library: used by the Game library widget and by the full-screen Games panel.
import { el, toast, ago, config, save } from './core.js';
const hours = s => s >= 3600 ? `${(s / 3600).toFixed(s < 36000 ? 1 : 0)} h` : s ? `${Math.ceil(s / 60)} min` : 'Not played';
const plain = h => new DOMParser().parseFromString((h ?? '').replace(/<(br|\/p|\/li|\/h\d)[^>]*>/gi, '\n'), 'text/html').body.textContent.trim(); // store descriptions are HTML; only the text is shown
const SORT = { Name: (a, b) => a.sort.localeCompare(b.sort), 'Last played': (a, b) => new Date(b.played ?? 0) - new Date(a.played ?? 0), 'Most played': (a, b) => b.playtime - a.playtime, 'Recently added': (a, b) => new Date(b.added ?? 0) - new Date(a.added ?? 0), 'My score': (a, b) => (b.score ?? -1) - (a.score ?? -1), 'Release year': (a, b) => (b.year ?? 0) - (a.year ?? 0) };
export function library(root, { call, cover = 130, focus }) {
  const v = { sort: 'Last played', show: 'All games', group: '', ...config.games }; let lib = { games: [], statuses: [] }, sel, shown = [];
  const q = el('input', { placeholder: 'Search games', 'aria-label': 'Search games', oninput: () => draw() }), grid = el('div.gg'), info = el('div.gi'), count = el('small');
  grid.style.setProperty('--cw', cover + 'px');
  const ask = (act, a = {}) => call('games', { act, ...a });
  const pick = (key, label, options) => { const s = el('select', { 'aria-label': label, onchange: () => { v[key] = s.value; config.games = { ...v }; save(); draw(); } }); s.fill = os => { s.replaceChildren(...os.map(o => el('option', { value: o[0] ?? o, selected: (o[0] ?? o) === v[key] }, o[1] ?? o))); }; s.fill(options); return s; };
  const show = pick('show', 'Show', []), sort = pick('sort', 'Sort', Object.keys(SORT));
  const open = () => call('apps.launch', { id: 'Playnite' }).catch(e => toast(e.message));
  root.append(el('div.card.lib', {}, el('div.top', {}, q, show, sort, el('button', { onclick: () => { const g = shown[Math.random() * shown.length | 0]; if (g) details(g); }, title: 'Pick one for me' }, 'Surprise me'), el('button', { onclick: open }, 'Playnite')), count, el('div.gs', {}, grid, info)));
  const filters = () => { const uniq = k => [...new Set(lib.games.flatMap(g => g[k] ?? []))].sort(); return ['All games', 'Installed', 'Favourites', 'Hidden', ...uniq('source').map(x => ['source:' + x, x]), ...uniq('categories').map(x => ['categories:' + x, 'Category: ' + x]), ...uniq('genres').map(x => ['genres:' + x, 'Genre: ' + x]), ...uniq('platforms').map(x => ['platforms:' + x, x]), ...lib.statuses.map(x => ['status:' + x, 'Status: ' + x])]; };
  const match = g => { const [k, ...r] = v.show.split(':'), val = r.join(':'); if (g.hidden !== (v.show === 'Hidden')) return false; return v.show === 'Installed' ? g.installed : v.show === 'Favourites' ? g.favorite : val ? [g[k]].flat().includes(val) : true; };
  const draw = () => { const s = q.value.trim().toLowerCase(); shown = lib.games.filter(g => match(g) && (!s || g.name.toLowerCase().includes(s))).sort(SORT[v.sort] ?? SORT.Name); count.textContent = `${shown.length} of ${lib.games.length} games`;
    grid.replaceChildren(...shown.slice(0, 600).map(g => el('button.gc' + (g.installed ? '' : '.off') + (g.running ? '.run' : ''), { onclick: () => details(g), ondblclick: () => play(g), title: `${g.name}\n${hours(g.playtime)}` }, g.cover ? el('img', { src: g.cover, loading: 'lazy', alt: '' }) : null, el('span', {}, (g.favorite ? '♥\uFE0E ' : '') + g.name)))); // shortcut: 600 covers at once, page the grid if a search is not enough
    if (!shown.length && lib.games.length) grid.append(el('p.empty', {}, 'No games match.')); };
  const act = (g, what, args) => ask(what, { id: g.id, ...args }).then(() => setTimeout(read, 400), e => toast(e.message));
  const play = g => { toast(g.installed ? `Starting ${g.name}` : `Installing ${g.name}`); act(g, g.installed ? 'start' : 'install'); };
  const change = (g, field, value) => act(g, 'set', { field, value: String(value) });
  async function details(g) {
    sel = g.id; info.replaceChildren(el('p.empty', {}, 'Loading…')); root.querySelector('.lib').classList.add('open');
    let d; try { d = await ask('get', { id: g.id }); } catch (e) { return info.replaceChildren(el('p.empty', {}, e.message)); } if (sel !== g.id) return;
    const fact = (k, x) => x && x.length !== 0 && el('p', {}, el('small', {}, k + ' '), Array.isArray(x) ? x.join(', ') : x);
    info.replaceChildren(...[d.background && el('img.bg', { src: d.background, alt: '' }), el('div.top', {}, el('h3', {}, g.name), el('button', { onclick: () => { sel = null; root.querySelector('.lib').classList.remove('open'); }, 'aria-label': 'Close details' }, '×')),
      el('div.top', {}, el('button.main', { onclick: () => play(g), disabled: g.busy || g.running }, g.running ? 'Running' : g.busy ? 'Working…' : g.installed ? 'Play' : 'Install'), g.installed && el('button', { onclick: () => act(g, 'uninstall') }, 'Uninstall'), el('button', { onclick: () => { g.favorite = !g.favorite; change(g, 'favorite', g.favorite); details(g); } }, g.favorite ? 'Unfavourite' : 'Favourite'), el('button', { onclick: () => { change(g, 'hidden', !g.hidden); } }, g.hidden ? 'Unhide' : 'Hide'), el('button', { onclick: () => act(g, 'show') }, 'Edit in Playnite')),
      fact('Played', `${hours(g.playtime)}${g.played ? `, last ${ago(new Date(g.played))}` : ''}${d.plays ? `, ${d.plays} times` : ''}`), fact('From', g.source), fact('Platform', g.platforms), fact('Genre', g.genres), fact('Developer', d.developers), fact('Publisher', d.publishers), fact('Series', d.series), fact('Released', g.year && String(g.year)), fact('Critics', d.critic && String(d.critic)), fact('Features', d.features), fact('Tags', d.tags), fact('Size', d.size && (d.size / 1073741824).toFixed(1) + ' GB'),
      el('label.row', {}, el('span', {}, 'Status'), el('select', { onchange: e => change(g, 'status', e.target.value) }, ['', ...lib.statuses].map(s => el('option', { value: s, selected: s === (g.status ?? '') }, s || 'None')))),
      el('label.row', {}, el('span', {}, 'My score'), el('input', { type: 'number', min: 0, max: 100, value: g.score ?? '', onchange: e => change(g, 'score', e.target.value) })),
      el('label.row', {}, el('span', {}, 'Categories'), el('input', { value: g.categories.join(', '), placeholder: 'Separate with commas', onchange: e => change(g, 'categories', e.target.value) })),
      el('label.row.tall', {}, el('span', {}, 'Notes'), el('textarea', { rows: 3, onchange: e => change(g, 'notes', e.target.value) }, d.notes ?? '')),
      d.links?.length && el('div.tabs', {}, d.links.filter(l => /^https:/.test(l.url)).map(l => el('button', { onclick: () => window.open(l.url) }, l.name))), el('p.desc', {}, plain(d.description))].filter(Boolean));
  }
  async function read(launch = false) {
    try { lib = await ask('list', { launch }); show.fill(filters()); if (!lib.games.length) grid.replaceChildren(el('p.empty', {}, 'Your Playnite library is empty. Open Playnite and connect Steam, Epic, GOG or others under Add-ons.')); else draw(); }
    catch (e) { count.textContent = ''; if (!lib.games.length) grid.replaceChildren(el('div.empty', {}, el('p', {}, e.message), el('button.main', { onclick: ev => { ev.target.disabled = true; ev.target.textContent = 'Starting…'; read(true); } }, 'Start Playnite'))); }
  }
  read(); let turn = 0; const t = setInterval(() => { if (!root.isConnected) return clearInterval(t); if (!document.body.classList.contains('paused') && (lib.games.length || ++turn % 6 === 0)) read(); }, 30000);
  if (focus) q.focus();
}
