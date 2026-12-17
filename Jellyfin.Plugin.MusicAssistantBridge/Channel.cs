using System.Text;
using System.Text.Json;
using MediaBrowser.Controller.Channels;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Channels;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;
using MediaBrowser.Model.Entities;
namespace Jellyfin.Plugin.MusicAssistantBridge;

public sealed class MusicChannel : IChannel, IRequiresMediaInfoCallback, IHasCacheKey
{
    internal record Key(string User, string Kind, string Uri = "", string Item = "", string Provider = "library");
    internal static string Encode(Key k) => Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(k))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    internal static Key Decode(string s) { s = s.Replace('-', '+').Replace('_', '/'); s = s.PadRight((s.Length + 3) / 4 * 4, '='); return JsonSerializer.Deserialize<Key>(Convert.FromBase64String(s)) ?? throw new FormatException("Invalid item."); }
    public string Name => "Music Assistant"; public string Description => "Your Music Assistant library, played through Jellyfin."; public string DataVersion => typeof(Plugin).Assembly.GetName().Version!.ToString(); public string HomePageUrl => "https://music-assistant.io";
    public ChannelParentalRating ParentalRating => ChannelParentalRating.GeneralAudience;
    public bool IsEnabledFor(string userId) => Guid.TryParse(userId, out var u) && Plugin.Allowed(u);
    public InternalChannelFeatures GetChannelFeatures() => new() { MediaTypes = [ChannelMediaType.Audio], ContentTypes = [ChannelMediaContentType.Song], MaxPageSize = 100, AutoRefreshLevels = 0, SupportsContentDownloading = false };
    public IEnumerable<ImageType> GetSupportedChannelImages() => [];
    public Task<DynamicImageResponse> GetChannelImage(ImageType t, CancellationToken ct) => Task.FromResult(new DynamicImageResponse());
    public string? GetCacheKey(string? userId)
    {
        Guid.TryParse(userId, out var user);
        var term = SearchQueries.Values.GetValueOrDefault(user, "");
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(term)))[..16];
        return $"{DataVersion}-{user:N}-{SearchQueries.Version}-{hash}";
    }
    static ChannelItemInfo Folder(string user, string name, string kind, JsonElement? x = null)
    {
        var e = x ?? default;
        var k = new Key(user, kind, x.HasValue ? Rpc.Str(e, "uri") : "", x.HasValue ? Rpc.Str(e, "item_id") : "", x.HasValue ? Rpc.Str(e, "provider", "library") : "library");
        if (kind == "search") k = k with { Uri = SearchQueries.Values.GetValueOrDefault(Guid.Parse(user), ""), Item = SearchQueries.Version.ToString() };
        return new() { Id = Encode(k), Name = name, Type = ChannelItemType.Folder, ImageUrl = x.HasValue ? Image(e) : null };
    }
    static string? Image(JsonElement e) { if (e.TryGetProperty("metadata", out var m) && m.TryGetProperty("images", out var a) && a.ValueKind == JsonValueKind.Array) foreach (var i in a.EnumerateArray()) { var p = Rpc.Str(i, "path"); if (Uri.TryCreate(p, UriKind.Absolute, out var u) && u.Scheme == "https") return p; } return null; }
    internal static ChannelItemInfo Map(string user, JsonElement e)
    {
        var type = Rpc.Str(e, "media_type", "track"); var name = Rpc.Str(e, "name"); if (type is "album" or "artist" or "playlist") return Folder(user, name, type, e);
        var uri = Rpc.Str(e, "uri"); var artists = e.TryGetProperty("artists", out var ar) && ar.ValueKind == JsonValueKind.Array ? ar.EnumerateArray().Select(a => Rpc.Str(a, "name")).ToList() : new List<string>();
        return new() { Id = Encode(new(user, "audio", uri)), Name = name, Type = ChannelItemType.Media, MediaType = ChannelMediaType.Audio, ContentType = ChannelMediaContentType.Song, ImageUrl = Image(e), Artists = artists, RunTimeTicks = double.TryParse(Rpc.Str(e, "duration"), out var d) && d > 0 ? (long)(d * TimeSpan.TicksPerSecond) : null, ProviderIds = new() { ["MusicAssistantUri"] = uri, ["MusicAssistantUser"] = user }, IsLiveStream = type is "radio" or "sound_effect" };
    }
    public async Task<ChannelItemResult> GetChannelItems(InternalChannelItemQuery query, CancellationToken ct)
    {
        if (!Plugin.Allowed(query.UserId)) return new() { Items = [], TotalRecordCount = 0 };
        var user = query.UserId.ToString("N"); var offset = Math.Max(0, query.StartIndex ?? 0); var limit = Math.Clamp(query.Limit ?? 100, 1, 100);
        if (string.IsNullOrEmpty(query.FolderId)) { var roots = new[] { ("Tracks", "tracks"), ("Albums", "albums"), ("Artists", "artists"), ("Playlists", "playlists"), ("Ambient sounds", "ambient"), ("Search results", "search") }; return new() { Items = roots.Select(x => Folder(user, x.Item1, x.Item2)).ToList(), TotalRecordCount = roots.Length }; }
        var key = Decode(query.FolderId); if (key.User != user) throw new UnauthorizedAccessException(); JsonElement result; bool localPage = false;
        switch (key.Kind)
        {
            case "tracks": case "albums": case "artists": case "playlists": result = await Rpc.Call("music/" + key.Kind + "/library_items", new { limit, offset }, ct); break;
            case "album": result = await Rpc.Call("music/albums/album_tracks", new { item_id = key.Item, provider_instance_id_or_domain = key.Provider }, ct); localPage = true; break;
            case "artist": return new() { Items = new[] { ("Tracks", "artist_tracks"), ("Albums", "artist_albums") }.Select(x => new ChannelItemInfo { Id = Encode(key with { Kind = x.Item2 }), Name = x.Item1, Type = ChannelItemType.Folder }).ToList(), TotalRecordCount = 2 };
            case "artist_tracks": case "artist_albums": result = await Rpc.Call("music/artists/" + key.Kind, new { item_id = key.Item, provider_instance_id_or_domain = key.Provider }, ct); localPage = true; break;
            case "playlist": result = await Rpc.Call("music/playlists/playlist_tracks", new { item_id = key.Item, provider_instance_id_or_domain = key.Provider }, ct); localPage = true; break;
            case "ambient": result = await Rpc.Call("music/browse", new { path = "ambient_sounds://" }, ct); localPage = true; break;
            case "search":
                var term = key.Uri; if (string.IsNullOrEmpty(term)) return new() { Items = [], TotalRecordCount = 0 };
                result = await Rpc.Call("music/search", new { search_query = term, limit = 50 }, ct); var found = new List<JsonElement>(); foreach (var type in new[] { "tracks", "albums", "artists", "playlists", "radio", "sound_effects" }) if (result.TryGetProperty(type, out var part) && part.ValueKind == JsonValueKind.Array) found.AddRange(part.EnumerateArray().Select(x => x.Clone())); result = JsonSerializer.SerializeToElement(found); localPage = true; break;
            default: return new() { Items = [], TotalRecordCount = 0 };
        }
        var all = result.EnumerateArray().Where(e => Rpc.Str(e, "name") != "..").ToList(); if (localPage) all = all.Skip(offset).Take(limit).ToList();
        return new() { Items = all.Select(e => Map(user, e)).ToList(), TotalRecordCount = offset + all.Count + (all.Count == limit ? 1 : 0) };
    }
    public async Task<IEnumerable<MediaSourceInfo>> GetChannelItemMediaInfo(string id, CancellationToken ct)
    {
        var k = Decode(id); var u = Guid.Parse(k.User); if (!Plugin.Allowed(u) || k.Kind != "audio") throw new UnauthorizedAccessException(); var output = Output.For(u); var source = "ma-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(id))).ToLowerInvariant()[..24]; var url = await output.Start(k.Uri, ct);
        return [new() { Id = source, Path = url, Protocol = MediaProtocol.Http, Container = "mp3", SupportsDirectPlay = false, SupportsDirectStream = false, SupportsTranscoding = true, IsRemote = true, MediaStreams = [new() { Type = MediaStreamType.Audio, Codec = "mp3", Channels = 2, SampleRate = 44100, BitRate = 320000, Index = 0 }] }];
    }
}
internal static class SearchQueries { internal static long Version; internal static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, string> Values = new(); }
