import { toast } from '../core.js';
const THEMES = { 'Match desktop': null, btop: ['#50f095', '#f2e266', '#fa1e1e'], Dracula: ['#50fa7b', '#bd93f9', '#ff79c6'], Gruvbox: ['#b8bb26', '#fabd2f', '#fb4934'], Nord: ['#a3be8c', '#88c0d0', '#bf616a'], 'Tokyo Night': ['#7dcfff', '#7aa2f7', '#f7768e'], Mono: ['#8a8a8a', '#c4c4c4', '#ffffff'] };
const size = v => v >= 1024 ** 3 ? (v / 1024 ** 3).toFixed(1) + 'G' : v >= 1024 ** 2 ? (v / 1024 ** 2).toFixed(1) + 'M' : (v / 1024 | 0) + 'K';
const mb = v => v >= 1024 ? (v / 1024).toFixed(1) + 'G' : Math.round(v) + 'M';
const mix = (cs, k) => { const x = Math.max(0, Math.min(.999, k)) * (cs.length - 1), i = x | 0; return `color-mix(in srgb, ${cs[i + 1]} ${(x - i) * 100 | 0}%, ${cs[i]})`; };
const box = (key, label) => ({ key: 'show' + key, label: 'Show ' + label, type: 'check' });
export default { name: 'Performance monitor', about: 'btop on the desktop: cores, memory, GPU, disks, network, processes', size: [900, 620], interactive: true,
  defaults: { showCpu: true, showCores: true, showMem: true, showGpu: true, showDisk: true, showNet: true, showProc: true, theme: 'Match desktop', graph: 'Dots', sort: 'CPU', group: true, rows: 24, seconds: 2, font: 12, filter: '' },
  settings: [box('Cpu', 'processor graph'), box('Cores', 'each core'), box('Mem', 'memory'), box('Gpu', 'GPU'), box('Disk', 'disks'), box('Net', 'network'), box('Proc', 'processes'),
    { key: 'theme', label: 'Colours', type: 'choice', options: Object.keys(THEMES) }, { key: 'graph', label: 'Graph style', type: 'choice', options: ['Dots', 'Blocks', 'Line'] }, { key: 'sort', label: 'Sort by', type: 'choice', options: ['CPU', 'Memory', 'Name', 'PID'] },
    { key: 'group', label: 'Group by app', type: 'check' }, { key: 'rows', label: 'Rows', type: 'range', min: 5, max: 100 }, { key: 'seconds', label: 'Update every (s)', type: 'range', min: 1, max: 10 }, { key: 'font', label: 'Text size', type: 'range', min: 9, max: 20 }],
  mount(root, { opts, on, call, every, el, set }) {
    const cs = THEMES[opts.theme]?.slice(0, 3) ?? ['hsl(var(--h) var(--s) 48%)', 'var(--a)', 'hsl(var(--h) 90% 92%)'];
    const pane = (cls, title) => { const t = el('em', {}, title), info = el('u'), body = el('div.pb'); return { n: el('div.pane.' + cls, {}, t, info, body), info, body }; };
    const graph = () => { const c = el('canvas'), v = []; let probe;
      return { c, push(x, max = 100) { v.push(x / max); if (v.length > 400) v.shift(); const w = c.width = c.clientWidth, h = c.height = c.clientHeight, g = c.getContext('2d'); if (!w || !h) return;
        const col = cs.map(k => { probe ??= el('i', { hidden: true }); c.after(probe); probe.style.color = k; const o = getComputedStyle(probe).color; probe.remove(); return o; });
        const gr = g.createLinearGradient(0, h, 0, 0); col.forEach((k, i) => gr.addColorStop(i / (col.length - 1), k)); g.fillStyle = g.strokeStyle = gr;
        const step = opts.graph === 'Blocks' ? 7 : 4, n = Math.min(v.length, Math.ceil(w / step)), at = i => Math.max(0, Math.min(1, v[v.length - 1 - i]));
        if (opts.graph === 'Line') { g.lineWidth = 1.8; g.beginPath(); for (let i = 0; i < n; i++) g.lineTo(w - i * step, h - 1 - at(i) * (h - 3)); g.stroke(); g.lineTo(w - (n - 1) * step, h); g.lineTo(w, h); g.globalAlpha = .18; g.fill(); }
        else for (let i = 0; i < n; i++) { const top = at(i) * h, x = w - (i + 1) * step; if (opts.graph === 'Blocks') g.fillRect(x, h - Math.max(1, top), step - 1, top + 1); else for (let y = 0; y <= top; y += 4) g.fillRect(x, h - y - 2, 2, 2); } } }; };
    const meter = (label, k, right) => el('div.mt', {}, el('span', {}, label), el('div.mb', {}, el('i', { style: { width: Math.min(100, k * 100) + '%', background: `linear-gradient(90deg, ${cs[0]}, ${mix(cs, k)})` } })), el('b', {}, right));
    const cpu = pane('pcpu', 'cpu'), mem = pane('pmem', 'mem'), gpu = pane('pgpu', 'gpu'), disk = pane('pdisk', 'disks'), net = pane('pnet', 'net'), proc = pane('pproc', 'proc');
    const cg = graph(), gg = graph(), ng = graph(), cores = el('div.cores'), memB = el('div'), gpuB = el('div'), table = el('div.ptab');
    if (opts.showCpu) cpu.body.append(cg.c); if (opts.showCores) cpu.body.append(cores); mem.body.append(memB); gpu.body.append(gg.c, gpuB); net.body.append(ng.c);
    const filter = el('input', { placeholder: 'filter', value: opts.filter, 'aria-label': 'Filter processes', oninput: () => { opts.filter = filter.value; read(); }, onchange: () => set({ filter: filter.value }) });
    const heads = { PID: 'pid', Name: 'program', Memory: 'mem', CPU: 'cpu%' };
    const headRow = el('div.pr.ph'); const drawHead = () => headRow.replaceChildren(...['PID', 'Name'].map(headBtn), el('span', {}, opts.group ? 'count' : 'threads'), ...['Memory', 'CPU'].map(headBtn), el('span'));
    const headBtn = k => el('button' + (opts.sort === k ? '.cur' : ''), { onclick: () => { opts.sort = k; set({ sort: k }); drawHead(); read(); } }, heads[k]); drawHead();
    proc.body.append(el('div.pf', {}, filter), headRow, table);
    const g = el('div.perfgrid', { style: { fontSize: opts.font + 'px' } }); root.append(g);
    if (opts.showCpu || opts.showCores) g.append(cpu.n);
    const left = el('div.pcol', {}, opts.showMem && mem.n, opts.showGpu && gpu.n, opts.showDisk && disk.n, opts.showNet && net.n);
    g.append(el('div.pmain', {}, left.childNodes.length && left, opts.showProc && proc.n));
    // Ending a program takes two clicks, and the second must come within three seconds.
    let armed; const kill = p => { if (armed === p.pid) { armed = null; call('perf.kill', { pid: p.pid, name: p.name }).then(read, e => toast(e.message)); } else { armed = p.pid; setTimeout(() => { if (armed === p.pid) { armed = null; } }, 3000); } draw(); };
    let rows = [];
    const draw = () => table.replaceChildren(...rows.map(p => el('div.pr', {}, el('span', {}, p.pid || ''), el('span.nm', { title: p.name }, p.name), el('span', {}, opts.group ? p.count : p.threads), el('span', {}, mb(p.mem)), el('span', { style: { color: mix(cs, Math.min(1, p.cpu / 25)) } }, p.cpu.toFixed(1)),
      p.pid ? el('button', { onclick: () => kill(p), title: 'End ' + p.name }, armed === p.pid ? 'sure?' : '×') : el('span'))));
    let busy = false;
    const read = async () => { if (busy) return; busy = true;
      try { const r = await call('perf.read', { sort: opts.sort, filter: opts.filter, group: opts.group, rows: opts.rows });
        cores.replaceChildren(...r.cores.map((c, i) => meter('C' + i, c / 100, Math.round(c) + '%'))); rows = r.procs; if (!table.matches(':hover') || armed == null) draw(); proc.info.textContent = `${r.total} running`;
        disk.body.replaceChildren(...r.disks.map(d => el('div', {}, meter(d.name, d.used / d.total, Math.round(d.total - d.used) + 'G free'), el('small', {}, `read ${size(d.read)}/s  write ${size(d.write)}/s`)))); }
      catch (e) { proc.info.textContent = e.message; } finally { busy = false; } };
    every(opts.seconds * 1000, read);
    let peak = 1e6;
    on('stats', s => { if (opts.showCpu) cg.push(s.cpu); cpu.info.textContent = `${s.cpuName ?? ''}  ${Math.round(s.cpu)}%  up ${s.uptime / 3600 | 0}h`;
      memB.replaceChildren(meter('used', s.ram / 100, s.ramUsed.toFixed(1) + 'G'), meter('free', 1 - s.ram / 100, (s.ramTotal - s.ramUsed).toFixed(1) + 'G')); mem.info.textContent = s.ramTotal.toFixed(0) + 'G';
      if (s.gpu) { gg.push(s.gpu.load); gpu.info.textContent = `${s.gpu.name}  ${s.gpu.temp}°C`; gpuB.replaceChildren(meter('load', s.gpu.load / 100, s.gpu.load + '%'), meter('vram', s.gpu.used / s.gpu.total, s.gpu.used.toFixed(1) + 'G')); } else gpu.n.hidden = true;
      peak = Math.max(s.down, peak * .985, 2e5); ng.push(s.down, peak); net.info.textContent = `down ${size(s.down)}/s`; });
  } };
