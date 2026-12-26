namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <summary><see cref="Content"/> and <see cref="Files"/> are null on the marker instance that only asks for a file.</summary>
public record FileImportAuthProvider : IAuthProvider
{
    /// <summary>Read once, front to back; the provider does not close it.</summary>
    public Stream? Content { get; init; }

    /// <summary>The files of one choice, in place of <see cref="Content"/>: each comes with its own name and length, and
    /// <see cref="TimeZone"/> and <see cref="Progress"/> serve them all.</summary>
    public IChosenExportFiles? Files { get; init; }

    /// <summary>Null when the upload does not say how long the file is.</summary>
    public long? Length { get; init; }

    /// <summary>As the browser named it; null when the step does not say.</summary>
    public string? FileName { get; init; }

    /// <summary>The zone the session shows time in; null when the step does not say.</summary>
    public TimeZoneInfo? TimeZone { get; init; }

    public IProgress<FileImportProgress>? Progress { get; init; }
}

/// <param name="CurrentConversationName">Null between conversations and for one without a name.</param>
public sealed record FileImportProgress(long BytesRead, long? TotalBytes, int Conversations, long Messages, string? CurrentConversationName);
