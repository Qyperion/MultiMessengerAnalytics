using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

public sealed class HighlightsStatistics
{
    public DayHighlight? BiggestDay { get; }
    public HourHighlight? BusiestHour { get; }

    public SessionHighlight? LongestSession { get; }

    public int LongestMonologueLength { get; }
    public string LongestMonologueUser { get; } = string.Empty;

    public TimePeriod? LongestStreak { get; }
    public TimePeriod? LongestSilence { get; }

    public FirstMessageHighlight? FirstMessage { get; }

    /// <summary>From the first to the last message, inclusive.</summary>
    public int CommunicationDays { get; }

    public WeekdayHighlight? BusiestWeekday { get; }

    public LongestMessageHighlight? LongestMessage { get; }

    public EmojiHighlight? TopEmoji { get; }

    /// <inheritdoc cref="HighlightBuilders.TopWords"/>
    public IReadOnlyList<WordElement> TopWords { get; } = [];

    public CallHighlight? LongestCall { get; }

    public int LongestCallSeconds => LongestCall?.Seconds ?? 0;

    public MostReactedMessageHighlight? MostReactedMessage { get; }

    public MostActiveMemberHighlight? MostActiveMember { get; }

    public LiveliestDayHighlight? LiveliestDay { get; }

    /// <param name="messages">The dialog's messages as its whole counts them (<see cref="Message.IsAuthored"/>).</param>
    /// <param name="activeAuthors">Built with the same <paramref name="dayBoundary"/>.</param>
    public HighlightsStatistics(
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        IReadOnlyList<UserMessagesStatistics> usersStatistics,
        DialogSessionStatistics sessions,
        MonologueStatistics monologues,
        WordsStatistics words,
        DateStatistics dateStatistics,
        ActiveAuthorsTimeline activeAuthors,
        DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(usersStatistics);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(monologues);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(dateStatistics);
        ArgumentNullException.ThrowIfNull(activeAuthors);

        if (messages.IsEmpty())
            return;

        BiggestDay = HighlightBuilders.BiggestDay(messages, dayBoundary);
        BusiestHour = HighlightBuilders.BusiestHour(dateStatistics);
        LongestSession = BuildLongestSession(sessions);

        var topMonologue = monologues.UsersResults
            .Where(r => r.LongestMonologueLength > 0)
            .OrderByDescending(r => r.LongestMonologueLength)
            .ThenBy(r => r.UserId, StringComparer.Ordinal)
            .FirstOrDefault();
        LongestMonologueLength = topMonologue?.LongestMonologueLength ?? 0;
        LongestMonologueUser = topMonologue?.Username ?? string.Empty;

        LongestStreak = dateStatistics.MaxPeriodWithMessages;
        LongestSilence = dateStatistics.MaxPeriodWithoutMessages;

        var nameById = ParticipantNames.ById(users);
        FirstMessage = BuildFirstMessage(messages, nameById);
        CommunicationDays = dateStatistics.CommunicationDuration;
        BusiestWeekday = HighlightBuilders.BusiestWeekday(dateStatistics);
        LongestMessage = BuildLongestMessage(messages, nameById);
        TopEmoji = HighlightBuilders.TopEmoji(words);
        TopWords = HighlightBuilders.TopWords(words);
        LongestCall = BuildLongestCall(messages, nameById);
        MostReactedMessage = BuildMostReactedMessage(messages, nameById);
        MostActiveMember = BuildMostActiveMember(usersStatistics, nameById);
        LiveliestDay = BuildLiveliestDay(activeAuthors);
    }

    private static FirstMessageHighlight BuildFirstMessage(IReadOnlyCollection<Message> messages, IReadOnlyDictionary<string, string> nameById)
    {
        // The caller guarantees a non-empty corpus.
        var first = messages.Min(MessageOrder.Sent)!;

        return new FirstMessageHighlight
        {
            MessageId = first.MessageId,
            Date = first.Date,
            UserId = first.FromId,
            Username = ParticipantNames.NameOrDash(nameById, first.FromId),
            TextPreview = TextPreview.Of(first.Text),
        };
    }

