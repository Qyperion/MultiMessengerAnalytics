using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.ConversationProvider.Signal;

public enum SignalFormatProblem
{
    /// <summary>The file is not text: an encrypted backup or an archive.</summary>
    NotText,

    /// <summary>Text, but not JSON Lines.</summary>
    NotJsonLines,

    /// <summary>JSON Lines, but its first line is not what a Signal export begins with.</summary>
    NotSignalExport,

    /// <summary>A line after the first cannot be read: it breaks off, is not JSON or is too long.</summary>
    Damaged,
}

public sealed class SignalFormatException : FileImportRejectedException
{
    public SignalFormatException(SignalFormatProblem problem, Exception? innerException = null)
        : base(RejectionOf(problem), Describe(problem), innerException)
    {
        Problem = problem;
    }

    public SignalFormatProblem Problem { get; }

    private static FileImportRejection RejectionOf(SignalFormatProblem problem) => problem switch
    {
        SignalFormatProblem.NotText => FileImportRejection.OtherExportFormat,
        SignalFormatProblem.NotJsonLines => FileImportRejection.WrongFileType,
        SignalFormatProblem.NotSignalExport => FileImportRejection.UnknownContent,
        _ => FileImportRejection.Damaged,
    };

    private static string Describe(SignalFormatProblem problem) => problem switch
    {
        SignalFormatProblem.NotText => "The file is not text: an encrypted backup or an archive.",
        SignalFormatProblem.NotJsonLines => "The file is not a file of JSON lines.",
        SignalFormatProblem.NotSignalExport => "The file is not a Signal export.",
        _ => "The file breaks off partway or holds a line that cannot be read.",
    };
}
