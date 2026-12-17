using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
namespace Jellyfin.Plugin.MusicAssistantBridge;

[ApiController]
[Authorize]
[Route("MusicAssistantBridge")]
public sealed class BridgeController : ControllerBase
{
    Guid Current() => Guid.TryParse(User.FindFirstValue("Jellyfin-UserId"), out var u) && Plugin.Allowed(u) ? u : Guid.Empty;
    public record SearchInput(string Query);
    [HttpPost("Search")]
    public IActionResult Search([FromBody] SearchInput input) { var u = Current(); if (u == Guid.Empty) return Forbid(); var q = input.Query?.Trim() ?? ""; if (q.Length is < 1 or > 200) return BadRequest("Use 1–200 characters."); SearchQueries.Values[u] = q; Interlocked.Increment(ref SearchQueries.Version); return Ok(new { message = "Open Music Assistant → Search results in Jellyfin.", query = q }); }
    [AllowAnonymous]
    [HttpGet("music-assistant-bridge.js")]
    public IActionResult Script() => File(typeof(Plugin).Assembly.GetManifestResourceStream("Jellyfin.Plugin.MusicAssistantBridge.Web.client.js")!, "application/javascript");
    [HttpGet("Status")]
    public async Task<IActionResult> Status(CancellationToken ct) { if (Current() == Guid.Empty) return Forbid(); var result = await Rpc.Call("providers", new { }, ct); return Ok(new { connected = true, providers = result.EnumerateArray().Select(p => new { domain = Rpc.Str(p, "domain"), available = Rpc.Str(p, "available") }) }); }
}
