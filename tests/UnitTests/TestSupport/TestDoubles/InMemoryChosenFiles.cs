using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>Files chosen together that are sent the moment they are asked for, as an upload streams them.</summary>
internal sealed class InMemoryChosenFiles(params (string Name, byte[] Content)[] files) : IChosenExportFiles
{
    private readonly Lock _lock = new();
    private bool _isOut;

    public IReadOnlyList<string> Names { get; } = [.. files.Select(file => file.Name)];

    /// <summary>Each file asked for, by its place, in the order asked.</summary>
    public List<int> Sent { get; } = [];

    /// <summary>Files asked for while the one before was still not let go.</summary>
    public int Overlaps { get; private set; }

    /// <summary>The place of the file whose sending is called off, as Cancel does on the file step.</summary>
    public int? CanceledAt { get; init; }

    /// <summary>Names that are turned down before they are sent, as a file of another kind is.</summary>
    public IReadOnlySet<string> OfAnotherKind { get; init; } = new HashSet<string>();

    public Task<ChosenExportFile> SendAsync(int index, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Sent.Add(index);
            Overlaps += _isOut ? 1 : 0;
        }

        if (index == CanceledAt)
            throw new OperationCanceledException("The import is called off.");

        var (name, content) = files[index];
        if (OfAnotherKind.Contains(name))
            throw new FileImportRejectedException(FileImportRejection.WrongFileType, "Not a file of the provider's kind.");

        lock (_lock)
            _isOut = true;

        return Task.FromResult(new ChosenExportFile(name, ZipArchives.Upload(content), content.Length, () =>
        {
            lock (_lock)
                _isOut = false;
        }));
    }
}
