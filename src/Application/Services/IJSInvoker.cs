using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace MultiMessengerAnalytics.Application.Services;

public interface IJSInvoker
{
    Task SetCookie(string cookieName, string cookieValue);

    /// <summary>An IANA id ("Europe/Kyiv"); null when the browser reports none or cannot be asked.</summary>
    Task<string?> GetTimeZoneId();

    Task DownloadFileStream(string fileName, string contentType, Stream content);

    /// <returns>False when the browser refuses — a page not served over HTTPS or a denied permission.</returns>
    Task<bool> CopyToClipboard(string text);

    /// <returns>False also when the browser cannot be asked.</returns>
    Task<bool> PrefersReducedMotion();

    Task ScrollToTop();

    /// <summary>The browser's own Back: a step back in this tab's history.</summary>
    Task GoBack();

    /// <summary>Waits a few frames for the element (a drawer renders late), then gives up quietly.</summary>
    Task ScrollIntoView(string elementId, ScrollAlignment alignment);

    Task<bool> AttachPageContents(ElementReference nav);

    Task DetachPageContents(ElementReference nav);

    /// <summary>Calls the legend's <c>[JSInvokable] FitChips(int count)</c> with how many chips fit its one row, again
    /// whenever the row or the chips resize.</summary>
    Task<bool> AttachMemberLegend<TLegend>(ElementReference legend, DotNetObjectReference<TLegend> component) where TLegend : class;

    Task DetachMemberLegend(ElementReference legend);

    Task AttachWrappedDeck(ElementReference deck);

    /// <summary>Calls the panel's <c>[JSInvokable] CloseOnEscape()</c> on every Esc no other handler took.</summary>
    /// <returns>Null if the circuit has disconnected.</returns>
    Task<IAsyncDisposable?> ListenForEscape<TPanel>(DotNetObjectReference<TPanel> panel) where TPanel : class;

    /// <summary>Ctrl+K focuses the field inside <paramref name="root"/>; the arrows, Enter and Esc in it call the finder's
    /// <c>[JSInvokable] OnFinderKey(string key)</c>, which answers whether the search ended, and then the field is emptied
    /// and let go; a press outside <paramref name="root"/> while it holds <c>chat-finder--open</c> calls
    /// <c>[JSInvokable] CloseFinder()</c>.</summary>
    /// <returns>Null if the circuit has disconnected.</returns>
    Task<IAsyncDisposable?> AttachChatFinder<TFinder>(ElementReference root, DotNetObjectReference<TFinder> finder)
        where TFinder : class;

    /// <summary>When files are chosen, calls the step's <c>[JSInvokable] ChooseFiles(ChosenFileInfo[] files)</c>, which answers
    /// whether it takes them, and sends each only when asked to, through <see cref="IFileUploadInput.SendAsync"/>.</summary>
    /// <returns>Null if the circuit has disconnected.</returns>
    Task<IFileUploadInput?> AttachFileUpload<TStep>(ElementReference input, DotNetObjectReference<TStep> step) where TStep : class;
}

public interface IFileUploadInput : IAsyncDisposable
{
    /// <summary>Breaks off the request that is sending the file, if one is.</summary>
    Task AbortAsync();

    /// <summary>Starts posting the chosen file of <paramref name="index"/> to <paramref name="address"/>, and reports the
    /// end of that request with <c>[JSInvokable] ChosenFileEnded(string address, bool delivered)</c>.</summary>
    /// <returns>False when the file is not there to send or the circuit has disconnected.</returns>
    Task<bool> SendAsync(int index, string address);
}
