using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
namespace Jellyfin.Plugin.MusicAssistantBridge;

public sealed class Configuration : BasePluginConfiguration
{
    public string ServerUrl { get; set; } = "";
    public string BridgeUrl { get; set; } = "";
    public string AccessToken { get; set; } = "";
    public string[] AllowedUserIds { get; set; } = [];
}
public sealed class Plugin : BasePlugin<Configuration>
{
    public static Plugin Instance { get; private set; } = null!;
    public Plugin(IApplicationPaths p, IXmlSerializer s) : base(p, s) { Instance = this; }
    public override string Name => "Music Assistant Bridge";
    public override Guid Id => Guid.Parse("0dc4c637-98f6-41f2-892a-49635b455d9b");
    public override string Description => "Browse Music Assistant and play through Jellyfin. Music Assistant handles source authentication and streaming.";
    public static bool Allowed(Guid id) => Instance.Configuration.AllowedUserIds.Any(x => Guid.TryParse(x, out var g) && g == id);
}
