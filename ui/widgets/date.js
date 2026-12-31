export default { name: 'Date', about: 'Big day number with month and weekday', size: [430, 120],
  mount(root, { every, el }) { every(20000, () => { const d = new Date(), f = o => d.toLocaleDateString([], o);
    root.replaceChildren(el('div.n', {}, d.getDate()), el('div', {}, el('div.d', {}, f({ weekday: 'long' })), el('div.m', {}, f({ month: 'long' })), el('div.d', {}, d.getFullYear()))); }); } };
