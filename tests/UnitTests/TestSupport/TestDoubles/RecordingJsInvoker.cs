using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingJsInvoker : IJSInvoker
{
    public List<(string Name, string Value)> Cookies { get; } = [];

    public Exception? CookieFailure { get; set; }

    public Task SetCookie(string cookieName, string cookieValue)
    {
        if (CookieFailure is { } failure)
            return Task.FromException(failure);

        Cookies.Add((cookieName, cookieValue));
        return Task.CompletedTask;
    }

    public Task ScrollToTop() => Task.CompletedTask;

    public Task GoBack() => throw new NotSupportedException();

    public string? TimeZoneId { get; init; }

    public int? InputsWhenAskedForTheZone { get; private set; }

    public Task<string?> GetTimeZoneId()
    {
        InputsWhenAskedForTheZone = FileUploadInputs.Count;
        return Task.FromResult(TimeZoneId);
    }

    public List<string> DownloadedFiles { get; } = [];

    public Exception? DownloadFailure { get; set; }

    public Task DownloadFileStream(string fileName, string contentType, Stream content)
    {
        if (DownloadFailure is { } failure)
            throw failure;

        DownloadedFiles.Add(fileName);
        return Task.CompletedTask;
    }

    public Task<bool> CopyToClipboard(string text) => throw new NotSupportedException();
    public Task<bool> PrefersReducedMotion() => Task.FromResult(false);
    public Task ScrollIntoView(string elementId, ScrollAlignment alignment) => Task.CompletedTask;
    public Task<bool> AttachPageContents(ElementReference nav) => throw new NotSupportedException();
    public Task DetachPageContents(ElementReference nav) => throw new NotSupportedException();
    public Task<bool> AttachMemberLegend<TLegend>(ElementReference legend, DotNetObjectReference<TLegend> component)
        where TLegend : class => throw new NotSupportedException();
    public Task DetachMemberLegend(ElementReference legend) => throw new NotSupportedException();
    public Task AttachWrappedDeck(ElementReference deck) => throw new NotSupportedException();

    public List<RecordingListener> EscapeListeners { get; } = [];

    public Task<IAsyncDisposable?> ListenForEscape<TPanel>(DotNetObjectReference<TPanel> panel) where TPanel : class
    {
        var listener = new RecordingListener();
        EscapeListeners.Add(listener);
        return Task.FromResult<IAsyncDisposable?>(listener);
    }

    public Task<IAsyncDisposable?> AttachChatFinder<TFinder>(ElementReference root, DotNetObjectReference<TFinder> finder)
        where TFinder : class => Task.FromResult<IAsyncDisposable?>(new RecordingListener());

    public List<RecordingFileUploadInput> FileUploadInputs { get; } = [];

    public Task<IFileUploadInput?> AttachFileUpload<TStep>(ElementReference input, DotNetObjectReference<TStep> step) where TStep : class
    {
        var upload = new RecordingFileUploadInput();
        FileUploadInputs.Add(upload);
        return Task.FromResult<IFileUploadInput?>(upload);
    }

    internal sealed class RecordingFileUploadInput : IFileUploadInput
    {
        public int Aborts { get; private set; }

        public bool IsStopped { get; private set; }

        public Task AbortAsync()
        {
            Aborts++;
            return Task.CompletedTask;
        }

        /// <summary>Each file the step asked to send, by its place in the choice, with the address it goes to.</summary>
        public List<(int Index, string Address)> Sent { get; } = [];

        /// <summary>Called with every send; the browser has no file to send when it answers false.</summary>
        public Func<int, string, bool> OnSend { get; set; } = (_, _) => true;

        public Task<bool> SendAsync(int index, string address)
        {
            lock (Sent)
                Sent.Add((index, address));

            return Task.FromResult(OnSend(index, address));
        }

        public ValueTask DisposeAsync()
        {
            IsStopped = true;
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class RecordingListener : IAsyncDisposable
    {
        public bool IsStopped { get; private set; }

        public ValueTask DisposeAsync()
        {
            IsStopped = true;
            return ValueTask.CompletedTask;
        }
    }
}
