using Serilog;

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Hands the body of an upload request to the circuit that waits for it. The ticket in the request's address
/// is the only thing that ties the two together, so it is random, works once and only while its owner waits.</summary>
public sealed class FileUploadBroker
{
    private const int TicketBytes = 32;

    private readonly ConcurrentDictionary<string, FileUploadTicket> _waiting = new(StringComparer.Ordinal);

    public FileUploadTicket Open()
    {
        var ticket = new FileUploadTicket(Convert.ToHexString(RandomNumberGenerator.GetBytes(TicketBytes)), Forget);
        _waiting[ticket.Id] = ticket;
        return ticket;
    }

    public bool TryTake(string ticketId, [NotNullWhen(true)] out FileUploadTicket? ticket) =>
        _waiting.TryRemove(ticketId, out ticket);

    private void Forget(FileUploadTicket ticket) => _waiting.TryRemove(ticket.Id, out _);
}

/// <param name="Content">Read once, front to back; a read fails as canceled once the upload is canceled or its
/// request breaks off.</param>
/// <param name="Length">Null when the request does not say how long the file is.</param>
public sealed record UploadedFile(Stream Content, long? Length);

public sealed class FileUploadTicket : IDisposable
{
    private readonly Action<FileUploadTicket> _forget;
    private readonly CancellationTokenSource _canceled = new();
    private readonly TaskCompletionSource<UploadedFile> _upload = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _lock = new();
    private bool _disposed;

    // Taken once: a disposed source no longer gives its token out.
    private readonly CancellationToken _canceledToken;

    internal FileUploadTicket(string id, Action<FileUploadTicket> forget)
    {
        Id = id;
        _forget = forget;
        _canceledToken = _canceled.Token;
    }

    public string Id { get; }

    /// <summary>Canceled when the ticket is disposed before a request came.</summary>
    public Task<UploadedFile> Upload => _upload.Task;

    /// <summary>The body stopped coming before its end, with nobody having called the reading off.</summary>
    public bool IsBrokenOff { get; private set; }

    /// <summary>The request's side: gives its body to the waiting owner.</summary>
    /// <returns>Completes when the owner is done with the body, so the request stays open until then.</returns>
    public Task Accept(Stream body, long? length, CancellationToken requestAborted)
    {
        var content = new UploadStream(body, _canceledToken, requestAborted, brokeOff: () => IsBrokenOff = true);
        return _upload.TrySetResult(new UploadedFile(content, length)) ? _finished.Task : Task.CompletedTask;
    }

    /// <summary>Every read of the body that follows fails as canceled.</summary>
    public void Cancel()
    {
        lock (_lock)
        {
            if (!_disposed)
                _canceled.Cancel();
        }
    }

    public void Dispose()
    {
        // The owner disposes the ticket again once the canceled upload wakes it, on another thread.
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
        }

        _forget(this);
        _upload.TrySetCanceled();
        _canceled.Cancel();
        _finished.TrySetResult();
        _canceled.Dispose();
    }

    private sealed class UploadStream(Stream body, CancellationToken canceled, CancellationToken requestAborted, Action brokeOff) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            using var read = CancellationTokenSource.CreateLinkedTokenSource(canceled, requestAborted, cancellationToken);
            try
            {
                return await body.ReadAsync(buffer, read.Token).ConfigureAwait(false);
            }
            // A request that broke off surfaces as an I/O failure or a cancellation; either way nothing more comes.
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                if (!canceled.IsCancellationRequested)
                {
                    Log.Warning(ex, "The body of an upload broke off");
                    brokeOff();
                }

                throw new OperationCanceledException("The upload was canceled.", ex);
            }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        // The server refuses synchronous reads of a request body.
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
