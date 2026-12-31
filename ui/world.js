// The infinite desktop. Widgets live on #world, which slides under the screen; pinned ones stay on #desk.
// cam is the top-left corner of the screen on that plane, in percent of a screen, the same unit widgets use.
import { config, el } from './core.js';
import { runs } from './quality.js';
export const cam = { x: 0, y: 0 };
export const world = document.getElementById('world');
const PINNED = ['dock', 'visualizer', 'particles'];
export const pinned = w => w.opts?.pin ?? PINNED.includes(w.type);
let anim, moved = () => {};
export const onMove = f => { moved = f; };
function apply() { world.style.transform = `translate(${-cam.x / 100 * world.clientWidth}px, ${-cam.y / 100 * world.clientHeight}px)`; document.body.classList.toggle('away', Math.abs(cam.x) > 1 || Math.abs(cam.y) > 1); moved(); }
export function moveTo(x, y, ms = 320) {
  cancelAnimationFrame(anim); const { x: x0, y: y0 } = cam, t0 = performance.now();
  if (!ms || matchMedia('(prefers-reduced-motion: reduce)').matches) { cam.x = x; cam.y = y; return apply(); }
  const go = t => { const k = Math.min(1, (t - t0) / ms), e = 1 - (1 - k) ** 3; cam.x = x0 + (x - x0) * e; cam.y = y0 + (y - y0) * e; apply(); if (k < 1) anim = requestAnimationFrame(go); };
  anim = requestAnimationFrame(go);
}
let goal = { x: 0, y: 0 };
export function pan(dir) {
  if (dir === 'home') goal = { x: 0, y: 0 };
  else { const d = { left: [-100, 0], right: [100, 0], up: [0, -100], down: [0, 100] }[dir]; if (!d) return; goal = { x: Math.round(cam.x / 100) * 100 + d[0], y: Math.round(cam.y / 100) * 100 + d[1] }; }
  moveTo(goal.x, goal.y);
}
let from;
/** One drag, in pixels from where it began: start, move, end. */
export function drag(phase, x, y) {
  if (phase === 'start') { cancelAnimationFrame(anim); from = { ...cam }; document.body.classList.add('panning'); }
  else if (phase === 'end') { from = null; document.body.classList.remove('panning'); }
  else if (from) { cam.x = from.x - x / world.clientWidth * 100; cam.y = from.y - y / world.clientHeight * 100; apply(); }
}
/** Drag empty desktop, or use the wheel (Shift for sideways), while the desktop is raised. */
export function grab(desk) {
  const empty = e => e.target === desk || ['world', 'desk', 'main', 'dim'].includes(e.target.id);
  desk.addEventListener('pointerdown', e => { if (!empty(e) || e.button > 1) return; desk.setPointerCapture(e.pointerId); const x0 = e.clientX, y0 = e.clientY; drag('start');
    desk.onpointermove = m => drag('move', m.clientX - x0, m.clientY - y0);
    desk.onpointerup = desk.onpointercancel = () => { desk.onpointermove = desk.onpointerup = desk.onpointercancel = null; drag('end'); }; });
  desk.addEventListener('wheel', e => { if (!empty(e)) return; cancelAnimationFrame(anim); const s = e.shiftKey; cam.x += (s ? e.deltaY : e.deltaX) / 24; cam.y += s ? 0 : e.deltaY / 24; apply(); }, { passive: true });
}
export function drawMap(m) {
  const ws = config.widgets.filter(w => !pinned(w) && runs(config.quality, w.type)), box = ws.map(w => [w.x, w.y, w.w / 25.6, w.h / 14.4]), all = [...box, [cam.x, cam.y, 100, 100], [0, 0, 100, 100]];
  const l = Math.min(...all.map(b => b[0])) - 10, t = Math.min(...all.map(b => b[1])) - 10, W = Math.max(...all.map(b => b[0] + b[2])) + 10 - l, H = Math.max(...all.map(b => b[1] + b[3])) + 10 - t;
  const at = ([x, y, w, h]) => ({ left: (x - l) / W * 100 + '%', top: (y - t) / H * 100 + '%', width: w / W * 100 + '%', height: h / H * 100 + '%' });
  m.style.aspectRatio = W * 16 / (H * 9); m.style.setProperty('--ratio', W * 16 / (H * 9));
  m.replaceChildren(...box.map((b, i) => el('i', { style: at(b), title: ws[i].opts?.source ?? ws[i].type })), el('b', { style: at([cam.x, cam.y, 100, 100]) }));
  m.onclick = e => { const r = m.getBoundingClientRect(); moveTo(Math.floor(((e.clientX - r.x) / r.width * W + l) / 100) * 100, Math.floor(((e.clientY - r.y) / r.height * H + t) / 100) * 100); };
}
