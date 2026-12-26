namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What a reader read past without knowing it. The log of an applied import names it, so a real export tells
/// what its reader is yet to learn; nothing encrypts the log, so no words of a person may be among it.</summary>
internal static class ExportUnknowns
{
    /// <returns>Null when the reader knew everything the files hold.</returns>
    public static string? Of(IEnumerable<ExportSummary> files)
    {
        var read = ExportSummary.PassedOverOf(files);
        IReadOnlyList<(string Kind, IReadOnlyList<string> Items)> kinds =
        [
            ("chat types", read.UnknownChatTypes),
            ("message types", read.UnknownMessageTypes),
            ("actions", read.UnknownActions),
            ("entity types", read.UnknownEntityTypes),
            ("keys", read.UnknownKeys),
            ("frames", read.UnknownFrames),
            ("values", read.UnknownValues),
        ];

        var unknown = kinds.Where(kind => kind.Items.Count > 0).Select(kind => $"{kind.Kind} {string.Join(", ", kind.Items)}").ToList();
        return unknown.Count == 0 ? null : string.Join("; ", unknown);
    }
}
