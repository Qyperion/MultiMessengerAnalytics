using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

public class FileImportRejectedException(FileImportRejection reason, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public FileImportRejection Reason { get; } = reason;

    /// <summary>The conversation being read when a <see cref="FileImportRejection.Damaged"/> file broke off.</summary>
    public string? ConversationName { get; init; }

    /// <summary>Whose the file is, for <see cref="FileImportRejection.AnotherAccount"/>.</summary>
    public string? AccountName { get; init; }

    /// <summary>What the file held, for <see cref="FileImportRejection.NothingToImport"/>.</summary>
    public FileImportSummary? Contents { get; init; }
}
