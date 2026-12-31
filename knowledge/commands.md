# Commands

From the page: `call('name', {args})`. From a script or agent on this PC:

```
Driftdesk.exe --send '{"cmd":"help"}'            prints the reply
Driftdesk.exe --send '{"cmd":"help"}' out.json   writes it to a file (needed from PowerShell, which does not wait for window apps)
```

Replies are `{"ok":true,"result":...}` or `{"ok":false,"error":"..."}`. Exit code 2 means it is not running.

| Command | Args | Notes |
|---|---|---|
| `ui.shot` | `path` | PNG of the widgets alone. Best way to check your change |
| `ui.open` | `panel`: launcher, agents, wallpapers, controls, edit, games, designs, map | Raises the desktop |
| `ui.toggle` | `panel`, as above | What the bar's buttons send: opens the panel, or closes it and lowers the desktop |
| `ui.peek` | `state`: on, off | Raise or lower |
| `ui.pan` | `dir`: left, right, up, down, home | Moves the infinite desktop |
| `ui.shot` with `scene` true | `path` | PNG of the moving wallpaper |
| `quality` | `mode`: Full, Balanced, Light, Minimal | Also in Controls and the tray menu |
| `ui.running` | `audio`, `orca`, `browsers` | The page says what is in use; the rest is stopped |
| `ui.reload`, `quit`, `lock` | | |
| `push` | `channel`, `data` | Sends data to widgets |
| `config.get`, `config.set` | `config` | Set replaces the whole config |
| `apps.list`, `apps.icon`, `apps.launch` | `id` (id or exact name); `raise` (launch) shows an open window instead | Start menu and Store apps |
| `media.cmd` | `act`: toggle, next, prev, seek; `pos`; `source` | |
| `media.lyrics` | `title`, `artist`, `album` | |
| `volume` | `set` 0 to 1 | Without `set`, reads it |
| `wall.list`, `wall.set`, `wall.control` | `kind`, `path`; `act`: pause, play, stop, mute, unmute, nextWallpaper | |
| `rain.list`, `rain.bang` | `bang`, `config`, `file` | |
| `orca.list`, `orca.read`, `orca.targets`, `orca.show` | `id` | |
| `orca.send`, `orca.launch` | `id`, `text`, `now`; `agent`, `worktree`, `prompt` | These spend the user's usage. Ask first |
| `strip`, `strip.state` | `act`: toggle, left, right, goto + `arg`, moveLeft, moveRight, width, stack, unstack | Moves real windows |
| `freecode.list`, `freecode.read` | `id` | Read only |
| `apps.shelf` | | The shortcuts moved off the desktop |
| `perf.read`, `perf.kill` | see `Perf` in `src/Extras.cs` | `perf.kill` ends a program. Ask first |
| `mixer.list`, `mixer.set`, `mixer.device` | | Per-app volume, output device |
| `bright.list`, `bright.set` | `num`, `level` 0 to 100 | |
| `updates.list`, `updates.install` | `id` | Installing changes the PC. Ask first |
| `disk.map` | `drive` | Opens Filelight |
| `sound.state`, `sound.set` | | Needs Equalizer APO |
| `browser.go` | `id`, `act`: go, back, forward, reload, out; `url` | |
| `games` | `act`: list, get, start, install, uninstall, show, add, set | Needs Playnite running with the extension |
| `command.run` | `id` of a Command widget | Runs only what is saved in config |

Add one in `RegisterCommands()` in `src/Desktop.cs`.
