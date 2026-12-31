import { toast } from '../core.js';
const HZ = ['31', '62', '125', '250', '500', '1k', '2k', '4k', '8k', '16k'];
const SETS = { Flat: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0], Bass: [6, 5, 4, 2, 0, 0, 0, 0, 0, 0], 'Hip hop': [5, 4, 2, 2, -1, -1, 1, 0, 2, 3], Vocal: [-2, -2, -1, 1, 3, 4, 3, 2, 0, -1], Bright: [0, 0, 0, 0, 0, 1, 2, 4, 5, 5], Night: [-6, -4, -2, 0, 1, 2, 2, 1, -1, -3] };
export default { name: 'Sound effects', about: 'Equalizer, bass, width and impulse files for all sound', size: [520, 330], interactive: true, defaults: { on: false, eq: SETS.Flat, bass: 0, treble: 0, wide: 0, preamp: 0, impulse: '' },
  settings: [{ key: 'impulse', label: 'Impulse response (full path to a .wav)' }, { key: 'preamp', label: 'Preamp (dB)', type: 'range', min: -30, max: 0 }],
  mount(root, { opts, call, set, el }) { const c = el('div.card'); root.append(c); let t, ready = false;
    const push = o => { set(o); if (!ready) return; clearTimeout(t); t = setTimeout(() => call('sound.set', { on: opts.on, eq: opts.eq, bass: opts.bass, treble: opts.treble, wide: opts.wide, preamp: opts.preamp, impulse: opts.impulse }).catch(e => toast(e.message)), 200); };
    const slider = (k, label, max) => el('label.vr', {}, el('span', {}, label), el('input', { type: 'range', min: 0, max, value: opts[k], oninput: e => push({ [k]: +e.target.value }) }));
    const draw = () => c.replaceChildren(el('div.top', {}, el('b', {}, 'Sound'), ...Object.keys(SETS).map(n => el('button', { onclick: () => { push({ eq: [...SETS[n]], on: true }); draw(); } }, n)), el('button' + (opts.on ? '.on' : ''), { onclick: () => { push({ on: !opts.on }); draw(); } }, opts.on ? 'On' : 'Off')),
      ...(ready ? [] : [el('p.empty', {}, 'Settings are saved, but nothing changes until Equalizer APO is installed.')]),
      el('div.eq', {}, HZ.map((h, i) => el('label', {}, el('input', { type: 'range', min: -12, max: 12, value: opts.eq[i], 'aria-label': h + ' hertz', oninput: e => { const eq = [...opts.eq]; eq[i] = +e.target.value; push({ eq }); } }), el('small', {}, h)))), slider('bass', 'Bass boost', 12), slider('treble', 'Clarity', 12), slider('wide', 'Stereo width', 100));
    draw(); call('sound.state').then(s => { ready = s.installed; draw(); if (ready) push({}); }); } };
