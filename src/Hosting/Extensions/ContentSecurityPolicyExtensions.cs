using Microsoft.AspNetCore.Builder;

using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class ContentSecurityPolicyExtensions
{
    // AntDesign writes it on every card-type tab; tab dragging is unused, but a blocked handler logs a violation per tab.
    private const string AntDesignTabDragOverHandler = "event.preventDefault();";

    // AntDesign writes it on the "×" of every multi-select tag; blocked, the click also reopens the option list.
    private const string AntDesignTagRemoveClickHandler = "event.stopPropagation()";

    // 'unsafe-eval': Blazor-ApexCharts turns every JS formatter it receives into a function with eval (parseOptions,
    // "@eval"), so without it no ApexCharts chart renders. Inline styles stay allowed: AntDesign, ApexCharts, ECharts and
    // Blazor write style attributes. data: images are the avatars and photos; the YouTube frame is the Settings easter egg.
    // Any other host stays blocked, so the ProLayout settings drawer shows no remote preview pictures.
    public static string Policy { get; } = string.Join("; ",
        "default-src 'self'",
        "script-src 'self' 'unsafe-eval'",
        $"script-src-attr 'unsafe-hashes' '{Sha256Source(AntDesignTabDragOverHandler)}' '{Sha256Source(AntDesignTagRemoveClickHandler)}'",
        "style-src 'self' 'unsafe-inline'",
        "img-src 'self' data: blob:",
        "font-src 'self' data:",
        "connect-src 'self'",
        "media-src 'self'",
        "frame-src https://www.youtube.com",
        "object-src 'none'",
        "base-uri 'self'");

    private static string Sha256Source(string script) =>
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));

    extension(IApplicationBuilder app)
    {
        public IApplicationBuilder UseContentSecurityPolicy() =>
            app.Use(async (context, next) =>
            {
                // Set as the response starts: the exception handler and the status-code pages clear the headers first.
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.ContentSecurityPolicy = Policy;
                    return Task.CompletedTask;
                });
                await next(context).ConfigureAwait(false);
            });
    }
}
