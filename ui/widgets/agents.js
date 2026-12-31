import { agentPanel, SOURCES } from '../agents.js';
export default { name: 'Agent panel', about: 'One app’s agents: Claude, Codex, OpenCode or freecode', size: [700, 900], interactive: true, defaults: { source: 'Claude' }, settings: [{ key: 'source', label: 'Agents from', type: 'choice', options: Object.keys(SOURCES) }],
  mount(root, { opts, el, undo }) { const c = el('div.card'); root.append(c); undo(agentPanel(c, { source: opts.source })); } };
