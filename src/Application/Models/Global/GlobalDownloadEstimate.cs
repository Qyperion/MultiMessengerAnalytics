using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Telegram's flood waits dominate and vary, so the UI shows the time as a range.</summary>
public readonly record struct GlobalDownloadEstimate
{
    // Measured 2026-10-27 on 153 chats: 1 825 history requests in 23 min 10 s, mostly FLOOD_WAIT pauses; a chat's
    // other calls (roster, photos) are negligible, so a chat costs only its requests.
    public static readonly TimeSpan TimePerRequest = TimeSpan.FromSeconds(0.76);

    /// <summary>In the people's messages the picker's column shows, as <see cref="MessagesToDownload"/>: for a session that
    /// downloads, what the cache of the current schema holds (a fresh summary keeps no messages); for an import, what a
    /// run need not read again.</summary>
    public long AlreadyCoveredMessages { get; init; }

    /// <summary>In the people's messages the picker's column shows; the time is weighed by every row a run reads.</summary>
    public long MessagesToDownload { get; init; }

    public TimeSpan EstimatedDuration { get; init; }

    /// <summary>The chats a run reads beside, whose messages the messenger did not count.</summary>
    public int UncountedChats { get; init; }

    /// <summary>Without a chat counted to read, no time is not a run that takes none.</summary>
    public bool TellsTime => EstimatedDuration > TimeSpan.Zero || UncountedChats == 0;

    public string UncountedChatsText => $"{NumberFormat.Quantity(UncountedChats, "chat")} could not be counted";

    /// <summary>The time worded alike wherever a run's length is told: "under a minute" or "about 5–7 min".</summary>
    /// <param name="opensSentence">Capitalized, for a title or a value that stands first.</param>
    public static string HowLong(TimeSpan duration, bool opensSentence = false)
    {
        var words = duration < TimeSpan.FromMinutes(1) ? "under a minute" : $"about {duration.FormatEstimateRange()}";
        return opensSentence ? char.ToUpperInvariant(words[0]) + words[1..] : words;
    }

    public static GlobalDownloadEstimate For(IReadOnlyCollection<GlobalChatPickerRow> selectedRows, GlobalRunWording wording)
    {
        var toRead = selectedRows.Sum(row => (long)row.PeopleMessagesToRead);
        var requests = selectedRows.Sum(row => GlobalDownloadVolume.Requests(row.MessagesToDownload));
        var alreadyCovered = wording.Downloads
            ? selectedRows.Sum(row => (long)Math.Min(row.CachedMessagesCount, row.PeopleMessagesCount ?? 0))
            : selectedRows.Sum(row => (long)(row.PeopleMessagesCount ?? 0)) - toRead;

        return new GlobalDownloadEstimate
        {
            AlreadyCoveredMessages = alreadyCovered,
            MessagesToDownload = toRead,
            EstimatedDuration = requests * TimePerRequest,
            UncountedChats = selectedRows.Count(row => row.IsReadUncounted),
        };
    }
}
