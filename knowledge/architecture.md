# Architecture

```
ui/ (HTML, CSS, JS)  <-- JSON messages -->  src/ (C# window)  -->  Windows, Orca, Wallpaper Engine, Rainmeter, web
```

| File | Owns |
|---|---|
| `src/Program.cs` | Start-up, single copy, `--send`, `--selftest` |
| `src/Desktop.cs` | The window, click-through, hotkeys, every command, timers, tray menu |
| `src/Sources.cs` | Stats, media controls, sound capture, weather, lyrics, running programs, log |
| `src/Integrations.cs` | Wallpapers and accent colour, Rainmeter, Orca, app list and icons |
| `src/Extras.cs` | Processes (`Perf`), per-app volume (`Mixer`), brightness, updates and disk map (`Tools`), equalizer file (`Sound`), Playnite pipe (`Games`), mini browser (`Browsers`), moving wallpaper window (`Backdrop`), freecode chats (`Freecode`) |
| `src/Strip.cs` | Scrolling windows |
| `src/Native.cs` | Windows API declarations |
| `ui/core.js` | `call()`, `on()`, `el()`, config saving, theme |
| `ui/main.js` | Loads widgets, places them, edit mode, tells Windows which areas take clicks |
| `ui/bar.html`, `ui/bar.js`, `Bar` in `src/Extras.cs` | Top bar: one always-on-top window per monitor |
| `ui/panels.js` | Launcher, agents, wallpapers, controls, edit and settings panels |
| `ui/agents.js` | The agent list, chat and start form, shared by the Agent panel widget and the raised panel |
| `src/RightDrag.cs` | Right-click drag: a mouse hook on its own thread, off while a full-screen app is in front. A click without a drag is passed on |
| `ui/world.js` | Infinite desktop: camera, dragging, minimap |
| `ui/scenes.js`, `scene.html`, `scene.js` | Moving wallpapers and color designs |
| `ui/games.js` | Playnite library view |
| `playnite/` | The Playnite extension (.NET Framework 4.6.2) |
| `ui/widgets/*.js` | One file per widget. Files are found automatically |

## How the window behaves

- It is owned by the desktop window (`Progman`), so Win+D does not hide it, and it forces itself to the bottom in `WM_WINDOWPOSCHANGING`.
- **Clicks:** a 40 ms timer checks whether the cursor is over an element marked `data-hit`. If not, the window becomes click-through and the real desktop and its icons get the click. Widgets opt in with `interactive: true`.
- **Raised ("peek"):** hotkeys raise the same window over all apps and paint a still of the wallpaper behind it. Escape lowers it.
- **Paused:** when a full-screen app is in front (with one monitor, also a maximised one), live updates and drawing stop, to leave the PC to games. The `paused` message drives this.
- **Top bar:** each monitor has its own `Bar` window, registered with Windows as an app bar, so maximised windows start below it; Windows frees the space when Driftdesk closes or crashes. It has no owner on purpose: sharing `Progman` with the desktop window drops it whenever that one is lowered. A click gives the focus back to the app that had it. Over a full-screen window it lets clicks through. Buttons send `ui.toggle`, and panels open on the main monitor. It is an ordinary window: never hook into a game to draw it.
- **Moving wallpapers:** the scenes in `ui/scenes.js` run in a second window (`Backdrop`) placed inside `Progman`, under the desktop icons. Wallpaper Engine draws its own.
- **Monitors:** one window covers all of them. `#main` is the usable part (without the taskbar) of the main monitor and holds the dock, panels and pinned widgets; percentages are of it. `#world` runs past it, so a monitor on the left has negative x. The `screen` message carries the rectangles and mounts the widgets.
- **Infinite desktop:** widget positions can go past 0 to 100 percent. Ctrl+Alt+arrows, holding the right button and dragging anywhere on the desktop or a widget, or dragging empty space while raised, moves the camera; Ctrl+Alt+Home goes back; the home button in the bar opens a large map (`map` panel) to jump by clicking. With scrolling windows on, the arrows control those instead.
- **Mini browser:** a separate WebView2 laid over the widget, with its own profile in `data/browser`. It has no access to commands and `ui.shot` does not show it.

## Security boundary

The page can start programs, so it only ever loads `https://drift.example/` (mapped to `ui/`), blocks navigation elsewhere, and has a content policy that runs scripts from `ui/` only. Embedded web pages sit in sandboxed frames and their messages are ignored. The pipe behind `--send` accepts only the same Windows account.
