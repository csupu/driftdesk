export default { name: 'Vertical title', about: 'Large vertical text, Japanese style', size: [150, 420],
  defaults: { text: '夏の記憶', sub: '潮風と、終わらない夏' }, settings: [{ key: 'text', label: 'Text' }, { key: 'sub', label: 'Small text' }],
  mount(root, { opts, el }) { root.append(el('div.v', {}, el('div.t', {}, opts.text), el('div.s', {}, opts.sub))); } };
