# config.json

Created from `config.default.json` on first run. Delete it to start over. Saving it by hand reloads the desktop; broken JSON is ignored and logged.

| Key | Meaning |
|---|---|
| `display.monitor` | Windows name such as `\\\\.\\DISPLAY2`. Empty means the main monitor. It gets the dock and panels; the bar and the desktop are on every monitor |
| `barOverGames` | `false` hides the top bar over full-screen games and video. Missing means it stays |
| `theme.accent` | `"auto"` takes it from the wallpaper, or `[hue, saturation, lightness]` |
| `theme.card`, `radius`, `font`, `dim` | Card darkness 0 to 95, corner radius, font, darken wallpaper |
| `weather.place`, `lat`, `lon` | Label and coordinates; `metric` true shows Celsius and km/h. Set in Controls |
| `music.source` | `auto`, `Overglow`, `Spotify`, or part of any player's name |
| `wallpaper.enginePath` | Only if Wallpaper Engine is not found |
| `wallpaper.engineMonitor` | Wallpaper Engine's monitor number, from 0 |
| `wallpaper.folder` | An extra folder of pictures |
| `quality` | `Full`, `Balanced`, `Light` or `Minimal`; missing means Full. What each runs is in `ui/quality.js`. `widgets` keeps everything in every mode |
| `scene.kind`, `design`, `colors` | Moving wallpaper, set by the Designs panel. Empty `kind` means off |
| `agentTab` | Last tab used in the raised Agents panel |
| `strip.ignore`, `strip.only` | Process names, without .exe, to leave alone / to manage exclusively |
| `dock` | Start menu names, in order |
| `widgets` | `id`, `type`, `x` and `y` in percent (outside 0 to 100 is another area of the infinite desktop), `w` and `h` in pixels at 2560 x 1440, `opts` |
| `presets` | Saved layouts: name to widget list |
