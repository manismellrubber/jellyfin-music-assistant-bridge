# Complete setup guide

This guide assumes a working Jellyfin 12.4 server and Music Assistant 2.10.16. Screens and paths vary by installation. Do not upgrade an existing server simply to match this guide without checking its own upgrade instructions and backups.

## 1. Prepare and back up

1. Confirm Jellyfin's version in Dashboard and MA's version in its Settings/About screen.
2. Stop Jellyfin, back up its entire configuration/data directory, verify the archive can be read, then start Jellyfin again. Include databases and plugin configuration. A DLL backup alone cannot undo a Jellyfin database migration.
3. Note Jellyfin's **data** directory from Dashboard/Paths or startup logs. Common Docker layouts put plugins at `/config/data/plugins`; other installations use a different data path. Do not assume every image uses `/config/plugins`.
4. Confirm Jellyfin can reach MA's server URL on port 8095. Home Assistant's ingress URL is an interactive UI route; configure the bridge with MA's directly reachable server URL instead.

Do not forward additional router ports for this setup. An existing private HTTPS gateway for Jellyfin can be used normally.

## 2. Enable Music Assistant's MSX Bridge

In Music Assistant Settings, find the **MSX Bridge** companion/provider and enable it.

Tested settings:

| Setting | Value |
| --- | --- |
| Companion HTTP port | 8099 |
| Output audio format | MP3 |
| Sendspin bridging | Off |
| Player grouping | Off |

This must be the MSX Bridge implementation available in the tested MA release. Older releases without it are unsupported. Let MA finish loading the provider. If port 8099 is already taken, choose an available port and use it consistently in `BridgeUrl`.

Docker note: Jellyfin's `localhost` is its own container, not the MA container or host. Use a reachable host address or a shared Docker network hostname. MA's returned stream URLs must also be reachable by Jellyfin. This bridge does not repair incorrect MA advertised addresses or firewall rules.

The companion is a trusted-LAN service. Do not publish it through an unrestricted proxy or router port forward.

## 3. Create a dedicated Music Assistant account and token

Use MA's own user/authentication management, not a Home Assistant long-lived token:

1. Create a dedicated **non-admin** MA user, for example `jellyfin_bridge`.
2. Sign in as that MA user and create an access token using MA's token management. Menu labels may differ by release. Copy the token privately.
3. Initially give the account only the permissions needed to browse its library and create/control its Jellyfin virtual output. If MA supports a player filter, follow the bootstrap procedure in step 7 to restrict it to that output.
4. Keep your ordinary MA administrator account available for setup. The plugin does not need its token.

The token is sent by the Jellyfin server to the configured MA WebSocket API. Anyone able to read the plugin XML or backups can obtain it. Rotate it in MA if accidentally shared, then update the XML and restart Jellyfin. Do not attach the XML to a public issue.

## 4. Find the allowed Jellyfin user ID

The allowlist uses a Jellyfin user **GUID**, not a username:

1. In Jellyfin Dashboard → Users, open the account that should use the bridge.
2. Obtain its ID from the user-editor URL when available, or inspect the authenticated administrator API `GET /Users` and match the account's name.
3. Use the 32-character GUID without hyphens for the player-ID calculation below. The allowlist itself accepts GUIDs with or without hyphens.
4. Repeat only for accounts you intentionally want to allow. Each gets its own virtual MA output, but all share the configured MA service account.

Do not enable Jellyfin's unauthenticated/anonymous access as a workaround. No account password needs to be shared with this plugin.

## 5. Download and install the DLL (no build required)

