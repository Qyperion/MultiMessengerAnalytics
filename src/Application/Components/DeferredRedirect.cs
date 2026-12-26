using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components;

public sealed class DeferredRedirect
{
    private string? _pendingUrl;

    public void Request(HttpContext? httpContext, string url)
    {
        if (httpContext is { Response.HasStarted: false })
        {
            httpContext.Response.Redirect(url);
            return;
        }

        _pendingUrl = url;
    }

    public void OnAfterFirstRender(NavigationManager navigation, bool firstRender)
    {
        // Replace, or Back lands on the redirecting page and bounces forward again.
        if (firstRender && _pendingUrl is { } url)
            navigation.NavigateTo(url, forceLoad: false, replace: true);
    }
}