    private static LongestMessageHighlight? BuildLongestMessage(IReadOnlyCollection<Message> messages, IReadOnlyDictionary<string, string> nameById)
    {
        if (TopMessage.LongestText(messages) is not (var longest, var chars))
            return null;

        return new LongestMessageHighlight
        {
            MessageId = longest.MessageId,
            Chars = chars,
            UserId = longest.FromId,
            Username = ParticipantNames.NameOrDash(nameById, longest.FromId),
            Date = longest.Date,
            TextPreview = TextPreview.Of(longest.Text),
        };
    }

    // One-to-one calls only, matching CallStatistics.
    private static CallHighlight? BuildLongestCall(IReadOnlyCollection<Message> messages, IReadOnlyDictionary<string, string> nameById)
    {
        var calls = messages.Where(message => message.Call is { Type: CallType.AudioCall or CallType.VideoCall });
        if (TopMessage.Of(calls, message => message.Call.TalkSeconds) is not (var longest, var seconds))
            return null;

        return new CallHighlight
        {
            MessageId = longest.MessageId,
            Seconds = seconds,
            Type = longest.Call.Type,
            UserId = longest.FromId,
            Username = ParticipantNames.NameOrDash(nameById, longest.FromId),
            Date = longest.Date,
        };
    }

    private static SessionHighlight? BuildLongestSession(DialogSessionStatistics sessions)
    {
        var longest = sessions.Sessions
            .OrderByDescending(s => s.Messages.Count)
            .FirstOrDefault();
        if (longest is null)
            return null;

        return new SessionHighlight
        {
            Start = longest.Start,
            MessagesCount = longest.Messages.Count,
            Duration = longest.Duration,
            FirstMessageId = longest.Messages[0].MessageId,
        };
    }

    private static MostReactedMessageHighlight? BuildMostReactedMessage(
        IReadOnlyCollection<Message> messages, IReadOnlyDictionary<string, string> nameById)
    {
        if (TopMessage.Of(messages, message => message.ReactionsCount) is not (var top, var reactions))
            return null;

        return new MostReactedMessageHighlight
        {
            MessageId = top.MessageId,
            ReactionsCount = reactions,
            UserId = top.FromId,
            Username = ParticipantNames.NameOrDash(nameById, top.FromId),
            Date = top.Date,
            TextPreview = TextPreview.Of(top.Text),
        };
    }

    private static MostActiveMemberHighlight? BuildMostActiveMember(
        IReadOnlyList<UserMessagesStatistics> usersStatistics, IReadOnlyDictionary<string, string> nameById)
    {
        var top = usersStatistics
            .Participants()
            .Select(stats => (UserId: stats.MemberId, Count: stats.CountStatistics.MessagesCount))
            .OrderByDescending(entry => entry.Count)
            .ThenBy(entry => entry.UserId, StringComparer.Ordinal)
            .FirstOrDefault();

        if (top.UserId is null)
            return null;

        return new MostActiveMemberHighlight
        {
            UserId = top.UserId,
            Username = ParticipantNames.NameOrDash(nameById, top.UserId),
            MessagesCount = top.Count,
        };
    }

    // Reuses the timeline's daily peak so the two never drift apart.
    private static LiveliestDayHighlight? BuildLiveliestDay(ActiveAuthorsTimeline activeAuthors)
    {
        if (!activeAuthors.PeaksByGrouping.TryGetValue(ActivityChartGrouping.Day, out var liveliest))
            return null;

        return new LiveliestDayHighlight
        {
            Date = liveliest.PeriodStart,
            DistinctAuthors = liveliest.DistinctAuthors,
            MessagesCount = liveliest.MessagesCount,
        };
    }
}
