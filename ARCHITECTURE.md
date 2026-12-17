# Architecture and implementation notes

## Data flow

```
Jellyfin Web/native client
  → Jellyfin Music Assistant channel and native player
  → plugin server (MA user token stays here)
  → MA WebSocket API + MSX companion virtual output
  → configured MA source provider
  → MSX audio stream → Jellyfin transcoder → client
```

`MusicChannel` is explicitly registered as `IChannel`. It maps MA records into Jellyfin channel folders/items. `BridgeController` authenticates the current Jellyfin user for search/status; the embedded script endpoint is public static code, not a credential endpoint. `WebInjection` injects the search button into Jellyfin Web's HTML response without editing files in the container image. This middleware depends on Jellyfin's web layout and may need adjustment in a future version. Reverse proxies with independent HTML compression/cache policies may also affect it.

`Rpc` opens a direct MA WebSocket connection, authenticates using the configured MA user token, correlates response IDs and joins chunked array responses. It does not use Home Assistant's admin API at runtime. A response-size cap and request timeouts limit indefinite reads.

`Output` creates one virtual MSX device per Jellyfin user GUID. It waits for registration/availability before requesting playback. MSX notifications can be `playlist`, `play` or `goto_index`; the last is required when replacing tracks on an existing output. The resulting stream goes through Jellyfin's native transcoder because the upstream HTTP stream does not provide normal file-style Range seeking. This is not a local music-file downloader.

`PlaybackSync` associates native playback with the item's `MusicAssistantUri`/`MusicAssistantUser` provider IDs. Jellyfin can overwrite custom MediaSource IDs, so those are not used to identify the source. Stop is debounced for 1.2 seconds and checks current session/URI to avoid stopping a new track during a seek/queue transition. Paused progress requires an internal MSX resume/pause-with-position exchange because position-only messages are ignored while paused.

Search state is per Jellyfin account. Folder IDs include query/revision and `IHasCacheKey` changes as searches change. The browser explicitly includes current user ID in channel lookups. This avoids stale cached search folders, but old result links can expire. Supported audio-related result groups are selected explicitly; no audiobook/podcast navigation is implemented.

## Access boundaries

- An explicit Jellyfin user-ID allowlist gates the channel and custom search/status API.
- A separate non-admin MA account should have access only to the required virtual output(s).
- The configured token is stored in server plugin XML; it is not embedded in JavaScript.
- MSX itself is a trusted-LAN companion service. This project does not add Internet-facing authentication to it.
- Allowlisting a Jellyfin account does not create a separate MA catalog identity or Spotify account for it.

## Known limitations and follow-up work

One output per allowed Jellyfin account; concurrent devices using one account are unsupported. Native queue/shuffle/repeat belongs to Jellyfin; full external MA queue mirroring is not implemented. Only native Jellyfin Web was tested. No settings form, signed release, automatic plugin-update manifest, or broad provider compatibility suite is included. Progress/remote-control errors are logged by exception type to avoid dumping credentials. Lifecycle/resource behavior under sustained multi-user load has not been characterized.

The embedded `ma_bridge_test=1` URL flag mutes HTML media on play for deliberate browser tests; normal links do not include it. It is a testing aid, not a sound-safety boundary.

## Reproducing the functional check

Use an isolated output and low/muted client volume. Start with an MA ambient source, then a finite known working track. Check advancing native time, native pause → MA paused, resume, two-item native queue next/previous, and paused seeking. Check a non-allowlisted Jellyfin user cannot see the channel and anonymous `/MusicAssistantBridge/Status` returns 401. Test the source's actual decoded audio, not just metadata or the provider's 'available' flag. Do not publish configuration files or raw authentication logs with test reports.
