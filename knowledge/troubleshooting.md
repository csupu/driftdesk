# Troubleshooting

Read `data/driftdesk.log` first. Page errors are logged there with the prefix `page:`.

| Symptom | Cause and fix |
|---|---|
| Widgets missing, bar empty | A script error or a hang while loading. Check the log, then `ui.shot` |
| Screenshot does not show Driftdesk | It is a layered window, which .NET `CopyFromScreen` skips. Use `ui.shot`, or `ffmpeg -f gdigrab -i desktop` |
| A hotkey does nothing | Another app owns it; the log names it. Change `Keymap` in `src/Desktop.cs` |
| Clicks go through a widget | It lacks `interactive: true` |
| Clicks do not reach desktop icons | A `data-hit` element is covering them |
| Games panel is empty | Playnite is closed, or has not restarted since the extension was installed |
| Mini browser missing from a screenshot | `ui.shot` cannot see it; it is a separate view |
| freecode panel says it changed how it stores chats | Its database layout moved. Fix the queries in `Freecode`, `src/Extras.cs` |
| Build fails, file in use | The app is running. Use `rebuild.cmd` |
| Music shows the wrong player | Set Controls, Music from |
| Bars frozen | Nothing is playing, or a maximised window paused it |
| Windows left in odd places | Start Driftdesk again; it restores them from `data/strip-restore.json` |
