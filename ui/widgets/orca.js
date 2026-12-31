import { btn, ago } from '../core.js';
export default { name: 'Orca agents', about: 'Your agents, who needs you, one click to reply', size: [400, 330], interactive: true, defaults: { show: 'Active in last day' }, settings: [{ key: 'show', label: 'Show', type: 'choice', options: ['Active in last day', 'Only working or stuck', 'All'] }],
  mount(root, { opts, on, call, el }) {
    const rows = el('div.rows'), sum = el('b', {}, 'Agents'); const open = () => { call('ui.open', { panel: 'agents' }); };
    root.append(el('div.card', {}, el('div.top', {}, sum, btn('plus', 'Agent panel', open)), rows));
    on('orca', o => {
      if (o.error) return rows.replaceChildren(el('p.empty', {}, o.error));
      const need = a => a.state === 'blocked' || a.state === 'waiting', busy = a => a.state === 'working', w = a => need(a) ? 0 : busy(a) ? 1 : 2;
      const l = o.agents.filter(a => opts.show === 'All' || need(a) || busy(a) || (opts.show !== 'Only working or stuck' && Date.now() - a.updated < 864e5)).sort((a, b) => w(a) - w(b) || b.updated - a.updated);
      sum.textContent = `Agents: ${o.agents.filter(busy).length} working, ${o.agents.filter(need).length} need you`;
      rows.replaceChildren(...l.map(a => el('button.agent.' + a.state, { onclick: open }, el('b', {}, a.title ?? a.workspace ?? a.agent), el('small', {}, `${a.agent} · ${a.workspace ?? ''} · ${ago(+a.updated)}`), a.last && el('p', {}, a.last))));
      if (!l.length) rows.append(el('p.empty', {}, 'No agents active right now.')); }); } };
