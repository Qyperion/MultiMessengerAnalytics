using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

public enum WhatsAppFormatProblem
{
    /// <summary>Neither a ZIP archive nor text.</summary>
    NotText,

    /// <summary>Text or an archive, but none of the first lines of a text in it starts with a date.</summary>
    NotWhatsAppExport,

    /// <summary>No line among the first starts with a date, but some start with a time and then a date, as a phone in
    /// Vietnamese writes them.</summary>
    TimeBeforeDate,

    /// <summary><c>chat.txt</c> of Web's archive without the archive, which alone names the chat.</summary>
    WebTextWithoutArchive,

    /// <summary>An export of another messenger, which another provider imports.</summary>
    OtherMessenger,

    /// <summary>Most of the dates or times do not exist, whichever of their numbers is the day.</summary>
    UnreadableDates,

    /// <summary>Most years are of a calendar other than the Gregorian one, as a phone set to such a calendar writes them.</summary>
    OtherCalendar,
}

public sealed class WhatsAppFormatException : FileImportRejectedException
{
    public WhatsAppFormatException(WhatsAppFormatProblem problem, string? detail = null, Exception? innerException = null)
        : base(RejectionOf(problem), Describe(problem, detail), innerException)
    {
        Problem = problem;
    }

    public WhatsAppFormatProblem Problem { get; }

    private static FileImportRejection RejectionOf(WhatsAppFormatProblem problem) => problem switch
    {
        WhatsAppFormatProblem.NotText => FileImportRejection.WrongFileType,
        WhatsAppFormatProblem.NotWhatsAppExport => FileImportRejection.UnknownContent,
        WhatsAppFormatProblem.TimeBeforeDate => FileImportRejection.OtherLanguage,
        WhatsAppFormatProblem.WebTextWithoutArchive => FileImportRejection.Unpacked,
        WhatsAppFormatProblem.OtherMessenger => FileImportRejection.OtherMessenger,
        WhatsAppFormatProblem.UnreadableDates => FileImportRejection.UnreadableDates,
        _ => FileImportRejection.OtherExportFormat,
    };

    private static string Describe(WhatsAppFormatProblem problem, string? detail)
    {
        var problemText = problem switch
        {
            WhatsAppFormatProblem.NotText => "The file is neither a ZIP archive nor text.",
            WhatsAppFormatProblem.NotWhatsAppExport => "The file is not a WhatsApp export: no line at its start begins with a date.",
            WhatsAppFormatProblem.TimeBeforeDate => "The file writes the time before the date, which the reader does not read.",
            WhatsAppFormatProblem.WebTextWithoutArchive => "The file is the text of a WhatsApp Web archive without the archive, which names the chat.",
            WhatsAppFormatProblem.OtherMessenger => "The file is an export of another messenger.",
            WhatsAppFormatProblem.UnreadableDates => "Most of the dates or times in the file do not exist.",
            _ => "The dates of the file are not of the Gregorian calendar.",
        };
        return detail is null ? problemText : $"{problemText} {detail}";
    }
}
