using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>A message's moment and id, made from the time its line writes.</summary>
internal readonly record struct WhatsAppStamp(DateTime Utc, long Id);

/// <summary>
/// Reads a chat's times, in the order of its file, as moments and gives each message its id. A line writes
/// the clock of the device that exported, with no zone, so the session's zone tells the moment. An hour the clock
/// skipped in spring is taken as the hour after; an hour it went through twice in autumn is the first one, unless that
/// puts the message before the newest one read — the newest, not the one before: a message that came late must not
/// pull the clock back — and the second one does not. The export has no message ids: they are made from the second of
/// the moment (<see cref="ExportMessageIds"/>); Android writes no seconds, so a message's place is within the minute.
/// </summary>
internal sealed class WhatsAppClock(TimeZoneInfo zone)
{
    private readonly ExportMessageIds _ids = new();
    private DateTime? _newest;

    public WhatsAppStamp Stamp(DateTime time)
    {
        var utc = UtcOf(DateTime.SpecifyKind(time, DateTimeKind.Unspecified));
        if (_newest is not { } newest || utc > newest)
            _newest = utc;

        return new WhatsAppStamp(utc, _ids.Next(new DateTimeOffset(utc).ToUnixTimeSeconds()));
    }

    private DateTime UtcOf(DateTime local)
    {
        if (zone.IsInvalidTime(local))
        {
            // The offset before the skipped hour: the time moves on by the length of the skip.
            var before = zone.GetUtcOffset(local.AddDays(-1));
            return DateTime.SpecifyKind(local - before, DateTimeKind.Utc);
        }

        if (!zone.IsAmbiguousTime(local))
            return DateTime.SpecifyKind(local - zone.GetUtcOffset(local), DateTimeKind.Utc);

        var offsets = zone.GetAmbiguousTimeOffsets(local);
        var first = DateTime.SpecifyKind(local - offsets.Max(), DateTimeKind.Utc);
        var second = DateTime.SpecifyKind(local - offsets.Min(), DateTimeKind.Utc);
        return _newest is { } newest && first < newest && second >= newest ? second : first;
    }
}
