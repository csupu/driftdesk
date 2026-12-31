import { sky } from '../core.js';
export default { name: 'Weather', about: 'Now and the next days for your town', size: [380, 190], defaults: { days: true }, settings: [{ key: 'days', label: 'Show next days', type: 'check' }],
  mount(root, { opts, on, el }) { on('weather', w => {
    if (!w.data) return root.replaceChildren(el('p', {}, w.error));
    const c = w.data.current, d = w.data.daily, [name, glyph] = sky(c.weather_code), r = Math.round;
    root.replaceChildren(el('div.now', {}, el('b', {}, r(c.temperature_2m) + '°'), el('i', {}, glyph), el('span', {}, `${name}, ${w.place}`)),
      el('div.facts', {}, `Feels ${r(c.apparent_temperature)}° · Humidity ${r(c.relative_humidity_2m)}% · Wind ${r(c.wind_speed_10m)} ${w.metric ? 'km/h' : 'mph'} · Rain ${d.precipitation_probability_max[0]}%`),
      opts.days && el('div.days', {}, d.time.slice(1, 6).map((t, i) => el('div', {}, new Date(t + 'T12:00').toLocaleDateString([], { weekday: 'short' }), el('br'), `${sky(d.weather_code[i + 1])[1]} ${r(d.temperature_2m_max[i + 1])}°`, el('br'), el('small', { style: { fontSize: 'inherit' } }, r(d.temperature_2m_min[i + 1]) + '°'))))  || ''); }); } };
