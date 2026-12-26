namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>A chat's times read anew in <see cref="Zone"/>, read before in <see cref="ReadIn"/>, as its format reads
/// them (<see cref="Change"/>).</summary>
internal sealed record ExportRetiming(TimeZoneInfo ReadIn, TimeZoneInfo Zone, ExportZoneChange Change)
{
    /// <param name="change">Null for a format whose times carry their own zone.</param>
    /// <returns>Null when the chat's times stay as they are: a zone of the same rules reads every time the same.</returns>
    public static ExportRetiming? Of(ExportCorpusChat chat, ExportZoneChange? change, TimeZoneInfo? zone) =>
        change is not null && zone is not null && ZoneOf(chat) is { } readIn && !readIn.HasSameRules(zone)
            ? new ExportRetiming(readIn, zone, change)
            : null;

    /// <summary>Whether the times of both chats were read alike: in one zone, or in two of the same rules. A zone this
    /// computer does not know is like no other.</summary>
    public static bool AreReadAlike(ExportCorpusChat chat, ExportCorpusChat other) =>
        string.Equals(chat.TimeZone, other.TimeZone, StringComparison.Ordinal)
        || (ZoneOf(chat) is { } zone && ZoneOf(other) is { } otherZone && zone.HasSameRules(otherZone));

    private static TimeZoneInfo? ZoneOf(ExportCorpusChat chat) =>
        chat.TimeZone is { } id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null;
}
