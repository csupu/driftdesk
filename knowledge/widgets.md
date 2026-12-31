# Widgets

Drop a file in `ui/widgets/`; its file name is the widget type and it appears in Edit desktop at once.

```js
export default {
  name: 'Ping', about: 'One line for the gallery',
  size: [300, 120],              // pixels on a 2560 x 1440 screen; scaled elsewhere
  interactive: true,             // leave out if it never needs clicks
  defaults: { host: '1.1.1.1' },
  settings: [{ key: 'host', label: 'Host' }],   // type: text (default), choice + options, range + min/max, check
  mount(root, { id, opts, on, call, every, frame, set, el }) {
    const t = el('b'); root.append(el('div.card', {}, t));
    on('stats', s => t.textContent = Math.round(s.cpu) + '%');
  },
};
```

| Helper | Does |
|---|---|
| `el('div.cls', props, ...children)` | Makes an element. Strings are always text |
| `on(type, fn)` | Live data; replays the latest value; cleaned up on removal |
| `every(ms, fn)` / `frame(fn)` | Timer / animation; both stop while paused and on removal |
| `call(cmd, args)` | Any command in `commands.md`; rejects with a readable message |
| `set({key: value})` | Saves this widget's options |

Live data types: `stats`, `media`, `audio` (64 numbers, 0 to 100, about 30 a second), `weather`, `orca`, `strip`, `wallpaper`, `theme`, `config`, `paused`, `push:<channel>`.

**Styling:** put rules in `ui/style.css` under `.yourtype`. Use `var(--a)` accent, `--a2`/`--a3` fainter accent, `--fg`, `--mute`, `--glass`. Size text with `cqw`/`cqh` so it grows with the widget. These units only work on children of `.body`, not on `.body` itself.

**Feed a widget from any script:** `Driftdesk.exe --send '{"cmd":"push","args":{"channel":"build","data":{"ok":true}}}'` arrives as `on('push:build', ...)`.

**Import trap:** a widget may import `core.js` and `panels.js`, but `main.js` must never use a top-level `await` on widget imports, or the page hangs with no error.
