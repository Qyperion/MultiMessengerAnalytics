using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Models.SentenceFragment;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Participants go by name, never a pronoun that would guess a gender.</summary>
public static class TakeawayWriter
{
    public static TakeawaySentence Write(
        Takeaway takeaway, Func<string, string> memberName, ShownPeriod shown, StatisticsConfiguration configuration)
    {
        SentenceFragment Member(string memberId) => new(SentenceFragmentKind.Subject, memberName(memberId), memberId);

        SentenceFragment[] fragments = takeaway switch
        {
            VolumeTakeaway volume => [.. MessageShare(volume.Messages, Member), .. MessageLength(volume, Member)],
            ConversationTakeaway conversation => [.. Starts(conversation.Starts, Member), .. Ends(conversation, Member)],
            RhythmTakeaway rhythm => [.. Rhythm(rhythm), .. SilentSince(rhythm.LastMessageDay, shown)],
            YearChangeTakeaway change => YearChange(change, shown),
            GroupVolumeTakeaway volume => GroupVolume(volume, Member, shown),
            GroupResponseTakeaway response => GroupResponse(response, Member),
            GroupRhythmTakeaway rhythm => [.. GroupRhythm(rhythm), .. SilentSince(rhythm.LastMessageDay, shown)],
            _ => throw new ArgumentOutOfRangeException(nameof(takeaway), takeaway.GetType().Name, "No wording for this takeaway."),
        };

        return new TakeawaySentence(takeaway, fragments, HintOf(takeaway, configuration));
    }

    private static string? HintOf(Takeaway takeaway, StatisticsConfiguration configuration) => takeaway is ConversationTakeaway
        ? $"A session starts after a pause of at least {ThresholdFormat.Duration(configuration.SessionPauseThreshold)}. " +
            $"Initiative counts only the first messages after {ThresholdFormat.Duration(configuration.InitiativeGapThreshold)} " +
            "of silence, so its share differs from this one on purpose."
        : null;

    private static SentenceFragment[] MessageShare(ShareLead lead, Func<string, SentenceFragment> member) =>
        lead.Degree == DifferenceDegree.Negligible
            ?
            [
                member(lead.LeaderId), " and ", member(lead.OtherId),
                $" write about equally often ({Percent(lead.LeaderShare)} and {Percent(lead.OtherShare)} of messages).",
            ]
            : [member(lead.LeaderId), $" writes {MoreOften(lead.Degree)}: ", Strong(Percent(lead.LeaderShare)), " of messages."];

    private static SentenceFragment[] MessageLength(VolumeTakeaway volume, Func<string, SentenceFragment> member)
    {
        if (volume.MessageLength is not { } length)
            return [];

        string meanLengths =
            $"({NumberFormat.Average(length.LeaderMeanLength)} vs {NumberFormat.Average(length.OtherMeanLength)} chars)";

        if (length.Degree == DifferenceDegree.Negligible)
            return [$" {AverageLengthComparison.SameLength} {meanLengths}."];

        bool alsoWritesMoreOften =
            volume.Messages.Degree != DifferenceDegree.Negligible && volume.Messages.LeaderId == length.LeaderId;

        // The one who writes longer can still write so rarely that most of the text is the other's.
        string textShareLink = length.LeaderTextShare >= 50 ? "and" : "but";

        return
        [
            " ", member(length.LeaderId), alsoWritesMoreOften ? " also writes " : " writes ",
            Strong($"{NumberFormat.Times(length.Ratio)} longer"), $" {meanLengths} {textShareLink} accounts for ",
            Strong(Percent(length.LeaderTextShare)), " of the text.",
        ];
    }

    private static SentenceFragment[] Starts(ShareLead lead, Func<string, SentenceFragment> member) =>
        lead.Degree == DifferenceDegree.Negligible
            ?
            [
                member(lead.LeaderId), " and ", member(lead.OtherId),
                $" open sessions about equally often ({Percent(lead.LeaderShare)} and {Percent(lead.OtherShare)}).",
            ]
            : [member(lead.LeaderId), $" opens sessions {MoreOften(lead.Degree)} (", Strong(Percent(lead.LeaderShare)), ")."];

