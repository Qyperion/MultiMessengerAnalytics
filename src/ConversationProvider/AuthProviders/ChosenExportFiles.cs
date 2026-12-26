using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <summary>The files of one choice. Each is sent only when the provider asks for it, so no two are on their way at once,
/// and a file asked for again is sent again.</summary>
public interface IChosenExportFiles
{
    /// <summary>As the browser named them, in the order chosen.</summary>
    IReadOnlyList<string> Names { get; }

    /// <summary>Sends the file of <paramref name="index"/>; the one sent before is let go first.</summary>
    /// <exception cref="FileImportRejectedException">The file is of a kind the provider does not read; nothing is sent.</exception>
    /// <exception cref="OperationCanceledException">The import is called off, or the file did not reach the app.</exception>
    Task<ChosenExportFile> SendAsync(int index, CancellationToken cancellationToken);
}

/// <summary>A chosen file on its way: its content is there to be read once, front to back, until it is disposed.</summary>
public sealed class ChosenExportFile(string? name, Stream content, long? length, Action? release = null) : IDisposable
{
    private Action? _release = release;

    /// <summary>As the browser named it; null when the step does not say.</summary>
    public string? Name { get; } = name;

    public Stream Content { get; } = content;

    /// <summary>Null when the upload does not say how long the file is.</summary>
    public long? Length { get; } = length;

    /// <summary>The file's upload ends: nothing more is read from it.</summary>
    public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
}
