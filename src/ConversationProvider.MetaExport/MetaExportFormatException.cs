using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport;

public enum MetaExportFormatProblem
{
    /// <summary>The chats are exported as HTML, which has to be made again as JSON.</summary>
    HtmlExport,

    /// <summary>The archive holds no chats of the messenger it was chosen for.</summary>
    NoChats,

    /// <summary>The archive is the export of Meta's other messenger, which the other provider imports.</summary>
    OtherMessenger,

    /// <summary>A chat's file is not readable JSON.</summary>
    Damaged,

    /// <summary>A chat's files come apart, another chat's between them: the archive was packed anew.</summary>
    ChatSplitApart,
}

/// <summary>An archive of Instagram or Messenger that cannot be imported.</summary>
public sealed class MetaExportFormatException : FileImportRejectedException
{
    /// <param name="chatFolder">The archive's folder of the chat: no name to show the user, so it stays in the message.</param>
    public MetaExportFormatException(MetaExportFormatProblem problem, string? chatFolder = null, Exception? innerException = null)
        : base(RejectionOf(problem), Describe(problem, chatFolder), innerException)
    {
        Problem = problem;
    }

    public MetaExportFormatProblem Problem { get; }

    private static FileImportRejection RejectionOf(MetaExportFormatProblem problem) => problem switch
    {
        MetaExportFormatProblem.HtmlExport => FileImportRejection.OtherExportFormat,
        MetaExportFormatProblem.NoChats => FileImportRejection.UnknownContent,
        MetaExportFormatProblem.OtherMessenger => FileImportRejection.OtherMessenger,
        MetaExportFormatProblem.ChatSplitApart => FileImportRejection.Repacked,
        _ => FileImportRejection.Damaged,
    };

    private static string Describe(MetaExportFormatProblem problem, string? chatFolder) => problem switch
    {
        MetaExportFormatProblem.HtmlExport => "The archive holds an HTML export of the chats, not a JSON one.",
        MetaExportFormatProblem.NoChats => "The archive holds no chats of this messenger.",
        MetaExportFormatProblem.OtherMessenger => "The archive is an export of Meta's other messenger.",
        MetaExportFormatProblem.ChatSplitApart => $"The files of the chat '{chatFolder}' are apart in the archive.",
        _ => chatFolder is null
            ? "A chat file of the archive is damaged."
            : $"The file of the chat '{chatFolder}' is damaged.",
    };
}
