# Patch log

Newest first: date, what broke, why, what changed.

- 2026-12-30: The taskbar showed over Rocket League in borderless mode. The game puts its monitor-sized window where the free space starts, which the taskbar and the top bar move, so Windows did not see it as full screen. `Straighten` in `src/Desktop.cs` moves such a window to the corner of the monitor; Windows then hides and restores the taskbar itself.

- 2026-12-30: The top bar was part of the desktop page, so apps covered it. It is now its own window on each monitor (`Bar`, `ui/bar.html`) that reserves its strip and stays above apps, games and video. Restart Driftdesk after changing `src/`; saving `ui/` reloads the bars too.
- 2026-12-30: The dock and most widgets ignored clicks. The full-screen Falling particles widget sits above them and caught the mouse; particles and the visualizer now let it through, except in edit mode (`ui/style.css`).
- 2026-12-30: Setup for other people. `setup/build.ps1` makes `setup/out/Driftdesk-Setup.exe` from `ui`, `src` and `config.default.json` only; keep anything personal out of those three. `setup/Setup.cs` is both the setup and the uninstaller. Set `DRIFTDESK_NAME` to run a test copy beside the real one. New: city search, first-run welcome, and agent and game buttons hidden when those apps are missing.
- 2026-12-30: Too much memory and processor time. Effects redrew at the monitor's full rate, allocated a new canvas each frame, and widgets on other parts of the infinite desktop kept working. Effects now draw at the mode's own rate, widgets out of sight wait, a hidden mini browser sleeps, and sound is only captured when a widget shows it. Four quality modes added in `ui/quality.js`. Measured with the static wallpaper: Full 381 MB and 2.5% processor, Balanced 269 and 1.1, Light 242 and 0.2, Minimal 240 and 0.3.
- 2026-12-30: Dock clicks did nothing while a rain or snow widget lay over the dock. Widgets that take no clicks (no `interactive`) now let them through.
- 2026-12-30: App updates brought desktop shortcuts back over Driftdesk. Windows' desktop icons are now off (right-click the desktop, View, Show desktop icons) and the shelf has Recycle Bin and Desktop files.
- 2026-12-30: Failed updates now say what to do, under the app's name (`Tools.Why`).
- 2026-12-30: Clicking Discord in the dock did nothing visible when it was already open, because starting it again does not bring its window forward. The dock now raises the open window (`apps.launch` with `raise`).
- 2026-12-30: 20 updates ran at once, and the .NET 10 one closed Driftdesk. Updates now queue and have no time limit (it used to close installers after 15 minutes), a failed winget run no longer shows "Done", and Driftdesk carries its own .NET.
- 2026-12-30: Spotify's dock icon was blank. Windows had stored a blank icon for its Start menu entry; icons of plain programs are now read from the program file.
- 2026-12-30: The sound panel would also have changed the microphone, because setup registered it too. `Sound.Text` now limits itself to playback.
- 2026-12-30: Driftdesk covers every monitor. The controls area moved right to fit the left one, and the layout now follows the taskbar wherever it is; before, a taskbar on the left hid the start of the bar.
- 2026-12-30: `Cannot read properties of undefined (reading 'ok')` after a reload. Replies meant for the old page reached the new one and could match a new request. Request ids in `ui/core.js` no longer repeat.
- 2026-12-30: `perf.read` hung and used up memory. Windows rejects a per-core buffer that is not a multiple of 48 bytes, so the grow-and-retry loop never ended. The size is now exact.
- 2026-12-30: A busy freecode chat showed as done, because `time_suspended` was read as "stopped". See integrations.md.
- 2026-12-30: Second version: Extras, agent panels, infinite desktop, moving wallpapers, app shelf, Playnite.
- 2026-12-30: The first raise after start did nothing. Windows ignored TOPMOST until the window had been set to NOTOPMOST once; `Peek` now does both.
- 2026-12-30: Page hung with no error. `main.js` awaited widget imports at top level while a widget imported `main.js` through `panels.js`. Loading moved into `start()`.
- 2026-12-30: Album covers from Overglow were blank. Windows reports the type as `image/jpeg,image/jpe,image/jpg`; only the first is used now.
- 2026-12-30: Dock icons failed with an RCW error. Shell objects were shared across threads; icons load one at a time now.
- 2026-12-30: First version.
