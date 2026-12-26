using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.Domain;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>A file the browser was given, before anything of it is sent.</summary>
public sealed record ChosenFileInfo(string Name, long Size);

/// <summary>The files of one choice: a file is sent when the provider asks for it, under a ticket of its own that
/// works once and ends when the provider lets the file go or asks for the next one.</summary>
/// <param name="input">Sends the chosen files.</param>
/// <param name="sending">Called when a file's ticket is open, before the browser is asked to send the file.</param>
public sealed class ChosenFileUploads(
    FileUploadBroker broker,
    IFileUploadInput input,
    FileImportGuide guide,
    IReadOnlyList<ChosenFileInfo> files,
    Func<Task> sending) : IChosenExportFiles, IDisposable
{
    private readonly Lock _lock = new();
    private readonly HashSet<int> _sent = [];
    private FileUploadTicket? _ticket;
    private string? _address;
    private bool _hasArrived;
    private bool _isClosed;
    private (int Index, bool IsAgain)? _current;

    public IReadOnlyList<string> Names { get; } = [.. files.Select(file => file.Name)];

    /// <summary>A file's request ended before the file arrived, or broke off while it was read.</summary>
    public bool IsUndelivered { get; private set; }

    /// <summary>The file being sent, with its place where several are chosen.</summary>
    public string Label => files is [var only] ? NameAndSizeOf(only)
        : _current is ({ } index, var isAgain)
            ? $"File {NumberFormat.Integer(index + 1)} of {NumberFormat.Integer(files.Count)}{(isAgain ? ", read again" : null)} · {NameAndSizeOf(files[index])}"
            : $"{NumberFormat.Integer(files.Count)} files";

    public async Task<ChosenExportFile> SendAsync(int index, CancellationToken cancellationToken)
    {
        var file = files[index];
        FileUploadTicket ticket;
        string address;
        lock (_lock)
        {
            if (_isClosed)
                throw new OperationCanceledException("The import of the chosen files is called off.");

            ReleaseTicket();
            _current = (index, !_sent.Add(index));
            if (!guide.TakesFileNamed(file.Name))
                throw new FileImportRejectedException(FileImportRejection.WrongFileType, guide.WrongFileType);

            ticket = broker.Open();
            address = AppRoutes.ImportUpload(ticket.Id);
            _ticket = ticket;
            _address = address;
            _hasArrived = false;
        }

        await sending().ConfigureAwait(false);
        if (!await input.SendAsync(index, address).ConfigureAwait(false))
            throw new OperationCanceledException("The chosen file can no longer be sent.");

        UploadedFile upload;
        using (cancellationToken.Register(ticket.Dispose))
            upload = await ticket.Upload.ConfigureAwait(false);

        lock (_lock)
            _hasArrived = true;

        return new ChosenExportFile(file.Name, upload.Content, upload.Length, () => Release(ticket));
    }

    public void Ended(string address, bool delivered)
    {
        lock (_lock)
        {
            if (address != _address || _hasArrived || _ticket is not { } ticket)
                return;

            Log.Warning("A chosen export file never reached its upload ticket (delivered: {Delivered})", delivered);
            IsUndelivered = true;
            ticket.Dispose();
        }
    }

    /// <summary>A file already arriving fails its next read; one not yet there is not waited for.</summary>
    public void Cancel()
    {
        lock (_lock)
        {
            _isClosed = true;
            if (_ticket is { } ticket && _hasArrived)
                ticket.Cancel();
            else
                ReleaseTicket();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _isClosed = true;
            ReleaseTicket();
        }
    }

    private void Release(FileUploadTicket ticket)
    {
        lock (_lock)
        {
            IsUndelivered |= ticket.IsBrokenOff;
            if (_ticket == ticket)
                ReleaseTicket();
            else
                ticket.Dispose();
        }
    }

    private static string NameAndSizeOf(ChosenFileInfo file) => $"{file.Name} · {(ByteSize)file.Size}";

    private void ReleaseTicket()
    {
        _ticket?.Dispose();
        _ticket = null;
    }
}
