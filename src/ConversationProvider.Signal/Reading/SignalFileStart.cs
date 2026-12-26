using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

/// <summary>Looks at the first bytes of a file before its lines are read. The export of chat history is UTF-8 text;
/// Signal's backups are encrypted, so a file of them, like any archive, is not text at all.</summary>
internal static class SignalFileStart
{
    private const int LookedAtBytes = 1024;

    /// <returns>The file from its start again.</returns>
    /// <exception cref="SignalFormatException">The file is not text.</exception>
    public static async Task<Stream> RequireTextAsync(Stream stream, CancellationToken cancellationToken)
    {
        var start = await FileStart.ReadAsync(stream, LookedAtBytes, cancellationToken).ConfigureAwait(false);
        if (!start.IsText)
            throw new SignalFormatException(SignalFormatProblem.NotText);

        return start.File;
    }
}
