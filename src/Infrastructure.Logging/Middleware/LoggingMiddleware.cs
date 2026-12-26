using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Http.Features;

using Serilog;

using System.Diagnostics;

namespace MultiMessengerAnalytics.Infrastructure.Logging.Middleware;

public class LoggingMiddleware(RequestDelegate next)
{
    private const string MessageTemplate = "[{RemoteIp}:{RemotePort}] {RequestMethod} {Route} responded {StatusCode} in {Elapsed:0.0000} ms";

    private static readonly string[] NoisePathPrefixes =
        ["/_framework", "/_content", "/_blazor", "/_vs", "/css", "/js", "/lib"];

    private static readonly HashSet<string> StaticAssetExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".css", ".js", ".map", ".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico", ".webp", ".woff", ".woff2", ".ttf", ".eot",
    };

    public async Task Invoke(HttpContext context)
    {
        var requestUri = context.Request.GetDisplayUrl();

        var connection = context.Features.Get<IHttpConnectionFeature>();

        var start = Stopwatch.GetTimestamp();

        // Until the page has answered: what throws is answered by the error handler outside.
        var statusCode = StatusCodes.Status500InternalServerError;
        try
        {
            await next.Invoke(context).ConfigureAwait(false);
            statusCode = context.Response.StatusCode;
        }
        finally
        {
            if (!IsNoiseRequest(context.Request.Path.Value))
            {
                Log.Information(
                    MessageTemplate,
                    connection?.RemoteIpAddress,
                    connection?.RemotePort,
                    context.Request.Method,
                    requestUri,
                    statusCode,
                    Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
        }
    }

    private static bool IsNoiseRequest(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return false;

        foreach (var prefix in NoisePathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        var lastDot = path.LastIndexOf('.');
        return lastDot >= 0 && StaticAssetExtensions.Contains(path[lastDot..]);
    }
}
