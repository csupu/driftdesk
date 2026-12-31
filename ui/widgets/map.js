import { drawMap } from '../world.js';
export default { name: 'Desktop map', about: 'Where you are on the infinite desktop; click to jump', size: [240, 150], interactive: true,
  mount(root, { on, el }) { const c = el('div.card'), m = el('div.mini'); c.append(m); root.append(c); on('layout', () => drawMap(m)); } };
