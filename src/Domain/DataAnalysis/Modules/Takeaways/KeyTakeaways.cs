using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Takeaways;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;

public sealed class KeyTakeaways
{
    public IReadOnlyList<Takeaway> Items { get; } = [];

    public KeyTakeaways(DialogAnalysisResult analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);

        var dialog = analysis.WholeDialogStatistics;
        if (dialog.CountStatistics.MessagesCount < MinMessages
            || dialog.DateStatistics.CommunicationDuration < MinHistoryDays)
            return;

        var authors = analysis.ParticipantsStatistics
            .Where(stats => stats.CountStatistics.MessagesCount > 0)
            .ToList();

        Items = analysis.DialogKind == DialogKind.Group
            ? BuildGroup(analysis, dialog, authors)
            : BuildPrivate(analysis, dialog.DateStatistics, authors);
    }

    private static List<Takeaway> BuildPrivate(
        DialogAnalysisResult analysis, DateStatistics dates, IReadOnlyList<UserMessagesStatistics> authors)
    {
        var items = new List<Takeaway>();

        if (authors is [var first, var second])
        {
            items.Add(BuildVolume(first, second));

            // A bot chat has no Conversations tab, so a claim about its sessions could not be checked.
            bool isBotChat = analysis.Users.Any(user => user.IsBot);

            if (!isBotChat && BuildConversation(first.MemberId, second.MemberId, analysis.ConversationFlow) is { } conversation)
                items.Add(conversation);
        }

        if (BuildRhythm(analysis, dates) is { } rhythm)
            items.Add(rhythm);

        if (BuildYearChange(analysis.YearOverYear.ByYear) is { } yearChange)
            items.Add(yearChange);

        return items;
    }

    private static List<Takeaway> BuildGroup(
        DialogAnalysisResult analysis, UserMessagesStatistics dialog, IReadOnlyList<UserMessagesStatistics> authors)
    {
        var items = new List<Takeaway>();
        int messagesCount = dialog.CountStatistics.MessagesCount;

        if (authors.Count >= MinAuthorsForMemberTakeaways)
        {
            items.Add(BuildGroupVolume(analysis, authors));

            if (BuildGroupResponse(analysis.Influence, messagesCount) is { } response)
                items.Add(response);
        }

        if (BuildGroupRhythm(analysis, dialog.DateStatistics, authors.Count) is { } rhythm)
            items.Add(rhythm);

        if (BuildYearChange(analysis.YearOverYear.ByYear) is { } yearChange)
            items.Add(yearChange with { Authors = AuthorsOf(yearChange, analysis.ActiveAuthors) });

        return items;
    }

    private static VolumeTakeaway BuildVolume(UserMessagesStatistics first, UserMessagesStatistics second) =>
        new(
            LeadByShare(
                first.MemberId, first.CountStatistics.MessagesCount,
                second.MemberId, second.CountStatistics.MessagesCount),
            BuildLengthLead(first, second));

    private static LengthLead? BuildLengthLead(UserMessagesStatistics first, UserMessagesStatistics second)
    {
        if (first.CountStatistics.MeanMessageLength is not { } firstMeanLength
            || second.CountStatistics.MeanMessageLength is not { } secondMeanLength)
            return null;

        var (leader, leaderMeanLength, other, otherMeanLength) = firstMeanLength >= secondMeanLength
            ? (first, firstMeanLength, second, secondMeanLength)
            : (second, secondMeanLength, first, firstMeanLength);

        long leaderChars = leader.CountStatistics.CharsCount;

        return new LengthLead(
            leader.MemberId,
            leaderMeanLength,
            otherMeanLength,
            LeaderTextShare: PercentageShares.Of(leaderChars, leaderChars + other.CountStatistics.CharsCount),
            DegreeOfRatio(leaderMeanLength / otherMeanLength));
    }

    private static ConversationTakeaway? BuildConversation(
        string firstId, string secondId, ConversationFlowStatistics flow)
    {
        if (flow.AnalyzedTransitionsCount < MinConversations)
            return null;

        var first = flow.ResultByUserId[firstId];
        var second = flow.ResultByUserId[secondId];

        return new ConversationTakeaway(
            Starts: LeadByShare(firstId, first.ReviverCount, secondId, second.ReviverCount),
            Ends: LeadByShare(firstId, first.KillerCount, secondId, second.KillerCount),
            flow.AnalyzedTransitionsCount);
    }

    private static RhythmTakeaway? BuildRhythm(DialogAnalysisResult analysis, DateStatistics dates) =>
        analysis.Highlights is { BusiestWeekday: { } weekday, BusiestHour: { } hour }
            ? new(
                weekday.Day,
                hour.Hour,
                dates.DaysWithMessages,
                dates.CommunicationDuration,
                dates.MaxPeriodWithoutMessages,
                LastMessageDay(analysis, dates))
            : null;

    private static GroupVolumeTakeaway BuildGroupVolume(
        DialogAnalysisResult analysis, IReadOnlyList<UserMessagesStatistics> authors)
    {
        // Stable, so a tie keeps the earlier author first — the order the Overview leaderboard ranks in.
        var ranked = authors.OrderByDescending(author => author.CountStatistics.MessagesCount).ToList();

        var authorIds = authors.Select(author => author.MemberId).ToHashSet(StringComparer.Ordinal);
        int? silentMembersCount = analysis.Roster.Count > 0
            ? analysis.Roster.Count(member => !authorIds.Contains(member.UserId))
            : null;

        var leader = ranked[0];
        return new GroupVolumeTakeaway(
            leader.MemberId,
            LeaderShare: 100.0 * analysis.MessageShareOf(leader),
            AuthorsCarryingHalf(ranked, analysis.AuthoredMessagesCount),
            MembersCount: authors.Count + (silentMembersCount ?? 0),
            silentMembersCount);
    }

    // The ranked authors wrote every authored message between them, so the last of them always completes half.
    private static int AuthorsCarryingHalf(IReadOnlyList<UserMessagesStatistics> ranked, int authoredMessagesCount)
    {
        long carried = 0;
        for (int index = 0; index < ranked.Count; index++)
        {
            carried += ranked[index].CountStatistics.MessagesCount;
            if (2 * carried >= authoredMessagesCount)
                return index + 1;
        }

        return ranked.Count;
    }

    private static GroupResponseTakeaway? BuildGroupResponse(InfluenceStatistics influence, int messagesCount)
    {
        int responses = influence.TotalReceivedReactions + influence.TotalReceivedReplies;
        if (PercentageShares.Of(responses, messagesCount) < MinResponsesPercentOfMessages)
            return null;

        return influence.UsersResults is [{ ReceivedEngagement: > 0 } leader, ..]
            ? new GroupResponseTakeaway(leader.UserId, leader.ReceivedReactions, leader.ReceivedReplies)
            : null;
    }

    private static GroupRhythmTakeaway? BuildGroupRhythm(
        DialogAnalysisResult analysis, DateStatistics dates, int authorsCount) =>
        analysis.Highlights is { BusiestWeekday: { } weekday, BusiestHour: { } hour }
            ? new(
                weekday.Day,
                hour.Hour,
                analysis.Highlights.LiveliestDay is { } liveliest && liveliest.DistinctAuthors < authorsCount
                    ? new LiveliestDay(DateOnly.FromDateTime(liveliest.Date), liveliest.DistinctAuthors)
                    : null,
                dates.MaxPeriodWithoutMessages,
                LastMessageDay(analysis, dates))
            : null;

    private static DateOnly LastMessageDay(DialogAnalysisResult analysis, DateStatistics dates) =>
        DateOnly.FromDateTime(analysis.Configuration.DayBoundary.DayOf(dates.LastMessageDate));

    private static YearAuthors AuthorsOf(YearChangeTakeaway change, ActiveAuthorsTimeline activeAuthors)
    {
        var authorsByYear = activeAuthors.PointsByGrouping[ActivityChartGrouping.Year]
            .ToDictionary(point => point.PeriodStart.Year, point => point.DistinctAuthors);

        return new YearAuthors(
            authorsByYear.GetValueOrDefault(change.Year),
            authorsByYear.GetValueOrDefault(change.BaselineYear));
    }

    // The history's own edges cut its first and latest calendar years short; only the years between are whole.
    private static YearChangeTakeaway? BuildYearChange(IReadOnlyList<YearOverYearMonthlyData> byYear) => byYear switch
    {
        [_, .., var previous, var latest] when latest.TotalForYear > previous.TotalForYear => CompareYears(latest, previous, isLatestYear: true),
        [_, .., var baseline, var previous, _] => CompareYears(previous, baseline, isLatestYear: false),
        _ => null,
    };

    private static YearChangeTakeaway? CompareYears(YearOverYearMonthlyData year, YearOverYearMonthlyData baseline, bool isLatestYear)
    {
        if (baseline.TotalForYear == 0 || year.TotalForYear + baseline.TotalForYear < MinYearChangeMessages)
            return null;

        var degree = DegreeOfRatio(YearChangeTakeaway.RatioOf(year.TotalForYear, baseline.TotalForYear));
        return new YearChangeTakeaway(year.Year, year.TotalForYear, baseline.Year, baseline.TotalForYear, isLatestYear, degree);
    }

    private static ShareLead LeadByShare(string firstId, long firstCount, string secondId, long secondCount)
    {
        var (leaderId, leaderCount, otherId) = firstCount >= secondCount
            ? (firstId, firstCount, secondId)
            : (secondId, secondCount, firstId);

        double leaderShare = PercentageShares.Of(leaderCount, firstCount + secondCount);
        double leadPoints = leaderShare - 50;

        var degree = leadPoints < NegligibleLeadPoints ? DifferenceDegree.Negligible
            : leadPoints < SlightLeadPoints ? DifferenceDegree.Slight
            : DifferenceDegree.Marked;

        return new ShareLead(leaderId, otherId, leaderShare, degree);
    }

    private static DifferenceDegree DegreeOfRatio(double ratio) =>
        ratio < NegligibleRatio ? DifferenceDegree.Negligible : DifferenceDegree.Marked;
}
