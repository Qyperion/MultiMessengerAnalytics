using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// A chat's messages read in one zone, as reading its file in another makes them: each message's time as the device
/// showed it is read anew in file order by <see cref="WhatsAppClock"/>, so its moment and id follow, and with the id the
/// replies that answer it and the album it names. A time the first zone skipped in spring comes back an hour later,
/// since the moment kept does not tell it from the hour after.
/// </summary>
internal static class WhatsAppZoneChange
{
    /// <param name="messages">Oldest first, as the corpus keeps them, which is the order of the file.</param>
    public static void Apply(IReadOnlyList<DtoMessage> messages, TimeZoneInfo readIn, TimeZoneInfo zone)
    {
        var clock = new WhatsAppClock(zone);
        var ids = new Dictionary<string, string>(messages.Count, StringComparer.Ordinal);
        foreach (var message in messages)
        {
            var shown = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(message.Date, DateTimeKind.Utc), readIn);
            var stamp = clock.Stamp(shown);
            var id = stamp.Id.ToString(CultureInfo.InvariantCulture);
            ids[message.MessageId] = id;
            message.MessageId = id;
            message.Date = stamp.Utc;

            // A phone marks an edit with no time of its own.
            message.EditDate = message.EditDate is null ? null : stamp.Utc;
        }

        foreach (var message in messages)
        {
            message.ReplyToMessageId = message.ReplyToMessageId is { } replyTo ? ids.GetValueOrDefault(replyTo, replyTo) : null;
            message.GroupedId = message.GroupedId is { } album ? ids.GetValueOrDefault(album, album) : null;
        }
    }
}
