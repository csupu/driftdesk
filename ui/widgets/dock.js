import { config, toast } from '../core.js';
export default { name: 'Dock', about: 'Your apps, one click away', size: [560, 78], interactive: true, defaults: { apps: '' }, settings: [{ key: 'apps', label: 'Apps, one Start menu name per line', rows: 8 }],
  mount(root, { opts, call, el }) { const c = el('div.card'); root.append(c);
    for (const n of (opts.apps.trim() ? opts.apps.split('\n').map(s => s.trim()).filter(Boolean) : config.dock ?? [])) { const i = el('img', { alt: n }), b = el('button', { title: n, 'aria-label': n, onclick: () => call('apps.launch', { id: n, raise: true }).catch(e => toast(e.message)) }, i); c.append(b); call('apps.icon', { id: n }).then(u => u ? i.src = u : b.append(n), () => b.remove()); } } };
