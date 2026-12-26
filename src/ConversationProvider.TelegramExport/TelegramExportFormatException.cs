using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport;

public enum TelegramExportFormatProblem
{
    /// <summary>Not JSON at all: most often the HTML export.</summary>
    NotJson,

    /// <summary>JSON, but neither a full Telegram export nor a single-chat one.</summary>
    NotTelegramExport,

    /// <summary>Made before June 2022, when Telegram Desktop wrote only the local time of a message, without its zone.</summary>
    WithoutExactTimes,

    /// <summary>Cut off or broken partway: an interrupted export or copy.</summary>
    Damaged,
}

public sealed class TelegramExportFormatException : FileImportRejectedException
{
    /// <param name="chatName">The chat being read when a <see cref="TelegramExportFormatProblem.Damaged"/> file broke off.</param>
    public TelegramExportFormatException(TelegramExportFormatProblem problem, string? chatName = null, Exception? innerException = null)
        : base(RejectionOf(problem), Describe(problem, chatName), innerException)
    {
        Problem = problem;
        ConversationName = chatName;
    }

    public TelegramExportFormatProblem Problem { get; }

    private static FileImportRejection RejectionOf(TelegramExportFormatProblem problem) => problem switch
    {
        TelegramExportFormatProblem.NotJson => FileImportRejection.WrongFileType,
        TelegramExportFormatProblem.NotTelegramExport => FileImportRejection.UnknownContent,
        TelegramExportFormatProblem.WithoutExactTimes => FileImportRejection.OtherExportFormat,
        _ => FileImportRejection.Damaged,
    };

    private static string Describe(TelegramExportFormatProblem problem, string? chatName) => problem switch
    {
        TelegramExportFormatProblem.NotJson => "The file is not JSON.",
        TelegramExportFormatProblem.NotTelegramExport => "The file is not a Telegram export.",
        TelegramExportFormatProblem.WithoutExactTimes => "The export gives no exact times: an old Telegram Desktop made it.",
        _ => chatName is null
            ? "The export file is cut off or damaged."
            : $"The export file is cut off or damaged in the chat '{chatName}'.",
    };
}
