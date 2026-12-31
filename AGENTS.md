# Driftdesk: read this before you change anything

A customizable desktop layer for Windows 11. A see-through window sits on the wallpaper, under every app, and draws widgets from `ui/`. Start with `knowledge/README.md`; it says which file answers which question.

Rules that keep it working:

1. **Look and widgets live in `ui/`.** Saving a file there reloads the desktop by itself. No build.
2. **Windows features live in `src/`** (C#, .NET 8). Run `rebuild.cmd` after a change; it builds, runs the self-test and restarts.
3. **Never put outside text into HTML.** Song titles, agent messages and window titles go through `el()` as plain text. The page can launch programs, so script injection there is code execution.
4. **Do not edit `config.json` while the user is in edit mode**; the app rewrites it. The last good copy is `data/config.bak.json`.
5. **Do not turn scrolling windows on to test** without setting `strip.only` to your own test program. It moves the user's real windows.
6. After a fix, add a line to `knowledge/patch-log.md`: date, what broke, why, what you changed.
7. **Nothing personal in the repository.** Names, paths, places and devices go in `knowledge/this-pc.md`, which git ignores. `.gitignore` lists what may be committed; everything else stays out.
