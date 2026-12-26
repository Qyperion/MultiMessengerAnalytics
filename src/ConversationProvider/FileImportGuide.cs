namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>What the file step says for a provider that imports a file: which file to choose, how to make it and what
/// to answer a file it turns down. In <see cref="Intro"/>, <see cref="Steps"/>, <see cref="Ways"/>, <see cref="Places"/>,
/// <see cref="Notes"/> and <see cref="Asides"/> the words between two pairs of asterisks are set in bold.</summary>
public sealed record FileImportGuide
{
    /// <summary>What the sign-in page calls every way in that imports a file.</summary>
    public const string SignInTitle = "Import an export";

    /// <summary>For the file dialog: extensions and media types, comma-separated.</summary>
    public required string Accept { get; init; }

    public const string ZipArchiveAccept = ".zip,application/zip,application/x-zip-compressed";

    /// <summary>With the dot. A file named otherwise is turned down before it is sent.</summary>
    public required IReadOnlyList<string> Extensions { get; init; }

    public bool TakesFileNamed(string fileName) =>
        Extensions.Any(extension => fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>One sentence naming the file to choose.</summary>
    public required string Intro { get; init; }

    public required string PickLabel { get; init; }

    /// <summary>The file step takes several files at once, each of them one chat's export: they are read one after
    /// another and kept, or reviewed, together.</summary>
    public bool TakesSeveralFiles { get; init; }

    /// <summary>How to make the file, a step to an item; empty when the steps are given by place, in <see cref="Ways"/>
    /// or <see cref="Places"/>.</summary>
    public IReadOnlyList<string> Steps { get; init; } = [];

    /// <summary>For files made in different places: each place's name and its steps, in place of <see cref="Steps"/>.</summary>
    public IReadOnlyList<FileImportWay> Ways { get; init; } = [];

    /// <summary>For one file that can be made in different places, by steps that differ: the user switches between them.
    /// The first is shown first, so it is the one to recommend. Takes the place of <see cref="Steps"/>.</summary>
    public IReadOnlyList<FileImportPlace> Places { get; init; } = [];

    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>Notes that matter to few, set in the quieter tone.</summary>
    public IReadOnlyList<string> Asides { get; init; } = [];

    /// <summary>What a newer file does to the chats already imported.</summary>
    public required string UpdateRule { get; init; }

    /// <summary>For a file of another kind than <see cref="Extensions"/>, by its name or by what is inside.</summary>
    public required string WrongFileType { get; init; }

    /// <summary>For a file of the right kind that is not what the provider imports.</summary>
    public required string UnknownContent { get; init; }

    /// <summary>For an export made in a format the provider does not read; without it <see cref="UnknownContent"/>
    /// answers.</summary>
    public string? OtherExportFormat { get; init; }

    /// <summary>For an export most of whose dates do not exist; without it <see cref="UnknownContent"/> answers.</summary>
    public string? UnreadableDates { get; init; }

    /// <summary>For an export laid out the way a language the provider does not read writes it; without it
    /// <see cref="UnknownContent"/> answers.</summary>
    public string? OtherLanguage { get; init; }

    /// <summary>For an export of another messenger, which another provider imports; without it
    /// <see cref="UnknownContent"/> answers.</summary>
    public string? OtherMessenger { get; init; }

    /// <summary>For a file packed in a way the provider cannot read; without it the file counts as damaged.</summary>
    public string? Repacked { get; init; }

    /// <summary>For a file taken out of the export's archive that is not enough alone; without it
    /// <see cref="UnknownContent"/> answers.</summary>
    public string? Unpacked { get; init; }

    /// <summary>What to do about a file that is cut off; follows the sentence that says so.</summary>
    public required string MakeAgain { get; init; }

    /// <summary>What to do about a file of the whole account that holds nothing to import.</summary>
    public required string NothingInAccount { get; init; }

    /// <summary>What to do about a file of one conversation that is not one to import.</summary>
    public required string NothingInOneChat { get; init; }

    /// <summary>What <see cref="Repacked"/> says of a ZIP archive: why it cannot be read, then the archive to choose.</summary>
    /// <param name="choose">A sentence naming the archive as its messenger gives it.</param>
    public static string RepackedArchive(string choose) =>
        $"This archive cannot be read: it was packed again, compressed another way or protected with a password. {choose}";

    /// <summary>The guide of the file step that asks for one part of the export alone.</summary>
    public FileImportGuide ForWay(FileImportWay way) => this with { Intro = way.Intro, Steps = [], Ways = [way], Places = [], Notes = [], Asides = [] };
}
