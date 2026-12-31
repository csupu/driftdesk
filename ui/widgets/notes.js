export default { name: 'Notes', about: 'A scratchpad that saves itself', size: [340, 240], interactive: true, defaults: { text: '' },
  mount(root, { opts, set, el }) { root.append(el('div.card', {}, el('textarea', { placeholder: 'Write something', 'aria-label': 'Notes', oninput: e => set({ text: e.target.value }) }, opts.text))); } };
