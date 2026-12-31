import { btn } from '../core.js';
export default { name: 'Command', about: 'Runs a PowerShell line and shows the result', size: [420, 240], interactive: true, defaults: { title: 'Command', command: '', minutes: 0 },
  settings: [{ key: 'title', label: 'Title' }, { key: 'command', label: 'PowerShell', rows: 4 }, { key: 'minutes', label: 'Repeat every (minutes, 0 = click only)', type: 'range', min: 0, max: 120 }],
  mount(root, { id, opts, every, call, el }) { const out = el('pre'); const run = async () => { out.textContent = 'Running…'; try { out.textContent = await call('command.run', { id }) || 'Done, no output.'; } catch (e) { out.textContent = e.message; } };
    root.append(el('div.card', {}, el('div.top', {}, el('b', {}, opts.title), btn('play', 'Run', run)), out)); if (opts.minutes > 0 && opts.command) every(opts.minutes * 60000, run); } };
