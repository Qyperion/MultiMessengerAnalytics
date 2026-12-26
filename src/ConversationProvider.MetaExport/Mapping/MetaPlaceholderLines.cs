namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <summary>The line Meta writes as a message's text where an attachment is not in the export, as both of its exports
/// learn it from the archive: a line or its ending counts once it stood beside something shared at least
/// <see cref="MinShares"/> times.</summary>
internal static class MetaPlaceholderLines
{
    public const int MinShares = 2;

    // A shorter ending is a word or two that people's own messages end with as well.
    public const int MinEndingLength = 8;

    /// <summary>The line without the full stop it may end with.</summary>
    public static string LineOf(string content) => content.EndsWith('.') ? content[..^1] : content;
}
