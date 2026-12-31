import { toast } from '../core.js';
export default { name: 'Drives', about: 'Space left on every drive', size: [340, 200], interactive: true,
  mount(root, { on, el, call }) { const c = el('div.card'); root.append(c); on('stats', s => c.replaceChildren(...s.disks.map(d => { const p = d.used / d.total * 100;
    return el('button', { title: `See what fills ${d.name} in Filelight`, onclick: () => call('disk.map', { drive: d.name }).catch(e => toast(e.message)) }, el('div.r', {}, el('span', {}, `${d.name} ${d.label}`), el('span', {}, `${Math.round(d.total - d.used)} GB free`)), el('div.bar' + (p > 90 ? '.full' : ''), {}, el('i', { style: { width: p + '%' } }))); }))); } };
