# Scrolling windows

After niri and PaperWM: windows become columns on a strip wider than the screen. Off until toggled.

| Keys (Ctrl+Alt+) | Does |
|---|---|
| S | On or off |
| Left, Right, or mouse wheel | Scroll |
| Shift+Left, Shift+Right | Move the column |
| W | Width: 1/3, 1/2, 2/3, full |
| Up / Down | Stack into the column on the left / take out again |
| F, A, E, D | Apps, agents, edit, raise the desktop |

- Original positions are saved in `data/strip-restore.json` and put back on toggle, exit, or the next start after a crash.
- Scrolling always lands on a column edge. A column that would hang over onto another monitor is parked below all screens, because Windows cannot clip a window to one monitor.
- Skipped: minimised, fullscreen, fixed-size and dialog windows, and programs run as administrator, which Windows will not let a normal app move.
- `Strip.Lefts` and `Strip.ScrollFor` are pure and covered by `--selftest`.
- The mouse hook is removed while a fullscreen game is in front.
