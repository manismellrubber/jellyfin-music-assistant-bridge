# Music Assistant Bridge for Jellyfin

Browse Music Assistant and play its audio in Jellyfin's native player. Music Assistant handles source accounts, catalog access and streaming; Jellyfin handles the client player and audio transcoding.

**Experimental community plugin, version 0.1.8.0.** Tested with Jellyfin **12.4.0**, Music Assistant **2.10.16**, and Jellyfin Web. This is a working personal project being shared, not an official Jellyfin, Music Assistant or Spotify integration. Other versions and native TV/mobile clients are untested.

## What it does

- Adds a **Music Assistant** channel with tracks, albums, artists, playlists, ambient sounds and search results.
- Adds a floating Music Assistant search/library button to Jellyfin Web.
- Plays MA streams through Jellyfin, including its HTTPS endpoint; clients do not need direct access to MA's stream URL.
- Synchronizes current-item pause/resume, stop and playback position. Native Jellyfin queue next/previous and finite-track paused seeking were tested.
- Works alongside the separately installed [Retro Players](https://github.com/rudydakar/jellyfin-retro-players) plugin; Retro Players is optional and is not bundled.

## Screenshots

Both screenshots show the bridge playing the same Spotify song in Jellyfin Web.

| Standard Jellyfin player | With optional Retro Players |
| --- | --- |
| ![Standard Jellyfin Web player playing All The Small Things](docs/images/standard-jellyfin-player.jpg) | ![Retro Players car-stereo interface playing All The Small Things](docs/images/retro-players.jpg) |

The standard player works without Retro Players. The car-stereo design and equalizer on the right are provided by **[Retro Players by rudydakar](https://github.com/rudydakar/jellyfin-retro-players)**, installed separately; those visuals are not included in this bridge. Click an image to view it at full size. The screenshots omit the browser address bar and private server settings.

## Player appearance and credit

The retro stereo, equalizer, visualizer and other themed player appearances shown in our demonstrations come from **[Retro Players by rudydakar](https://github.com/rudydakar/jellyfin-retro-players)**, a separate optional plugin. Credit for those player designs belongs to that project; they are not part of Music Assistant Bridge and are not included in this download.

On December 17, 2026 we also verified the **standard Jellyfin Web player with the Retro Players script blocked in an isolated browser tab**. Spotify playback, pause/resume, paused seeking, and native next/previous tracks passed. Network events confirmed the Retro Players script was blocked; its server plugin stayed installed, and no restart was needed. The temporary block was removed after testing. This verifies the stock web-player path, not every native TV/mobile client. The bridge supplies the Music Assistant channel/search and audio connection; the retro stereo/equalizer/visualizer appearance still requires the separate Retro Players plugin.

## Read before installing

- Back up Jellyfin's configuration/database before adding plugins. Stop Jellyfin for a consistent backup. Keep the backup outside the active configuration tree when practical.
- Jellyfin and MA must be reachable from each other on a trusted network. The included MA MSX Bridge exposes a LAN companion HTTP/WebSocket service; this plugin does not add authentication to that service. Do not expose port 8099 directly to the Internet.
- The plugin stores its MA access token in Jellyfin's plugin XML configuration. Restrict access to that file and to backups. Use a dedicated non-admin MA account, not a Home Assistant administrator token.
- Only explicitly listed Jellyfin user IDs can use the channel. An empty allowlist permits nobody.
- This is not a complete mirror of MA's queue. Jellyfin owns the visible queue, shuffle and repeat; MA receives the current item. One active MA output is supported per allowed Jellyfin account. Two devices using the same account can interfere.
- Streams are transcoded by Jellyfin to support seeking. This uses server resources and can re-encode compressed audio. Do not assume lossless playback.
- A working source login/catalog does not prove that source can stream. First test your source in Music Assistant.

## Full installation and configuration

See [SETUP.md](SETUP.md) for the complete procedure, including Docker paths, MA account/token creation, virtual-player permissions, Jellyfin user IDs, XML configuration, Spotify Soloist pairing, verification, and removal.

## Download — no build required

Download **[MusicAssistantBridge-0.1.8.0.zip](https://github.com/manismellrubber/jellyfin-music-assistant-bridge/releases/download/v0.1.8.0/MusicAssistantBridge-0.1.8.0.zip)** from the [release page](https://github.com/manismellrubber/jellyfin-music-assistant-bridge/releases/tag/v0.1.8.0). This is an experimental preview for **Jellyfin 12.4.0**.

Extract the ZIP, stop Jellyfin, copy the single plugin DLL into its data plugins directory, and restart. Then follow [SETUP.md](SETUP.md) to connect your Music Assistant server and allow your Jellyfin user. Configuration is still required; no compiler or .NET SDK is needed on the installer's computer.

Use the attached `SHA256SUMS` to verify the ZIP. The ZIP also includes the full setup guide and license. Choose the named plugin ZIP, not GitHub's automatically generated **Source code** archive.

## Build from source (optional)

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
dotnet build Jellyfin.Plugin.MusicAssistantBridge -c Release
```

Copy only `Jellyfin.Plugin.MusicAssistantBridge.dll` from `Jellyfin.Plugin.MusicAssistantBridge/bin/Release/net10.0/` to a new plugin directory in Jellyfin's **data plugins directory**, then restart and configure it. Do not copy Jellyfin's dependency DLLs from the build directory. GitHub Actions also builds a downloadable plugin ZIP artifact; workflow artifacts may require a GitHub sign-in and expire.

## Verification performed

Tests on December 16–17, 2026:

- Release build and JavaScript syntax check.
- Real Spotify song streamed by MA as MP3, decoded successfully by FFmpeg, then played in native Jellyfin Web with Retro Players. Browser tests were muted: decoded/playable audio was verified, room-speaker audibility was not.
- Browse/search, native pause reflected in MA, resume, two-track next/previous, and paused seeking on a finite test track.
- Channel absent for a different existing Jellyfin account; anonymous status requests denied.
- Standard Jellyfin Web player with Retro Players script absent: Spotify playback and pause/resume, paused seek to 41.75 seconds, next to a second song, and previous back to the first. Tests muted; native TV/mobile clients remain untested.

This is a targeted functional check, not a full security audit or a compatibility guarantee. No claim is made for every provider, long-running sessions, multiple users, or all Jellyfin clients.

## Project structure

- `Jellyfin.Plugin.MusicAssistantBridge/`: server plugin and embedded web search UI.
- `SETUP.md`: full setup and troubleshooting.
- `ARCHITECTURE.md`: protocol details and implementation lessons.
- `.github/workflows/build.yml`: build and package the single plugin DLL.

Private deployment helpers, personal server addresses, credentials, user IDs and home-server history are excluded. Only the reviewed player screenshots above are included.

## License and credits

Plugin source: **GPL-2.0-or-later**; see [LICENSE](LICENSE). Jellyfin, Music Assistant, MSX and Retro Players are separate projects under their respective licenses. No Spotify binary, credentials, music or third-party plugin is distributed here. Source-provider terms and subscription requirements still apply.
