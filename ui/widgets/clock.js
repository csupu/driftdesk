// Ring of 24 dots: the lit ones are hours already gone, the centre shows day or night.
export default { name: 'Clock', about: 'Time with a 24-hour dot ring', size: [380, 170], defaults: { hours24: false }, settings: [{ key: 'hours24', label: '24-hour time', type: 'check' }],
  mount(root, { opts, every, on, el }) {
    const NS = 'http://www.w3.org/2000/svg', svg = document.createElementNS(NS, 'svg'); svg.setAttribute('viewBox', '0 0 100 100'); svg.style.cssText = 'height:100%;aspect-ratio:1;position:absolute;left:0';
    const dots = [...Array(24)].map((_, i) => { const c = document.createElementNS(NS, 'circle'), a = (i / 24 - .25) * 2 * Math.PI; c.setAttribute('cx', 50 + 42 * Math.cos(a)); c.setAttribute('cy', 50 + 42 * Math.sin(a)); svg.append(c); return c; });
    const mid = document.createElementNS(NS, 'text'); mid.setAttribute('x', 50); mid.setAttribute('y', 58); mid.setAttribute('text-anchor', 'middle'); mid.setAttribute('font-size', 24); mid.style.fill = 'var(--a)'; svg.append(mid);
    const t = el('b'), s = el('span'); root.append(svg, el('div.txt', {}, t, s)); let sun;
    const draw = () => { const d = new Date(), h = d.getHours(); t.textContent = d.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit', hour12: !opts.hours24 });
      dots.forEach((c, i) => { c.setAttribute('r', i === h ? 3.4 : 1.9); c.style.fill = i <= h ? 'var(--a)' : 'var(--a2)'; });
      const up = sun && d > new Date(sun.sunrise[0]) && d < new Date(sun.sunset[0]); mid.textContent = (sun ? up : h > 6 && h < 19) ? '☀\uFE0E' : '☾';
      const next = sun && new Date(up ? sun.sunset[0] : d < new Date(sun.sunrise[0]) ? sun.sunrise[0] : sun.sunrise[1]); s.textContent = next ? `${up ? 'Sunset' : 'Sunrise'} ${next.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}` : ''; };
    on('weather', w => { sun = w.data?.daily; draw(); }); every(1000, draw); } };
