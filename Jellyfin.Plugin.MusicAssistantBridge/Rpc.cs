using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
namespace Jellyfin.Plugin.MusicAssistantBridge;

internal static class Rpc
{
    internal static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    internal static Uri Ws(string url, string path) => new UriBuilder(url) { Scheme = new Uri(url).Scheme == "https" ? "wss" : "ws", Path = path }.Uri;
    internal static async Task<JsonElement> Read(ClientWebSocket s, CancellationToken ct)
    {
        using var b = new MemoryStream(); var buffer = new byte[16384]; WebSocketReceiveResult r;
        do { r = await s.ReceiveAsync(buffer, ct); if (r.MessageType == WebSocketMessageType.Close) throw new IOException("Music Assistant disconnected."); b.Write(buffer, 0, r.Count); if (b.Length > 16 * 1024 * 1024) throw new IOException("Music Assistant response exceeds the size limit."); } while (!r.EndOfMessage);
        using var d = JsonDocument.Parse(b.ToArray()); return d.RootElement.Clone();
    }
    internal static Task Send(ClientWebSocket s, object data, CancellationToken ct) => s.SendAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data)), WebSocketMessageType.Text, true, ct);
    internal static async Task<JsonElement> Response(ClientWebSocket s, string id, CancellationToken ct)
    {
        var chunks = new List<JsonElement>();
        while (true)
        {
            var r = await Read(s, ct); if (!r.TryGetProperty("message_id", out var m) || m.ToString() != id) continue;
            if (r.TryGetProperty("error_code", out _)) throw new InvalidOperationException("Music Assistant rejected the request: " + (r.TryGetProperty("details", out var e) ? e.ToString() : "unknown error"));
            var value = r.GetProperty("result");
            if (r.TryGetProperty("is_last_chunk", out var last) && last.ValueKind == JsonValueKind.False) { if (value.ValueKind == JsonValueKind.Array) chunks.AddRange(value.EnumerateArray().Select(x => x.Clone())); continue; }
            if (chunks.Count == 0) return value.Clone(); if (value.ValueKind == JsonValueKind.Array) chunks.AddRange(value.EnumerateArray().Select(x => x.Clone())); return JsonSerializer.SerializeToElement(chunks);
        }
    }
    internal static async Task<JsonElement> Call(string command, object args, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(30)); ct = timeout.Token;
        var conf = Plugin.Instance.Configuration; if (string.IsNullOrWhiteSpace(conf.AccessToken)) throw new InvalidOperationException("Configure the Music Assistant connection first.");
        using var s = new ClientWebSocket(); await s.ConnectAsync(Ws(conf.ServerUrl, "/ws"), ct); await Read(s, ct);
        await Send(s, new { message_id = "1", command = "auth", args = new { token = conf.AccessToken } }, ct); await Response(s, "1", ct);
        await Send(s, new { message_id = "2", command, args }, ct); return await Response(s, "2", ct);
    }
    internal static string Str(JsonElement e, string p, string fallback = "") => e.TryGetProperty(p, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : fallback;
}