    private static SentenceFragment[] Ends(ConversationTakeaway conversation, Func<string, SentenceFragment> member)
    {
        var lead = conversation.Ends;
        string pauses = $"of {NumberFormat.Integer(conversation.PausesCount)} pauses.";

        if (lead.Degree == DifferenceDegree.Negligible)
        {
            return
            [
                " ", member(lead.LeaderId), " and ", member(lead.OtherId),
                $" have the last word before a pause about equally often: {Percent(lead.LeaderShare)} and {Percent(lead.OtherShare)} {pauses}",
            ];
        }

        bool alsoOpensMoreOften =
            conversation.Starts.Degree != DifferenceDegree.Negligible && conversation.Starts.LeaderId == lead.LeaderId;

        return
        [
            " ", member(lead.LeaderId), $"{(alsoOpensMoreOften ? " also" : string.Empty)} {MoreOften(lead.Degree)} has the last word before a pause: ",
            Strong(Percent(lead.LeaderShare)), $" {pauses}",
        ];
    }

    private static SentenceFragment[] Rhythm(RhythmTakeaway rhythm)
    {
        SentenceFragment[] busiest = Busiest(rhythm.BusiestWeekday, rhythm.BusiestHour);

        return rhythm.LongestSilence is { } silence
            ?
            [
                .. busiest, " Messages on ", Strong(NumberFormat.Integer(rhythm.DaysWithMessages)),
                $" of {NumberFormat.Integer(rhythm.HistoryDays)} days; the longest silence lasted ",
                .. SilenceLength(silence), ".",
            ]
            : [.. busiest, " Messages on all ", Strong(NumberFormat.Integer(rhythm.HistoryDays)), $" {NumberFormat.Noun(rhythm.HistoryDays, "day")}."];
    }

    private static SentenceFragment[] Busiest(DayOfWeek weekday, int hour)
    {
        return ["Busiest on ", Strong($"{weekday}s"), " and at ", Strong(HourRange.Of(hour)), "."];
    }

    private static SentenceFragment[] SilenceLength(TimePeriod silence) =>
        [Strong(NumberFormat.Quantity(silence.PeriodDuration, "day")), $" ({MonthRange(silence)})"];

    private static SentenceFragment[] GroupVolume(
        GroupVolumeTakeaway volume, Func<string, SentenceFragment> member, ShownPeriod shown)
    {
        // The roster is the group as of today, so its silent members count only in a period that runs up to today.
        int? silentMembersCount = shown.ReachesToday ? volume.SilentMembersCount : null;
        string everyone = silentMembersCount is > 0
            ? NumberFormat.Quantity(volume.MembersCount, "member")
            : NumberFormat.Quantity(volume.MembersCount - (volume.SilentMembersCount ?? 0), "author");

        SentenceFragment[] leader = [member(volume.LeaderId), " writes the most: ", Strong(Percent(volume.LeaderShare)), " of messages"];

        // Past half, "half of all messages come from 1 of N" repeats the share; at exactly half the others may tie.
        SentenceFragment[] fragments = volume.LeaderShare > 50
            ? [.. leader, ", more than all the others together"]
            :
            [
                .. leader, ". Half of all messages come from ", Strong(NumberFormat.Integer(volume.HalfOfMessagesAuthorsCount)),
                $" of {everyone}",
            ];

        return silentMembersCount is int silent and > 0
            ? [.. fragments, $"; {NumberFormat.Quantity(silent, "member")} {(silent == 1 ? "has" : "have")} {NotWritten(shown)}."]
            : [.. fragments, "."];
    }

    private static string NotWritten(ShownPeriod shown) =>
        shown.IsAllTime ? "never written" : $"not written {shown.InPeriod}";

