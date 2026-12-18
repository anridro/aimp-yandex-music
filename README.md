**English** · [Русский](README.ru.md)

# Yandex Music for AIMP

Stream Yandex Music directly in [AIMP](https://www.aimp.ru) on Windows. The plugin opens standard AIMP playlists, so you can keep using the player's equalizer and shuffle controls.

**[Download beta 0.1.0-beta.6](https://github.com/anridro/aimp-yandex-music/releases/tag/v0.1.0-beta.6)** · [All releases](https://github.com/anridro/aimp-yandex-music/releases)

> This plugin is in early beta. If something fails, go to Tools → Yandex Music → Settings → Self-diagnostics and bug report.

**Yandex Plus is required for full tracks.** Without it, Yandex provides 30-second previews.

## Features

| Feature | What it does |
|---|---|
| 🌊 My Wave | Automatically loads more tracks and uses dislikes to refine recommendations. |
| ♥ Liked tracks | Opens your collection as one playlist. |
| 📂 My playlists | Double-click any of your playlists to open it in AIMP. |
| 📈 Chart | Browse the Yandex Music chart. |
| 🔍 Search | Play a result immediately or add it to the current playlist. |
| ♥ / ✕ Ratings | Like or dislike tracks from a playlist, the tray menu or a global shortcut. |
| 🤖 AI filter | Optionally skip tracks Yandex labels as AI-generated. |
| 🎧 Quality | Switch the current track between lossless FLAC and MP3 at 320 or 192 kbps. |
| 🔄 Updates | Check on startup and install with one click. Beta updates are optional. |

<a id="установка"></a>

## Installation

Designed for AIMP 5.40 or later and .NET Framework 4.8.

1. Download the [release archive](https://github.com/anridro/aimp-yandex-music/releases) matching **AIMP's architecture**. Use `YandexMusic-<version>-x64.zip` for 64-bit AIMP or `YandexMusic-<version>-x86.zip` for 32-bit AIMP.
2. Close AIMP. Extract the `YandexMusic` folder into AIMP's `Plugins` folder, usually `C:\Program Files\AIMP\Plugins`. Check that the DLL is at `AIMP\Plugins\YandexMusic\YandexMusic.dll`.
3. Start AIMP. Choose **Tools → Yandex Music → Sign in** and enter the displayed code on Yandex's site. If the menu is missing, enable Yandex Music in Settings → Plugins.

## Rate tracks and navigate

- Right-click one or more tracks and choose Yandex Music to like or dislike them. Use the same menu to open an artist or album.
- Right-click the AIMP tray icon to rate the current track. Artist and album links are in the Yandex Music submenu.
- In Settings → Hotkeys → Yandex Music, assign shortcuts to toggle a like, dislike and skip, start My Wave or switch quality. They work even when AIMP is minimized.

## Troubleshooting

If a track will not play, check sign-in and Yandex Plus under Tools → Yandex Music → Settings. Self-diagnostics checks connectivity and opens a GitHub report without your token or playlist names. Settings and logs are stored in the AIMP profile as `YandexMusic.json` and `YandexMusic.log`.

## Support the project

Support this free, ad-free project on [Boosty](https://boosty.to/anridro). For USDT donations, match the network and address exactly. Transfers to the wrong address or network may be lost.

| Network | Address |
|---|---|
| **TRON (TRC20)** | `TWLUGt7f2NdEBPqYKy3gFzkmZN5Cr1ubnq` |
| **Ethereum (ERC20)** | `0xa881797747289d781ef745b22053cbe34f732e60` |

Wallet QR codes are available under Tools → Yandex Music → Support the author.

## How it works

The C# plugin uses the [AIMP .NET SDK](https://github.com/martin211/aimp_dotnet). AIMP passes URLs such as `yandexmusic://track/<id>.mp3` to the plugin, which streams audio as it downloads. The plugin uses an unofficial API like [MarshalX/yandex-music-api](https://github.com/MarshalX/yandex-music-api). It is independent of Yandex and AIMP.

Related project: [Qwidamp](https://github.com/anridro/qwidamp), a Winamp-style player for Android, Windows and browsers.

## License

[MIT](LICENSE)
