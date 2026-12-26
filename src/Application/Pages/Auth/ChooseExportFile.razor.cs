using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class ChooseExportFileComponent : SignInStepComponent, IAsyncDisposable
{
    // A full export reports a few hundred times within seconds; the bar needs no more than this.
    private const long ProgressRenderIntervalMilliseconds = 100;

    [Inject]
    protected FileUploadBroker UploadBroker { get; set; } = default!;

    // Framework-set: the step is rendered only for a provider that imports a file.
    [Parameter, EditorRequired]
    public FileImportGuide Guide { get; set; } = default!;

    [Parameter]
    public string BackText { get; set; } = "Back";

    /// <summary>The zone the session shows time in; the browser's when the step comes before the session has one.</summary>
    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    protected ElementReference FileInput { get; set; }

    private DotNetObjectReference<ChooseExportFileComponent>? _self;
    private IFileUploadInput? _input;
    private ChosenFileUploads? _chosen;
    private Task _import = Task.CompletedTask;
    private volatile FileImportProgress? _progress;
    private long _lastProgressRenderAt;
    private TimeZoneInfo? _browserTimeZone;

    protected bool IsBusy => _chosen is not null;

    protected Task ImportTask => _import;

    protected bool IsCanceling { get; private set; }

    protected string? FileLabel => _chosen?.Label;

    protected string Intro => Guide.TakesSeveralFiles
        ? $"{Guide.Intro} They are read on this computer: the app keeps the chats it imports, encrypted, and never the files themselves."
        : $"{Guide.Intro} It is read on this computer: the app keeps the chats it imports, encrypted, and never the file itself.";

    protected bool HasPercent => _progress is { } progress && FileImportText.PercentRead(progress) is not null;

    protected double PercentRead => _progress is { } progress ? FileImportText.PercentRead(progress) ?? 0 : 0;

    protected string StateLine => _progress switch
    {
        // A reader that parses its file whole before writing a chat counts nothing until then; the bar shows the bytes.
        null or { Conversations: 0, Messages: 0 } => "Sending the file to the app",
        { CurrentConversationName: { Length: > 0 } chat } progress => $"{FileImportText.Read(progress)} · reading {chat}",
        var progress => FileImportText.Read(progress),
    };

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        // Asked for first: the browser answers in turn, so the zone is known before the input can send a file to be read in it.
        var browserTimeZone = TimeZone is null ? BrowserTimeZoneAsync() : null;
        _self = DotNetObjectReference.Create(this);
        _input = await JsInvoker.AttachFileUpload(FileInput, _self);
        if (browserTimeZone is not null)
            _browserTimeZone = await browserTimeZone;
    }

    /// <summary>The files of one choice; each is sent once the provider asks for it.</summary>
    /// <returns>False when the step turns the choice down: none of the files is of a kind the provider reads.</returns>
    [JSInvokable]
    public async Task<bool> ChooseFiles(ChosenFileInfo[] files)
    {
        if (IsBusy || files.Length == 0)
            return false;

        if (!files.Any(file => Guide.TakesFileNamed(file.Name)))
        {
            await ErrorChanged.InvokeAsync(Guide.WrongFileType);
            return false;
        }

        // The input answers a moment before the step holds it: a choice made in between is made again.
        if (_input is not { } input)
            return false;

        await ErrorChanged.InvokeAsync(null);

        var chosen = new ChosenFileUploads(UploadBroker, input, Guide, files, ShowNextChosenFile);
        _chosen = chosen;
        _progress = null;
        IsCanceling = false;
        _import = ImportChosenAsync(chosen);
        await StateHasChangedSafeAsync();
        return true;
    }

    /// <summary>The request of a file ended; before the file arrived it is the failure.</summary>
    [JSInvokable]
    public Task ChosenFileEnded(string address, bool delivered)
    {
        _chosen?.Ended(address, delivered);
        return Task.CompletedTask;
    }

    protected async Task Cancel()
    {
        if (_chosen is not { } chosen || IsCanceling)
            return;

        IsCanceling = true;
        chosen.Cancel();
        if (_input is { } input)
            await input.AbortAsync();
    }

    private async Task ImportChosenAsync(ChosenFileUploads chosen)
    {
        try
        {
            // The page that takes the step back shows what the provider turned down.
            await Proceed.InvokeAsync(new FileImportAuthProvider
            {
                Files = chosen,
                TimeZone = TimeZone ?? _browserTimeZone,
                Progress = new ProgressSink(this),
            });
        }
        finally
        {
            chosen.Dispose();
            _chosen = null;
        }

        // A canceled import leaves a half-made sign-in behind; going back drops it.
        if (IsCanceling)
            await OnBack.InvokeAsync();
        else if (chosen.IsUndelivered)
            await ErrorChanged.InvokeAsync(SignInErrorText.FileNotDelivered);

        await StateHasChangedSafeAsync();
    }

    // The bar starts over for each file of the choice.
    private Task ShowNextChosenFile()
    {
        _progress = null;
        return StateHasChangedSafeAsync();
    }

    private void Show(FileImportProgress progress)
    {
        _progress = progress;

        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastProgressRenderAt);
        if (now - last < ProgressRenderIntervalMilliseconds || Interlocked.CompareExchange(ref _lastProgressRenderAt, now, last) != last)
            return;

        _ = StateHasChangedSafeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _chosen?.Dispose();
        if (_input is { } input)
            await input.DisposeAsync();

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class ProgressSink(ChooseExportFileComponent step) : IProgress<FileImportProgress>
    {
        public void Report(FileImportProgress value) => step.Show(value);
    }
}
