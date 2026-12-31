import { call, on, emit, el, config, setConfig, save, applyTheme, report, toast } from './core.js';
import { openPanel, closePanel, togglePanel, panelOpen } from './panels.js';
import { world, pinned, pan, grab, onMove, cam, drag as rightDrag } from './world.js';
import { Scene } from './scenes.js';
import { modes, modeOf, runs } from './quality.js';

export let tools = {};            // which optional apps this PC has
export const types = {};          // widget type -> module
const live = new Map();           // widget id -> {node, stop}
const desk = document.getElementById('desk');
export const BASE = [2560, 1440]; // sizes in config are written for this screen and scale to others
export let editing = false;

const scale = () => Math.min(world.clientWidth / BASE[0], world.clientHeight / BASE[1]);

function place(w, node) {
  const k = scale();
  Object.assign(node.style, { left: w.x + '%', top: w.y + '%', width: w.w * k + 'px', height: w.h * k + 'px', opacity: (w.opts?.opacity ?? 100) / 100 });
}

export function mountWidget(w) {
  unmountWidget(w.id);
  const type = types[w.type];
  const body = el('div.body'), node = el('section.w.' + w.type, { 'data-id': w.id }, body);
  if (type?.interactive) node.dataset.hit = '';
  place(w, node); (pinned(w) ? desk : world).append(node);
  const undo = [], wake = []; let alive = true, seen = true; // seen: on screen now, not on another part of the infinite desktop
  const idle = () => !seen || document.body.classList.contains('paused');
  const eye = new IntersectionObserver(es => { seen = es.at(-1).isIntersecting; if (seen) wake.forEach(f => f()); }); eye.observe(node); undo.push(() => eye.disconnect());
  const ctx = {
    id: w.id, opts: { ...type?.defaults, ...w.opts }, call, el,
    on: (t, fn) => undo.push(on(t, fn)),
    every: (ms, fn) => { let at = 0; const run = () => { if (idle() || Date.now() - at < ms * .9) return; at = Date.now(); fn(); }; at = Date.now(); fn(); wake.push(run); const t = setInterval(run, ms); undo.push(() => clearInterval(t)); },
    // A timer between frames, so a 144 Hz monitor does not wake the page 144 times a second.
    frame: fn => { const gap = 1000 / (modeOf(config.quality).fps || 15) - 4, go = t => { if (!alive) return; const rest = idle(); if (!rest) fn(t); setTimeout(() => requestAnimationFrame(go), rest ? 300 : gap); }; requestAnimationFrame(go); },
    set: o => { w.opts = { ...w.opts, ...o }; Object.assign(ctx.opts, o); save(); },
    hits, undo: f => undo.push(f),
  };
  if (!type) body.append(el('div.missing', {}, `Widget "${w.type}" is missing from ui/widgets`));
  else try { type.mount(body, ctx); } catch (e) { report(e); body.append(el('div.missing', {}, `${w.type}: ${e.message}`)); }
  live.set(w.id, { node, stop: () => { alive = false; undo.forEach(f => f()); node.remove(); } });
  if (editing) handles(w, node);
  hits();
}
export function unmountWidget(id) { live.get(id)?.stop(); live.delete(id); }
export function mountAll() {
  for (const id of [...live.keys()]) unmountWidget(id);
  for (const w of config.widgets) if (runs(config.quality, w.type)) mountWidget(w);
  running();
}
/** Tell Windows what is in use, so it can stop listening to the sound, asking Orca, and holding browsers nobody sees. */
function running() {
  const on = config.widgets.filter(w => live.has(w.id)), has = (...t) => on.some(w => t.includes(w.type));
  call('ui.running', { audio: has('visualizer', 'ornament'), orca: !modeOf(config.quality).only, browsers: on.filter(w => w.type === 'browser').map(w => w.id) });
}
export function setQuality(name) { if (!modes[name]) return; config.quality = name; save(); mountAll(); }

/** Tell Windows which areas take clicks; everywhere else the real desktop and its icons get them. */
export function hits() {
  requestAnimationFrame(() => {
    const rects = [...document.querySelectorAll('[data-hit]')].map(n => n.getBoundingClientRect()).filter(r => r.width && r.right > 0 && r.bottom > 0 && r.x < innerWidth && r.y < innerHeight).map(r => [r.x, r.y, r.width, r.height]);
    call('ui.hits', { rects, modal: editing || panelOpen() });
    emit('layout', { covered: editing || panelOpen() });
  });
}

