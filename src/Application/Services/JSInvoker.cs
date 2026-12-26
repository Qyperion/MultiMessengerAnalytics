using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;

namespace MultiMessengerAnalytics.Application.Services;

public class JSInvoker(IJSRuntime jsRuntime) : IJSInvoker
{
    public async Task SetCookie(string cookieName, string cookieValue)
    {
#pragma warning disable BL0016 // A failed cookie write must prevent completing the authentication change.
        await jsRuntime.InvokeVoidAsync("blazorExtensions.writeCookie", cookieName, cookieValue, JwtAuthenticationOptions.TokenLifetimeDays).ConfigureAwait(false);
#pragma warning restore BL0016
    }

    public async Task<string?> GetTimeZoneId()
    {
        try
        {
            return await jsRuntime.InvokeAsync<string?>("blazorExtensions.timeZoneId").ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException)
        {
            return null;
        }
    }

    public async Task DownloadFileStream(string fileName, string contentType, Stream content)
    {
        // leaveOpen: the caller owns the stream's lifetime.
        using var streamReference = new DotNetStreamReference(content, leaveOpen: true);
#pragma warning disable BL0016 // The export caller reports the failed download to the user.
        await jsRuntime.InvokeVoidAsync("blazorExtensions.downloadFileStream", fileName, contentType, streamReference).ConfigureAwait(false);
#pragma warning restore BL0016
    }

    public async Task<bool> CopyToClipboard(string text)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync("navigator.clipboard.writeText", text).ConfigureAwait(false);
            return true;
        }
        catch (JSException)
        {
            return false;
        }
    }

    public async Task<bool> PrefersReducedMotion()
    {
        try
        {
            return await jsRuntime.InvokeAsync<bool>("blazorExtensions.prefersReducedMotion").ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException)
        {
            return false;
        }
    }

    public Task ScrollToTop() => InvokeWhileConnectedAsync("blazorExtensions.scrollToTop");

    public Task GoBack() => InvokeWhileConnectedAsync("history.back");

    public Task ScrollIntoView(string elementId, ScrollAlignment alignment)
    {
        var block = alignment == ScrollAlignment.Start ? "start" : "center";
        return InvokeWhileConnectedAsync("blazorExtensions.scrollIntoView", elementId, block);
    }

    public Task<bool> AttachPageContents(ElementReference nav) => InvokeWhileConnectedAsync("pageContents.attach", nav);

    public Task DetachPageContents(ElementReference nav) => InvokeWhileConnectedAsync("pageContents.detach", nav);

    public Task<bool> AttachMemberLegend<TLegend>(ElementReference legend, DotNetObjectReference<TLegend> component)
        where TLegend : class => InvokeWhileConnectedAsync("memberLegend.attach", legend, component);

    public Task DetachMemberLegend(ElementReference legend) => InvokeWhileConnectedAsync("memberLegend.detach", legend);

    public Task AttachWrappedDeck(ElementReference deck) => InvokeWhileConnectedAsync("wrappedDeck.attach", deck);

    public Task<IAsyncDisposable?> ListenForEscape<TPanel>(DotNetObjectReference<TPanel> panel) where TPanel : class =>
        AttachWhileConnectedAsync<IAsyncDisposable>("escapeKey.listen", listener => new PageListener(listener), panel);

    public Task<IAsyncDisposable?> AttachChatFinder<TFinder>(ElementReference root, DotNetObjectReference<TFinder> finder)
        where TFinder : class =>
        AttachWhileConnectedAsync<IAsyncDisposable>("chatFinder.attach", listener => new PageListener(listener), root, finder);

    public Task<IFileUploadInput?> AttachFileUpload<TStep>(ElementReference input, DotNetObjectReference<TStep> step)
        where TStep : class =>
        AttachWhileConnectedAsync<IFileUploadInput>("fileUpload.attach", upload => new FileUploadInput(upload), input, step);

    private async Task<bool> InvokeWhileConnectedAsync(string identifier, params object?[] args)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync(identifier, args).ConfigureAwait(false);
            return true;
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
    }

    private async Task<T?> AttachWhileConnectedAsync<T>(string identifier, Func<IJSObjectReference, T> wrap, params object?[] args)
        where T : class
    {
        try
        {
            var handle = await jsRuntime.InvokeAsync<IJSObjectReference>(identifier, args).ConfigureAwait(false);
            return wrap(handle);
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
    }

    private sealed class FileUploadInput(IJSObjectReference upload) : IFileUploadInput
    {
        public async Task AbortAsync()
        {
            try
            {
                await upload.InvokeVoidAsync("abort").ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                // Leaving the page breaks the request off anyway.
            }
        }

        public async Task<bool> SendAsync(int index, string address)
        {
            try
            {
                return await upload.InvokeAsync<bool>("send", index, address).ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                return false;
            }
        }

        public ValueTask DisposeAsync() => StopAsync(upload);
    }

    private sealed class PageListener(IJSObjectReference listener) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => StopAsync(listener);
    }

    private static async ValueTask StopAsync(IJSObjectReference handle)
    {
        try
        {
            await using (handle.ConfigureAwait(false))
            {
                await handle.InvokeVoidAsync("stop").ConfigureAwait(false);
            }
        }
        catch (JSDisconnectedException)
        {
            // What the browser holds is unreachable once the circuit is disposed.
        }
    }
}
