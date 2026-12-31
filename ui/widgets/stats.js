export default { name: 'System dials', about: 'CPU, GPU, RAM and storage', size: [560, 190],
  mount(root, { on, el }) {
    const mk = () => { const d = el('div.dial', {}, el('b')), s = el('span'); return { n: el('div.g', {}, d, s), set: (v, t) => { d.style.setProperty('--v', v); d.firstChild.textContent = Math.round(v) + '%'; s.textContent = t; } }; };
    const [c, g, r, d] = [mk(), mk(), mk(), mk()]; root.append(c.n, g.n, r.n, d.n);
    on('stats', s => { c.set(s.cpu, 'CPU'); s.gpu ? g.set(s.gpu.load, `GPU ${s.gpu.temp}°C`) : g.n.hidden = true; r.set(s.ram, `RAM ${s.ramUsed.toFixed(1)} GB`);
      const u = s.disks.reduce((a, x) => a + x.used, 0), t = s.disks.reduce((a, x) => a + x.total, 0); d.set(u / t * 100, `Disk ${((t - u) / 1024).toFixed(1)} TB free`); }); } };
