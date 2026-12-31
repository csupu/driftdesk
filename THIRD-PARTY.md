# Third-party parts

The repository holds no third-party source code. Building downloads these packages, and the setup file contains the ones marked "in the setup" with their full license texts (`THIRD-PARTY-NOTICES.txt`).

| Part | License | In the setup |
|---|---|---|
| .NET 8 and Windows Desktop runtime, Microsoft | MIT and Microsoft's .NET library terms | Yes |
| Microsoft WebView2 SDK | Microsoft's BSD-style license | Yes |
| NAudio, Mark Heath | MIT, in `setup/NAudio-license.txt` | Yes |
| Playnite SDK | MIT | No, only used to build `playnite/` |

Online services, used only by their widgets: weather and city search from [Open-Meteo](https://open-meteo.com/) (data CC BY 4.0, free service for non-commercial use), lyrics from [LRCLIB](https://lrclib.net/).

Driftdesk works with other apps, such as Spotify, Rainmeter, Wallpaper Engine and Playnite, but does not include them. Their names belong to their owners.