Download [MusicAssistantBridge-0.1.8.0.zip](https://github.com/manismellrubber/jellyfin-music-assistant-bridge/releases/download/v0.1.8.0/MusicAssistantBridge-0.1.8.0.zip) and `SHA256SUMS` from the [versioned release](https://github.com/manismellrubber/jellyfin-music-assistant-bridge/releases/tag/v0.1.8.0). No GitHub sign-in or build tools are needed for public release downloads.

Verify the ZIP before extracting:

Linux:

```sh
sha256sum -c SHA256SUMS
```

macOS:

```sh
shasum -a 256 -c SHA256SUMS
```

Windows PowerShell (compare the printed hash with SHA256SUMS):

```powershell
Get-FileHash .\MusicAssistantBridge-0.1.8.0.zip -Algorithm SHA256
```

Extract the ZIP. It contains a single `Jellyfin.Plugin.MusicAssistantBridge.dll`, setup/readme/license documents and a checksum of the DLL. Follow **Install the DLL** below. Do not choose GitHub's automatic Source code ZIP; that is for developers.

### Optional: build from source


From a clone or downloaded source archive with .NET 10 SDK installed:

```sh
dotnet build Jellyfin.Plugin.MusicAssistantBridge -c Release
```

The DLL is:

```
Jellyfin.Plugin.MusicAssistantBridge/bin/Release/net10.0/Jellyfin.Plugin.MusicAssistantBridge.dll
```

### Install the DLL

Stop Jellyfin. Create a plugin subdirectory, for example:

```
<JELLYFIN_DATA>/plugins/MusicAssistantBridge/
```

Place **only the plugin DLL** there. Preserve the directory ownership needed by Jellyfin. Start Jellyfin; it should appear as Music Assistant Bridge in Dashboard → Plugins. The initial empty configuration intentionally denies everyone.

Alternatively, download the ZIP from a successful GitHub Actions build's **Artifacts**, extract its single DLL, and install the same way. A source ZIP from GitHub's Code button is not a built plugin. Never leave two versions of the DLL in active plugin directories.

## 6. Configure the plugin XML

This early release has **no plugin configuration form**. After Jellyfin loads the plugin once, stop Jellyfin and create/edit:

```
<JELLYFIN_DATA>/plugins/configurations/Jellyfin.Plugin.MusicAssistantBridge.xml
```

An illustrative Docker path is `/config/data/plugins/configurations/Jellyfin.Plugin.MusicAssistantBridge.xml`. Confirm your own path rather than creating a second unused configuration tree.

Use:

```xml
<?xml version="1.0" encoding="utf-8"?>
<Configuration xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
               xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <ServerUrl>http://music-assistant.example:8095</ServerUrl>
  <BridgeUrl>http://music-assistant.example:8099</BridgeUrl>
  <AccessToken>REPLACE_WITH_YOUR_MA_USER_TOKEN</AccessToken>
  <AllowedUserIds>
    <string>REPLACE_WITH_YOUR_JELLYFIN_USER_GUID</string>
  </AllowedUserIds>
</Configuration>
```

- Replace both `.example` hosts with the actual addresses reachable **from Jellyfin**.
- `ServerUrl` is MA's API server, not Home Assistant's port 8123 or ingress path.
- `BridgeUrl` is the MSX companion, normally the same host on 8099.
- `AccessToken` belongs to the dedicated MA account.
- Add a separate `<string>` for each allowed Jellyfin user.
- Escape XML special characters if present (`&` becomes `&amp;`, `<` becomes `&lt;`). Do not paste JSON into XML.
- Leave any existing unrelated Jellyfin configuration alone. Edit while Jellyfin is stopped so it cannot overwrite the file on shutdown.

On Linux, set the file owner to the account/container UID running Jellyfin and restrict permissions to that owner, for example mode `600`. Applying mode 600 without correct ownership can make the plugin unable to read its token. On Windows, restrict the file ACL to the service account and appropriate administrators.

Start Jellyfin again and sign in as an allowed user.

## 7. Bootstrap and restrict the virtual player

Each allowed Jellyfin user gets the deterministic IDs:

```
device_id = jellyfin_<JELLYFIN_USER_GUID_WITHOUT_HYPHENS>
MA player = msx_jellyfin_<JELLYFIN_USER_GUID_WITHOUT_HYPHENS>
```

1. Open Jellyfin's Music Assistant channel and try one short ambient sound. This opens an MSX connection and registers the virtual player.
2. In MA's administrator UI, find the new MSX Jellyfin player. Confirm the suffix matches the intended Jellyfin user GUID.
3. Restrict the dedicated MA account's player filter/permissions to that player. For multiple allowed Jellyfin users, include their corresponding players only.
4. Stop the test and verify another attempt still works with the restriction in place.

If MA will not allow the first registration under a restricted account, briefly allow only the bootstrap permissions needed, register the output, then immediately narrow its player filter. Do not leave the dedicated account as an unrestricted administrator. If your MA release cannot support this bootstrap/restriction model, stop here rather than borrowing an HA admin token.

House speakers are not required for the test: this virtual output streams to Jellyfin, which plays on its selected client.

## 8. Spotify: optional Soloist setup

Do this in Music Assistant; the Jellyfin plugin does not authenticate directly with Spotify. Other MA providers can be used without Spotify.

On the tested account, the community librespot backend could browse Spotify but streaming failed with `audio key` / `No Ogg capture pattern found`. The following approved Soloist flow produced working audio:

1. In MA, open the Spotify provider and choose **Reconfigure**.
2. Complete the Spotify account authorization in the browser and return to MA.
3. On **Choose how Spotify audio is played**, explicitly select **Spotify Soloist (official)**.
4. Read MA's warning and the current Spotify terms yourself. MA warns this usage may violate Spotify's terms. Only continue if you accept the terms and consent to MA downloading, running, keeping and updating the official Spotify binary. This repository grants no permission on Spotify's behalf.
5. Open the official [Soloist API key page](https://developer.spotify.com/dashboard/soloist) with the same eligible Spotify Premium account. Accept any required terms yourself. Reuse an existing key if appropriate; do not rotate/revoke a working key just to follow this guide. Do not post it in an issue.
6. Enter the Soloist key in MA and continue.
7. When MA advertises **Music Assistant Pairing**, open Spotify on a phone/computer on the same LAN and signed in to the same Spotify account. Play any song, open **Connect to a device**, then select **Music Assistant Pairing**.
8. Pairing must occur within five minutes. The wizard advances automatically after it succeeds. If it expires, restart that pairing step; a normal library login is not a substitute.
9. At **You're all set**, leave **Use my own Spotify developer key (advanced, optional)** unchecked unless you independently need that feature. That optional browsing API setting is separate from the required Soloist key.
10. Click **Finish**, wait for **All set!**, then **Done**. Wait for the provider to reload before testing.
11. Test an actual Spotify song in MA and then Jellyfin. Album art, a populated library, or an 'available' provider alone is not proof of playable audio.

Important diagnostic correction: MA's `config/providers/get` response exposes editable settings and can omit setup/authentication state. Missing `playback_backend` or `soloist_session_dir` keys alone do not establish which backend/session is active. Use actual playback and current logs.

## 9. Use and verify

1. Refresh Jellyfin Web after the plugin restart, sign in as an allowed account, and open **Music Assistant** on the home page.
2. Browse Tracks, Albums, Artists or Playlists. Use the floating **Music Assistant** button for source search or to return to the channel.
3. Start a known working track at a low volume. Confirm playback time advances, then pause/resume.
4. Try a two-track native Jellyfin queue and next/previous. For a finite track, pause and seek to a different point.
5. If you use Retro Players, install it separately from its official repository. The standard Jellyfin Web player was separately tested on December 17, 2026 with the Retro Players script blocked in an isolated tab: playback, pause/resume, seeking and next/previous passed. The server plugin stayed installed; native TV/mobile clients remain untested. The retro stereo/equalizer/visualizer belongs to [Retro Players by rudydakar](https://github.com/rudydakar/jellyfin-retro-players), not this bridge. It is optional and not bundled.
6. Sign in as a non-allowlisted account: it should not have the channel or an authorized search/status endpoint.

Jellyfin's generic search is not the source-catalog search UI. Old custom search-result links may expire after a newer search; use the floating button to generate a new one.

## 10. Troubleshooting

| Symptom | Check |
| --- | --- |
| Plugin absent or failed to load | Jellyfin 12.4 compatibility; DLL directly inside one plugin subdirectory; restart; startup logs. |
| No Music Assistant channel | Correct Jellyfin user GUID in allowlist; XML path/root; file readable by Jellyfin; MA token; sign-in account. Empty allowlist denies all. |
| Search button absent | Refresh Jellyfin Web; authorized channel account; connection/status success; proxy must allow the plugin script and HTML injection. Native apps do not get the floating web button. |
| Channel lists music, playback fails | Test the same source in MA first; provider subscription/auth; MSX companion enabled; output player permissions; stream URL reachable from Jellyfin. |
| Spotify audio-key or invalid Ogg errors | Verify the full Soloist pairing and Finish flow, not just account login; inspect current provider logs. |
| Virtual player never becomes ready | MA MSX enabled/port; Jellyfin-to-MA WebSocket connectivity; dedicated-account player permissions; matching GUID-derived ID. |
| Wrong host or connection refused | Container localhost confusion, MA advertised host, firewall, companion port. Do not open router ports as a fix. |
| Pause/seek behaves strangely | Use a finite track; live sounds/radio may not be seekable; ensure only one device uses that Jellyfin account. |
| New searches show old/no results | Use the floating button for a fresh query; reload browser after plugin updates; do not bookmark a transient search folder. |
| Frequent audio stalls/high CPU | Inspect Jellyfin FFmpeg logs and CPU load; audio is intentionally transcoded. |
| Works in browser but not TV app | Native TV/mobile compatibility is untested; separate Jellyfin client limitations from MA source errors. |

For an issue, include Jellyfin/MA/plugin versions, client type, source provider, steps, and a short redacted error excerpt. Remove tokens, cookies, personal paths, hostnames/IPs and private media/library information. Never upload a raw configuration archive.

## 11. Update, disable or remove

Back up first. Stop Jellyfin, replace the single plugin DLL with a compatible build (remove the prior active copy), and restart. Preserve your configuration. There is no automatic update repository configured by these instructions.

To disable/remove, stop Jellyfin and move its plugin directory outside the active plugins tree. Restart Jellyfin. If permanently removing it, revoke only its dedicated MA token, remove only its dedicated virtual players/account if no longer used, and disable MSX only if nothing else depends on it. Music libraries and source accounts do not need deleting. Never delete your media to uninstall a plugin.