    private static SentenceFragment[] GroupResponse(GroupResponseTakeaway response, Func<string, SentenceFragment> member)
    {
        SentenceFragment[] Count(int count, string singular, string? plural = null) =>
            [Strong(NumberFormat.Integer(count)), $" {NumberFormat.Noun(count, singular, plural)}"];

        SentenceFragment[] reactions = Count(response.ReceivedReactions, "reaction");
        SentenceFragment[] replies = Count(response.ReceivedReplies, "reply", "replies");

        SentenceFragment[] received = (response.ReceivedReactions, response.ReceivedReplies) switch
        {
            ( > 0, > 0) => [.. reactions, " and ", .. replies],
            ( > 0, _) => reactions,
            _ => replies,
        };

        return [member(response.LeaderId), " draws the most response: ", .. received, "."];
    }

    private static SentenceFragment[] GroupRhythm(GroupRhythmTakeaway rhythm)
    {
        SentenceFragment[] busiest = Busiest(rhythm.BusiestWeekday, rhythm.BusiestHour);

        return (rhythm.LiveliestDay, rhythm.LongestSilence) switch
        {
            ({ } liveliest, { } silence) =>
                [.. busiest, " ", .. Liveliest(liveliest), "; the longest silence lasted ", .. SilenceLength(silence), "."],
            ({ } liveliest, null) => [.. busiest, " ", .. Liveliest(liveliest), "."],
            (null, { } silence) => [.. busiest, " The longest silence lasted ", .. SilenceLength(silence), "."],
            (null, null) => busiest,
        };
    }

    private static SentenceFragment[] Liveliest(LiveliestDay liveliest) =>
    [
        $"The liveliest day, {DateFormat.Day(liveliest.Day)}, had ",
        Strong(NumberFormat.Integer(liveliest.AuthorsCount)),
        $" {NumberFormat.Noun(liveliest.AuthorsCount, "member")} writing",
    ];

    private static SentenceFragment[] SilentSince(DateOnly lastMessageDay, ShownPeriod shown)
    {
        if (!shown.ReachesToday)
            return [];

        int years = LongSilence.WholeYearsBetween(lastMessageDay, shown.Today);
        return years >= 1 ? [" Last message ", Strong(NumberFormat.Quantity(years, "year")), " ago."] : [];
    }

    private static SentenceFragment[] YearChange(YearChangeTakeaway change, ShownPeriod shown)
    {
        // The latest year of a chat that has since gone quiet, or of an export, is over, not running.
        string verb = change.IsLatestYear && shown.HistoryGoesOn && change.Year == shown.Today.Year ? "is already" : "was";
        string authors = change.Authors switch
        {
            null => string.Empty,
            var (count, baselineCount) when count == baselineCount => $", from {NumberFormat.Quantity(count, "member")} in each year",
            var (count, baselineCount) => $", from {NumberFormat.Quantity(count, "member")} against {NumberFormat.Integer(baselineCount)}",
        };
        string counts =
            $"{Year(change.BaselineYear)}: {NumberFormat.Quantity(change.MessagesCount, "message")} against {NumberFormat.Integer(change.BaselineMessagesCount)}{authors}.";

        return change.Degree == DifferenceDegree.Negligible
            ? [Strong(Year(change.Year)), $" {verb} about as busy as {counts}"]
            :
            [
                Strong(Year(change.Year)), $" {verb} ",
                Strong($"{NumberFormat.Times(change.Ratio)} {(change.IsBusier ? "busier" : "quieter")}"), $" than {counts}",
            ];
    }

    private static string MoreOften(DifferenceDegree degree) =>
        degree == DifferenceDegree.Slight ? "slightly more often" : "more often";

    private static string Percent(double percentValue) => NumberFormat.PercentValue(percentValue);

    private static string Year(int year) => year.ToString(CultureInfo.InvariantCulture);

    private static string MonthRange(TimePeriod period) =>
        UnbrokenRange.Of(PeriodLabel.MonthRange(period.StartOfPeriod, period.EndOfPeriod));
}
