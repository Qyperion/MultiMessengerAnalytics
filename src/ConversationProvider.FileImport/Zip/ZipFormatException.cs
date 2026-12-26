using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

public enum ZipFormatProblem
{
    /// <summary>Does not begin as a ZIP archive.</summary>
    NotZip,

    /// <summary>Ends partway through an entry or before its list of contents.</summary>
    Truncated,

    /// <summary>A header or compressed data that cannot be read.</summary>
    Corrupt,

    /// <summary>An entry whose size stands only after its data, in a descriptor without the signature that would
    /// mark where the data ends: the entry cannot be told from the next one.</summary>
    SizeAfterData,

    Encrypted,

    /// <summary>Compressed by a method other than storing or deflate.</summary>
    UnsupportedCompression,
}

public sealed class ZipFormatException(ZipFormatProblem problem, string? entryName = null, Exception? innerException = null)
    : FileImportRejectedException(RejectionOf(problem), Describe(problem, entryName), innerException)
{
    public ZipFormatProblem Problem { get; } = problem;

    public string? EntryName { get; } = entryName;

    private static FileImportRejection RejectionOf(ZipFormatProblem problem) => problem switch
    {
        ZipFormatProblem.NotZip => FileImportRejection.WrongFileType,
        ZipFormatProblem.Truncated or ZipFormatProblem.Corrupt => FileImportRejection.Damaged,
        _ => FileImportRejection.Repacked,
    };

    private static string Describe(ZipFormatProblem problem, string? entryName)
    {
        var description = problem switch
        {
            ZipFormatProblem.NotZip => "The file is not a ZIP archive.",
            ZipFormatProblem.Truncated => "The archive is cut off.",
            ZipFormatProblem.Corrupt => "The archive is damaged.",
            ZipFormatProblem.SizeAfterData => "The archive does not mark where the data of an entry ends.",
            ZipFormatProblem.Encrypted => "The archive is encrypted.",
            ZipFormatProblem.UnsupportedCompression => "The archive is compressed by an unsupported method.",
            _ => "The archive cannot be read.",
        };

        return entryName is null ? description : $"{description} Entry: '{entryName}'.";
    }
}