// ---- edit mode
export function setEditing(v) {
  editing = v; document.body.classList.toggle('editing', v);
  mountAll(); hits();
}
const snap = (v, step) => Math.round(v / step) * step;
function handles(w, node) {
  const drag = (e, move) => {
    e.preventDefault(); e.stopPropagation(); node.setPointerCapture(e.pointerId);
    document.querySelectorAll('.w.sel').forEach(n => n.classList.remove('sel')); node.classList.add('sel');
    const x0 = e.clientX, y0 = e.clientY;
    node.onpointermove = m => { move(m.clientX - x0, m.clientY - y0); place(w, node); };
    node.onpointerup = () => { node.onpointermove = node.onpointerup = null; save(); };
  };
  node.onpointerdown = e => { if (e.target.closest('.wtools')) return; const { x, y } = w; drag(e, (dx, dy) => { w.x = snap(x + dx / world.clientWidth * 100, .25); w.y = snap(y + dy / world.clientHeight * 100, .25); }); };
  const grip = el('div.grip', { onpointerdown: e => { const { w: W, h: H } = w; drag(e, (dx, dy) => { w.w = Math.max(60, snap(W + dx / scale(), 4)); w.h = Math.max(30, snap(H + dy / scale(), 4)); }); }, title: 'Resize' });
  grip.onpointerup = () => mountWidget(w);
  const tools = el('div.wtools', {},
    el('button', { onclick: () => openPanel('settings', w) }, 'Settings'),
    el('button', { onclick: () => { config.widgets = config.widgets.filter(x => x !== w); unmountWidget(w.id); save(); } }, 'Remove'));
  node.append(tools, grip);
}
export function addWidget(type) {
  if (!runs(config.quality, type)) return toast(`${types[type].name} is off in ${config.quality} quality. Pick a higher one in Controls.`);
  const [w, h] = types[type].size;
  const n = { id: type + '-' + Date.now().toString(36), type, x: 40 + (pinned({ type }) ? 0 : cam.x), y: 40 + (pinned({ type }) ? 0 : cam.y), w, h, opts: {} };
  config.widgets.push(n); mountWidget(n); running(); save();
}
export function usePreset(name) {
  config.widgets = structuredClone(config.presets[name]); save(); mountAll();
}

// ---- infinite desktop and moving wallpaper
onMove(hits); grab(document.body);
on('pan', pan); on('drag', d => rightDrag(d.phase, d.x, d.y));
// Behind the icons Windows draws the scene (scene.html). While this page is raised over your apps, it draws its own copy.
const canvas = document.getElementById('scene'); let painter;
export function drawScene() {
  const show = document.body.classList.contains('peek') && !!config.scene?.kind; canvas.hidden = !show;
  if (show) try { (painter ??= new Scene(canvas)).show(config.scene, false, modeOf(config.quality)); } catch (e) { report(e); canvas.hidden = true; } else painter?.show(null);
}
on('config', drawScene);

// ---- start
on('quality', setQuality);
on('paused', p => document.body.classList.toggle('paused', p));
on('peek', p => { document.body.classList.toggle('peek', p); drawScene(); if (!p) { closePanel(); if (editing) setEditing(false); } hits(); });
on('wallpaper', w => document.documentElement.style.setProperty('--wall', `url("${w.url}")`));
on('open', p => { if (p === 'edit') { setEditing(true); openPanel('edit'); } else openPanel(p); });
// A button on the bar: a second press closes the panel and goes back to your app.
on('toggle', p => { if (p === 'edit') { setEditing(!editing); togglePanel('edit', editing); } else togglePanel(p); if (!panelOpen()) call('ui.peek', { state: 'off' }); });
// Where the monitors are inside the window. Sent at start and when a monitor or the taskbar changes; widgets are placed from it.
let screens;
on('screen', s => {
  if (JSON.stringify(s) === screens) return; screens = JSON.stringify(s);
  const at = ([left, top, width, height]) => ({ left: left + 'px', top: top + 'px', width: width + 'px', height: height + 'px' });
  Object.assign(document.getElementById('main').style, at(s.main));
  document.getElementById('walls').replaceChildren(...s.all.map(r => el('div.wall', { style: at(r) })));
  mountAll();
});
addEventListener('keydown', e => { if (e.key === 'Escape') panelOpen() && !editing ? (closePanel(), call('ui.peek', { state: 'off' })) : call('ui.peek', { state: 'off' }); });

// Not a top-level await: widgets import modules that import this one, and awaiting them here would deadlock.
async function start() {
  const [cfg, names, has] = await Promise.all([call('config.get'), call('widgets.list'), call('tools').catch(() => ({ agents: true, games: true }))]); tools = has;
  setConfig(cfg);
  await Promise.all(names.map(async n => { try { types[n] = (await import(`./widgets/${n}.js`)).default; } catch (e) { report(e); toast(`Widget ${n} failed to load`); } }));
  applyTheme();
  await call('ui.ready'); // answers with 'screen', which mounts the widgets
  if (!config.weather?.place && !config.welcomed) call('ui.open', { panel: 'welcome' });
}
start();
