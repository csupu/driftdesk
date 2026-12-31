# Driftdesk

A customizable desktop layer for Windows 11. Widgets sit on your wallpaper, under your apps, and a top bar stays in view on every monitor.

- **Widgets:** clock, weather, music with lyrics, system dials, processes, volume mixer, notes, mini browser, app dock and more. Drag them where you like.
- **Infinite desktop:** hold the right mouse button on the desktop and drag to move past the edge of your screen.
- **Moving wallpapers and color designs,** with four quality modes from Full to Minimal.
- **Works with** Spotify and other players, Rainmeter, Wallpaper Engine, Playnite, Orca and Equalizer APO when you have them. None is required.

## Install

Download `Driftdesk-Setup.exe` from [Releases](https://github.com/csupu/driftdesk/releases) and run it. It installs for your account only and needs no administrator. Windows may warn that the file is not signed. You need 64-bit Windows 10 (2004) or 11 and Microsoft's WebView2 runtime.

Uninstall it from Windows Settings, Apps.

| Keys | Does |
|---|---|
| Ctrl+Alt+D | Bring the desktop in front of your apps, and send it back |
| Ctrl+Alt+E | Edit: add, move and remove widgets |
| Ctrl+Alt+F | Find and open an app |
| Ctrl+Alt+Home | Back to the main screen |

## What leaves your PC

The Weather widget sends your chosen city's position to open-meteo.com, and the city search sends what you type there. The Lyrics widget sends the song title and artist to lrclib.net. Remove a widget to stop it. The mini browser and Web page widgets load the pages you choose, and the Updates widget uses Windows' own winget.

## Build

With the .NET 8 SDK or later, run `rebuild.cmd` to build and start it, or `setup\build.ps1` to make the setup file. How it works is in [knowledge/README.md](knowledge/README.md).

## License

[MIT](LICENSE). You may use, copy, change and share Driftdesk, as long as you keep the copyright notice and license text.

If you share it or build on it, please also credit **csupu** where people can see it, with a link to https://github.com/csupu/driftdesk.

The weather service, Open-Meteo, is free for non-commercial use only. Commercial use needs its paid plan or another service. Third-party parts are listed in [THIRD-PARTY.md](THIRD-PARTY.md).
