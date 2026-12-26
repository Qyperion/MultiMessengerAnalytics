using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <summary>The import is done and kept; the sign-in ends when this step is passed back.</summary>
public sealed record FileImportedAuthProvider(FileImportSummary Summary) : IAuthProvider
{
    /// <summary>What the import did to the conversations kept before it; null for the import a sign-in starts from.</summary>
    public ConversationChanges? Changes { get; init; }
}

/// <summary>What an import took and what it passed over.</summary>
public sealed record FileImportSummary
{
    /// <summary>With bots and Saved Messages.</summary>
    public int PrivateChats { get; init; }

    public int Groups { get; init; }
    public int Channels { get; init; }
    public long Messages { get; init; }

    /// <summary>Joins, leaves and renames taken as a group's history: no one's messages, so not among
    /// <see cref="Messages"/>.</summary>
    public long MemberEvents { get; init; }

    /// <summary>UTC; the moment the file's data ends. Null when it holds no message.</summary>
    public DateTime? LatestMessageDate { get; init; }

    /// <summary>Only the kinds the file had something of, in the order to name them.</summary>
    public IReadOnlyList<FileImportSkip> Skipped { get; init; } = [];

    /// <summary>What the import kept although the file did not hold it whole: only the kinds the file had something of.</summary>
    public IReadOnlyList<FileImportSkip> CutShort { get; init; } = [];

    /// <summary>The file is the export of one chat rather than of the account.</summary>
    public bool IsSingleChat { get; init; }

    /// <summary>Of an export that comes as several files: the numbers of the parts the data holds, ascending, by which
    /// the format tells which file is still missing. Empty for an export of one file.</summary>
    public IReadOnlyList<int> Parts { get; init; } = [];

    /// <summary>Of an export that comes as several files: chats made of the chats of more than one part.</summary>
    public int JoinedChats { get; init; }

    /// <summary>Of an update by the file of one group: the group's name, when the messenger gave the group a new id as it
    /// upgraded it and a group of the same name is kept under another id, which may be the same one from before.</summary>
    public IReadOnlyList<string> GroupsMaybeKeptTwice { get; init; } = [];

    /// <summary>Of files chosen together: those the import did not take, in the order chosen.</summary>
    public IReadOnlyList<FileImportLeftOut> LeftOut { get; init; } = [];
}

/// <summary>A file chosen together with others that the import did not take, and why.</summary>
/// <param name="FileName">As the browser named it.</param>
public sealed record FileImportLeftOut(string FileName, FileImportRejectedException Reason)
{
    /// <summary>Where the file stands among those chosen; only when another of them has the same name, for the browser
    /// names a file without its folder.</summary>
    public ChosenFilePlace? Place { get; init; }

    public static FileImportLeftOut Of(IChosenExportFiles files, int index, FileImportRejectedException reason)
    {
        var name = files.Names[index];
        var isNameRepeated = files.Names.Count(other => string.Equals(other, name, StringComparison.Ordinal)) > 1;
        return new FileImportLeftOut(name, reason) { Place = isNameRepeated ? new ChosenFilePlace(index + 1, files.Names.Count) : null };
    }
}

/// <param name="Number">From 1, in the order chosen.</param>
/// <param name="Count">Of the files chosen together.</param>
public sealed record ChosenFilePlace(int Number, int Count);

/// <summary>Conversations or messages of one kind an import passed over or kept cut short, in the provider's own words.</summary>
/// <param name="Plural">Null when the plural is the singular with an "s".</param>
/// <param name="Reason">A sentence on why the kind is passed over or cut short.</param>
public sealed record FileImportSkip(int Count, string Singular, string? Plural, string Reason)
{
    /// <summary>A sentence for a file that held this one conversation and nothing else; null when the kind has no
    /// more to say than that the app does not know it.</summary>
    public string? AsOnlyChat { get; init; }
}
