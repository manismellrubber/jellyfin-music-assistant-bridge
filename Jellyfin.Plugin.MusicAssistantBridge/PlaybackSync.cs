using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using MediaBrowser.Controller;
using MediaBrowser.Model.Session;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
namespace Jellyfin.Plugin.MusicAssistantBridge;

public sealed class Registration : IPluginServiceRegistrator { public void RegisterServices(IServiceCollection s, IServerApplicationHost a) { s.AddSingleton<MediaBrowser.Controller.Channels.IChannel, MusicChannel>(); s.AddHostedService<PlaybackSync>(); s.AddTransient<Microsoft.AspNetCore.Hosting.IStartupFilter, WebInjection>(); } }
public sealed class PlaybackSync(ISessionManager sessions, ILogger<PlaybackSync> logger) : IHostedService
{
    public Task StartAsync(CancellationToken ct) { sessions.PlaybackStart += Progress; sessions.PlaybackProgress += Progress; Output.RemoteControl = Remote; sessions.PlaybackStopped += Stopped; return Task.CompletedTask; }
    public Task StopAsync(CancellationToken ct) { sessions.PlaybackStart -= Progress; sessions.PlaybackProgress -= Progress; Output.RemoteControl = null; sessions.PlaybackStopped -= Stopped; return Task.CompletedTask; }
    static Guid User(PlaybackProgressEventArgs e) => e.Item?.ProviderIds.TryGetValue("MusicAssistantUser", out var id) == true && Guid.TryParse(id, out var u) && Plugin.Allowed(u) ? u : Guid.Empty;
    async void Progress(object? sender, PlaybackProgressEventArgs e) { var u = User(e); if (u == Guid.Empty) return; try { var output = Output.For(u); if (!e.Item.ProviderIds.TryGetValue("MusicAssistantUri", out var uri) || output.ActiveUri != uri) return; output.SessionId = e.Session?.Id; using var c = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await output.Report(e.IsPaused, (e.PlaybackPositionTicks ?? 0) / (double)TimeSpan.TicksPerSecond, c.Token); } catch (Exception ex) { logger.LogWarning("Music Assistant progress sync failed ({Type}).", ex.GetType().Name); } }
    async void Stopped(object? sender, PlaybackStopEventArgs e) { var u = User(e); if (u == Guid.Empty || e.PlayedToCompletion) return; try { var output = Output.For(u); if (!e.Item.ProviderIds.TryGetValue("MusicAssistantUri", out var uri) || output.ActiveUri != uri) return; await Task.Delay(1200); if (output.ActiveUri != uri || sessions.Sessions.Any(s => s.Id == e.Session?.Id && s.NowPlayingItem?.ProviderIds.TryGetValue("MusicAssistantUri", out var playing) == true && playing == uri)) return; using var c = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await output.Stop(c.Token); } catch (Exception ex) { logger.LogWarning("Music Assistant stop sync failed ({Type}).", ex.GetType().Name); } }
    async Task Remote(Output output, string type) { if (output.SessionId is not { } id || !sessions.Sessions.Any(s => s.Id == id && s.NowPlayingItem != null)) return; var command = type switch { "pause" => PlaystateCommand.Pause, "resume" => PlaystateCommand.Unpause, _ => PlaystateCommand.Stop }; using var ct = new CancellationTokenSource(TimeSpan.FromSeconds(5)); try { await sessions.SendPlaystateCommand("", id, new PlaystateRequest { Command = command }, ct.Token); } catch (Exception ex) { logger.LogWarning("Music Assistant remote control failed ({Type}).", ex.GetType().Name); } }
}
