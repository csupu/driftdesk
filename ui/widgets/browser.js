import { toast } from '../core.js';
// The page itself is a real browser view that Windows lays over .view, so any site works. It has no access to the desktop.
export default { name: 'Mini browser', about: 'A real browser on the desktop, with its own sign-ins', size: [900, 620], interactive: true, defaults: { url: 'https://duckduckgo.com', remember: true, zoomed: false },
  settings: [{ key: 'url', label: 'Start page' }, { key: 'remember', label: 'Reopen last page', type: 'check' }],
  mount(root, { id, opts, on, call, el, set }) {
    const go = act => () => call('browser.go', { id, act }).catch(e => toast(e.message)), b = (t, label, act) => el('button', { title: label, 'aria-label': label, onclick: go(act) }, t);
    const back = b('‹', 'Back', 'back'), fwd = b('›', 'Forward', 'forward'), load = b('↻', 'Reload', 'reload'), out = b('↗', 'Open in your main browser', 'out');
    const addr = el('input', { value: opts.last ?? opts.url, 'aria-label': 'Address or search', placeholder: 'Search or enter an address', spellcheck: false, onfocus: () => addr.select(), onkeydown: e => { if (e.key === 'Enter') { call('browser.go', { id, act: 'go', url: addr.value }).catch(x => toast(x.message)); addr.blur(); } } });
    const view = el('div.view', {}, 'The page opens here'); root.append(el('div.card', {}, el('div.tools', {}, back, fwd, load, addr, out), view));
    let shown;
    on('layout', l => { if (!view.isConnected) return; const r = view.getBoundingClientRect(), on = !l.covered && r.right > 40 && r.bottom > 40 && r.x < innerWidth - 40 && r.y < innerHeight - 40, key = [r.x, r.y, r.width, r.height, on].join(); if (key === shown) return; shown = key;
      call('browser.place', { id, url: opts.remember && opts.last || opts.url, x: r.x, y: r.y, w: r.width, h: r.height, visible: on }).catch(e => view.textContent = e.message); });
    on('browser:' + id, s => { back.disabled = !s.back; fwd.disabled = !s.forward; load.textContent = s.loading ? '…' : '↻'; if (document.activeElement !== addr) addr.value = s.url; addr.title = s.title; if (!s.loading && opts.remember && /^https?:/.test(s.url) && s.url !== opts.last) set({ last: s.url }); });
  } };
