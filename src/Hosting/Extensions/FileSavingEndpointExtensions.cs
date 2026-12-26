using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;

using MultiMessengerAnalytics.Hosting.Services;

using Serilog;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class FileSavingEndpointExtensions
{
    /// <summary>As <c>js/desktop-window.js</c> asks for them.</summary>
    internal const string Address = "/window/save";

    /// <summary>A header and not a part of the address, which the log keeps: a file may be named after a chat.</summary>
    internal const string NameHeader = "File-Name";

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>Takes a file from the page and puts it into the user's folder, for a window whose browser control saves
        /// none. Only for a host that lets nobody but its window in (<see cref="BrowserAdmission"/>): the endpoint asks
        /// for no sign-in and no antiforgery token.</summary>
        public IEndpointConventionBuilder MapFileSaving(DownloadsFolder folder) =>
            endpoints.MapPost(Address, context => SaveAsync(context, folder))
                .AllowAnonymous()
                .DisableAntiforgery();
    }

    internal static async Task SaveAsync(HttpContext context, DownloadsFolder folder)
    {
        // An answer without a body must stay one: the status-code pages would re-run the request as a page.
        if (context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
            statusCodePages.Enabled = false;

        if (context.Request.Headers[NameHeader] is not [{ Length: > 0 } name])
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // The messages of a big channel run past Kestrel's 30 MB.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } bodySize)
            bodySize.MaxRequestBodySize = null;

        try
        {
            await folder.SaveAsync(Uri.UnescapeDataString(name), context.Request.Body, context.RequestAborted).ConfigureAwait(false);
            context.Response.StatusCode = StatusCodes.Status204NoContent;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning(exception, "A file of the page was not saved");
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        }
    }
}
