using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;

public enum DifferenceDegree
{
    Negligible,
    Slight,
    Marked,
}

public abstract record Takeaway;

/// <summary>Shares are percentages (0–100) of the two sides' combined total.</summary>
public sealed record ShareLead(string LeaderId, string OtherId, double LeaderShare, DifferenceDegree Degree)
{
    public double OtherShare => 100 - LeaderShare;
}

/// <summary>Never <see cref="DifferenceDegree.Slight"/>: the ratio already states the magnitude.</summary>
/// <param name="LeaderTextShare">Can be below 50 when the longer writer writes rarely.</param>
public sealed record LengthLead(
    string LeaderId,
    double LeaderMeanLength,
    double OtherMeanLength,
    double LeaderTextShare,
    DifferenceDegree Degree)
{
    public double Ratio => LeaderMeanLength / OtherMeanLength;
}

public sealed record VolumeTakeaway(ShareLead Messages, LengthLead? MessageLength) : Takeaway;

/// <summary>Starts: the first message after a session-splitting pause; ends: the last one before it.</summary>
public sealed record ConversationTakeaway(ShareLead Starts, ShareLead Ends, int PausesCount) : Takeaway;

/// <param name="HistoryDays">From the first to the last message, inclusive.</param>
/// <param name="LastMessageDay">The analysis does not know today's date; how long ago is for the wording.</param>
public sealed record RhythmTakeaway(
    DayOfWeek BusiestWeekday,
    int BusiestHour,
    int DaysWithMessages,
    int HistoryDays,
    TimePeriod? LongestSilence,
    DateOnly LastMessageDay) : Takeaway;

/// <param name="LeaderShare">Percentage of the messages with an author.</param>
/// <param name="HalfOfMessagesAuthorsCount">The fewest busiest authors who together wrote at least half.</param>
/// <param name="SilentMembersCount">Null without a roster: nobody is known to be silent.</param>
public sealed record GroupVolumeTakeaway(
    string LeaderId,
    double LeaderShare,
    int HalfOfMessagesAuthorsCount,
    int MembersCount,
    int? SilentMembersCount) : Takeaway;

public sealed record GroupResponseTakeaway(string LeaderId, int ReceivedReactions, int ReceivedReplies) : Takeaway;

public sealed record LiveliestDay(DateOnly Day, int AuthorsCount);

/// <param name="LiveliestDay">Null when every author wrote that day, which tells nothing.</param>
/// <param name="LastMessageDay">The analysis does not know today's date; how long ago is for the wording.</param>
public sealed record GroupRhythmTakeaway(
    DayOfWeek BusiestWeekday,
    int BusiestHour,
    LiveliestDay? LiveliestDay,
    TimePeriod? LongestSilence,
    DateOnly LastMessageDay) : Takeaway;

public sealed record YearAuthors(int AuthorsCount, int BaselineAuthorsCount);

/// <summary>Both counts are positive. Never <see cref="DifferenceDegree.Slight"/>: the ratio states it.</summary>
/// <param name="IsLatestYear">The last year may still be running, so it is compared only once it has outgrown the year
/// before.</param>
/// <param name="Authors">Group only.</param>
public sealed record YearChangeTakeaway(
    int Year,
    int MessagesCount,
    int BaselineYear,
    int BaselineMessagesCount,
    bool IsLatestYear,
    DifferenceDegree Degree,
    YearAuthors? Authors = null) : Takeaway
{
    public bool IsBusier => MessagesCount > BaselineMessagesCount;

    public double Ratio => RatioOf(MessagesCount, BaselineMessagesCount);

    internal static double RatioOf(int messagesCount, int baselineMessagesCount) =>
        (double)Math.Max(messagesCount, baselineMessagesCount) / Math.Min(messagesCount, baselineMessagesCount);
}
