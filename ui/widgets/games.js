import { library } from '../games.js';
export default { name: 'Game library', about: 'Your Playnite games: play, install, sort and track', size: [1000, 640], interactive: true, defaults: { cover: 110 }, settings: [{ key: 'cover', label: 'Cover size', type: 'range', min: 70, max: 220 }],
  mount(root, { opts, call }) { library(root, { call, cover: opts.cover }); } };
