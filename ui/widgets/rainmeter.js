import { toast } from '../core.js';
export default { name: 'Rainmeter skins', about: 'Turn your skins on and off', size: [340, 260], interactive: true,
  mount(root, { every, call, el }) { const c = el('div.card'); root.append(c);
    const open = () => call('rain.bang', { bang: '!Manage' }).then(() => setTimeout(draw, 3000), e => toast(e.message));
    const draw = async () => { const r = await call('rain.list'); c.replaceChildren(el('div.top', {}, el('b', {}, 'Rainmeter'), r.installed && el('button', { onclick: open }, r.running ? 'Manage' : 'Start')), ...(r.skins.length ? r.skins.map(s => el('button' + (s.active ? '.on' : ''), { onclick: () => call('rain.bang', { bang: '!ToggleConfig', config: s.config, file: s.file }).then(() => setTimeout(draw, 700), e => toast(e.message)) }, `${s.config} / ${s.file}`)) : [el('p.empty', {}, r.installed ? 'No skins yet. Start Rainmeter once and its starter skins appear here.' : 'Rainmeter is not installed.')])); }; every(30000, draw); } };
