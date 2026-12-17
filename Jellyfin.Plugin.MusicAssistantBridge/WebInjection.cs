using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
namespace Jellyfin.Plugin.MusicAssistantBridge;

public sealed class WebInjection : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, following) =>
        {
            var path = context.Request.Path.Value ?? ""; if (!HttpMethods.IsGet(context.Request.Method) || !(path.EndsWith("/web", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/web/", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase))) { await following(); return; }
            context.Request.Headers.Remove("Accept-Encoding"); context.Request.Headers.Remove("If-None-Match"); context.Request.Headers.Remove("If-Modified-Since");
            var original = context.Response.Body; using var buffer = new MemoryStream(); context.Response.Body = buffer; try { await following(); } finally { context.Response.Body = original; }
            var bytes = buffer.ToArray(); if (context.Response.StatusCode == 200 && (context.Response.ContentType ?? "").Contains("text/html", StringComparison.OrdinalIgnoreCase))
            {
                var html = Encoding.UTF8.GetString(bytes); if (!html.Contains("music-assistant-bridge.js", StringComparison.Ordinal)) html = html.Replace("</body>", "<script src=\"../MusicAssistantBridge/music-assistant-bridge.js\" defer></script></body>", StringComparison.OrdinalIgnoreCase);
                bytes = Encoding.UTF8.GetBytes(html); context.Response.ContentLength = bytes.Length; context.Response.Headers.Remove("ETag"); context.Response.Headers.Remove("Last-Modified");
            }
            await original.WriteAsync(bytes);
        }); next(app);
    };
}
