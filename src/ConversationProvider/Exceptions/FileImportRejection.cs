namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

public enum FileImportRejection
{
    /// <summary>Not the kind of file the provider reads at all.</summary>
    WrongFileType,

    /// <summary>The right kind of file, but not what the provider imports.</summary>
    UnknownContent,

    /// <summary>The provider's export, but made in a format it does not read.</summary>
    OtherExportFormat,

    /// <summary>The provider's export, but most of its dates do not exist.</summary>
    UnreadableDates,

    /// <summary>The provider's export, but laid out the way a language of the device writes it, which the provider does
    /// not read; made again in another language, it is read.</summary>
    OtherLanguage,

    /// <summary>An export of another messenger, which another provider imports.</summary>
    OtherMessenger,

    /// <summary>Cut off or broken partway.</summary>
    Damaged,

    /// <summary>Whole, but packed differently from how the export is made, in a way the provider cannot read.</summary>
    Repacked,

    /// <summary>A file out of the export's archive that does not tell enough without the archive.</summary>
    Unpacked,

    /// <summary>Everything in the file is of a kind the app does not analyze.</summary>
    NothingToImport,

    /// <summary>The file is of another account than the data it was to update.</summary>
    AnotherAccount,

    /// <summary>A file chosen after it, together with it, holds the same chat, and that one is taken.</summary>
    SameChatLater,
}
