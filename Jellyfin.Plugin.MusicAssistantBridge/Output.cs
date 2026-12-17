using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
namespace Jellyfin.Plugin.MusicAssistantBridge;

internal sealed class Output : IDisposable
{
    static readonly ConcurrentDictionary<Guid, Output> Outputs = new();
    internal string ActiveUri { get; set; } = "";
    internal string? SessionId { get; set; }
    internal static Func<Output, string, Task>? RemoteControl;
    bool? lastPaused;
    double lastPosition = double.NaN;
    readonly SemaphoreSlim gate = new(1); ClientWebSocket? socket; readonly Guid user;
    internal string Device => "jellyfin_" + user.ToString("N"); internal string Player => "msx_" + Device;
    Output(Guid u) { user = u; }
    internal static Output For(Guid u) => Outputs.GetOrAdd(u, x => new(x));
    internal async Task<string> Start(string uri, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            socket?.Dispose(); socket = new(); lastPaused = null; lastPosition = double.NaN; ActiveUri = uri; var b = Plugin.Instance.Configuration.BridgeUrl.TrimEnd('/');
            await socket.ConnectAsync(new Uri(b.Replace("https:", "wss:").Replace("http:", "ws:") + "/ws?device_id=" + Device + "&source=web"), ct);
            // The companion finishes registration just after accepting the WebSocket.
            var ready = false; for (int i = 0; i < 50; i++) { var ps = await Rpc.Call("players/all", new { }, ct); if (ps.EnumerateArray().Any(p => Rpc.Str(p, "player_id") == Player && p.TryGetProperty("available", out var a) && a.ValueKind == JsonValueKind.True)) { ready = true; break; } await Task.Delay(100, ct); }
            if (!ready) throw new IOException("The Music Assistant virtual player did not become ready.");
            await Rpc.Call("player_queues/play_media", new { queue_id = Player, media = new[] { uri }, option = "replace" }, ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(25));
            while (true)
            {
                var e = await Rpc.Read(socket, timeout.Token); var type = Rpc.Str(e, "type");
                if (type is "playlist" or "goto_index")
                {
                    var path = type == "playlist" ? Rpc.Str(e, "url") : "/msx/queue-playlist/" + Player + ".json"; var u = new Uri(new Uri(b), path); var join = u.ToString() + (string.IsNullOrEmpty(u.Query) ? "?" : "&") + "device_id=" + Device;
                    using var response = await Rpc.Http.GetAsync(join, ct); response.EnsureSuccessStatusCode(); using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                    var action = doc.RootElement.GetProperty("items")[0].GetProperty("action").GetString()!; var start = action.IndexOf("http", StringComparison.Ordinal); if (start < 0) throw new IOException("Music Assistant returned no audio URL.");
                    var audio = new Uri(action[start..]); if (audio.Host != new Uri(b).Host) throw new IOException("Unexpected Music Assistant stream host.");
                    _ = Drain(socket); return audio.ToString();
                }
                if (type == "play") { _ = Drain(socket); return new Uri(new Uri(b), Rpc.Str(e, "path")).ToString(); }
            }
        }
        catch { socket?.Dispose(); socket = null; try { using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await Rpc.Call("player_queues/stop", new { queue_id = Player }, cleanup.Token); } catch { } throw; }
        finally { gate.Release(); }
    }
    async Task Drain(ClientWebSocket s) { try { while (s.State == WebSocketState.Open) { var e = await Rpc.Read(s, CancellationToken.None); var type = Rpc.Str(e, "type"); if (type is "pause" or "resume" or "stop" && RemoteControl != null) await RemoteControl(this, type); } } catch { } }
    internal async Task Report(bool paused, double seconds, CancellationToken ct)
    {
        if (socket?.State != WebSocketState.Open) return;
        await gate.WaitAsync(ct);
        try
        {
            // MSX ignores position-only messages while paused. A silent internal
            // resume/pause updates a paused seek without restarting the audio source.
            if (paused && lastPaused == true && !double.IsNaN(lastPosition) && Math.Abs(seconds - lastPosition) > 0.5)
            {
                await Rpc.Send(socket, new { type = "resume" }, ct);
                try
                {
                    for (var i = 0; i < 10; i++)
                    {
                        var players = await Rpc.Call("players/all", new { }, ct);
                        if (players.EnumerateArray().Any(p => Rpc.Str(p, "player_id") == Player && Rpc.Str(p, "playback_state") == "playing")) break;
                        await Task.Delay(50, ct);
                    }
                }
                finally
                {
                    using var restore = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    if (socket.State == WebSocketState.Open) await Rpc.Send(socket, new { type = "pause", position = seconds }, restore.Token);
                }
            }
            if (lastPaused != paused)
            {
                await Rpc.Send(socket, new { type = paused ? "pause" : "resume", position = seconds }, ct);
                lastPaused = paused;
            }
            await Rpc.Send(socket, new { type = "position", position = seconds }, ct);
            lastPosition = seconds;
        }
        finally { gate.Release(); }
    }
    internal Task Stop(CancellationToken ct) => Rpc.Call("player_queues/stop", new { queue_id = Player }, ct);
    public void Dispose() { socket?.Dispose(); gate.Dispose(); }
}
