# Integrations

**Overglow and Spotify.** Both report to Windows' media controls (`GlobalSystemMediaTransportControlsSessionManager`) as `Overglow.exe` and `Spotify.exe`, so there is no login or key. That gives title, artist, cover, position, play, pause, next, previous and seek. It does not give playlists, search or likes. `auto` picks the first player that is playing.

**Music bars** listen to the default speakers (WASAPI loopback), so any sound moves them.

**Lyrics** come from lrclib.net, which receives title and artist. Remove the Lyrics widget to stop that.

**Weather** is Open-Meteo, no key, every 15 minutes, in the units `weather.metric` picks. Its free service is for non-commercial use.

**Orca** goes through `orca.exe ... --json` only. List runs every 12 s while the desktop is visible. Messages can be sent to `kind: chat` agents; Orca refuses them for terminal agents. States `blocked` and `waiting` mean a person is needed. `orca agent <command> --help` is the reference if output changes.

**Agent panels.** The `agents` widget takes `source`: Claude, Codex, OpenCode (filtered from Orca) or freecode. To add one, add a line to `SOURCES` in `ui/agents.js`.

**freecode** is its own app, not part of Orca. Its chats are read, read-only, from `%USERPROFILE%\.freecode\native\data\opencode\opencode.db` (tables `session_v2`, `session_message`, `session_part`) through `winsqlite3.dll`. Never write to that file. A chat counts as working when `time_busy` is later than `time_idle` and it changed in the last 15 minutes; `time_suspended` is set on busy chats too, so it is no use here. No supported way to send it messages from outside was found, so Reply opens the app.

**Playnite** loads `playnite/` as an extension from `%APPDATA%\Playnite\Extensions\Driftdesk`, which serves the pipe `driftdesk-playnite`. Playnite must restart after the extension changes.

**Twinkle Tray** sets brightness from its command line. Monitors were numbered from 0 when tested, though its docs say 1.

**Updates** come from `winget upgrade`; the table is parsed in `Tools.ParseUpdates`. UniGetUI is opened for the full view.

**Sound** writes `driftdesk.txt` in Equalizer APO's config folder and includes it from `config.txt`. `Stage: post-mix` keeps the filters off the microphone. Its Configurator changes the devices. Its installer turned off Windows' protected audio check (`DisableProtectedAudioDG`). JamesDSP has no Windows version and Lutris is Linux only; Playnite covers Lutris here.

**App shelf** opens the shortcuts placed in `desktop-shortcuts/mine` and `desktop-shortcuts/shared`.

**Wallpaper Engine** is found through Steam's library list (with two copies installed, a running one wins). Control is `wallpaper64.exe -control openWallpaper -file <project.json> -monitor <n>`. Docs: https://help.wallpaperengine.io/en/functionality/cli.html

**Rainmeter** is controlled with bangs, `Rainmeter.exe !ToggleConfig "Config" "File.ini"`; active skins are read from `Rainmeter.ini`. It has to be started once before it has any skins.

**System.** CPU, RAM, disks from Windows; GPU from `nvidia-smi -l 2`, which runs as a child process. CPU temperature needs a kernel driver and is left out.

**Anything else.** Command widget (PowerShell line), Web page widget, or `push`.
