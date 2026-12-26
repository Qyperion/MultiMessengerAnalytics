using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class FileUploadEndpointExtensions
{
    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The body is an export of hundreds of megabytes, so it goes to the waiting sign-in page as a stream:
        /// never buffered, never written to disk. The one-time ticket in the address is the whole protection, so the
        /// endpoint asks for no sign-in and no antiforgery token.</summary>
        public IEndpointConventionBuilder MapFileUpload() =>
            endpoints.MapPost(AppRoutes.ImportUploadPattern, ReceiveAsync)
                .AllowAnonymous()
                .DisableAntiforgery();
    }

    internal static async Task ReceiveAsync(HttpContext context)
    {
        // An answer without a body must stay one: the status-code pages would re-run the request as a page.
        if (context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
            statusCodePages.Enabled = false;

        var broker = context.RequestServices.GetRequiredService<FileUploadBroker>();
        if (context.Request.RouteValues[AppRoutes.ImportUploadTicketParameter] is not string ticketId
            || !broker.TryTake(ticketId, out var ticket))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } bodySize)
            bodySize.MaxRequestBodySize = null;

        await ticket.Accept(context.Request.Body, context.Request.ContentLength, context.RequestAborted).ConfigureAwait(false);

        if (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
            context.Response.StatusCode = StatusCodes.Status204NoContent;
    }
}
