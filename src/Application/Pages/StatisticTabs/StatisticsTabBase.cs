using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public abstract class StatisticsTabBase : AnalysisTabBase
{
    // A table cell renders a bare number without the thousands separator the rest of the page shows.
    protected static string Integer(long value) => NumberFormat.Integer(value);

    [Parameter] public DialogAnalysisResult Statistics { get; set; } = default!;

    /// <summary>Null outside a statistics page (unit tests, the global page): the tab's own colors apply.</summary>
    [CascadingParameter(Name = CascadeNames.MemberColors)]
    public MemberColors? PageMemberColors { get; set; }

    [CascadingParameter(Name = CascadeNames.ShownPeriod)]
    public ShownPeriod? PageShownPeriod { get; set; }

    /// <summary>Null outside a conversation's statistics page: a tab then reads earlier years and the names of those who
    /// wrote only before the period from its own analysis.</summary>
    [CascadingParameter(Name = CascadeNames.WholeHistory)]
    public DialogAnalysisResult? PageWholeHistory { get; set; }

    /// <summary>A period slice holds neither the earlier years nor their messages and authors.</summary>
    protected DialogAnalysisResult WholeHistory => PageWholeHistory ?? Statistics;

    protected ShownPeriod ShownPeriod => PageShownPeriod ?? ShownPeriod.AllTimeAsOf(AppState.StatisticsToday, AppState.HistoryGoesOn);

    protected string InChatOrPeriod => ShownPeriod.InPeriodOr("in this chat");

    /// <summary>Ends "No replies between members …": in a period other than all time "yet" would speak of the whole
    /// history.</summary>
    protected string InPeriodOrYet => ShownPeriod.InPeriodOr("yet");

    protected CoveredDays CoveredDays => ShownPeriod.CoveredDays(Statistics.FirstCoveredDay);

    /// <summary>Over the steps that hold a day of the shown period, as every axis of the tabs runs.</summary>
    protected TrendStatistics Trends => GetOrCompute(nameof(Trends), () => ShownPeriod.IsAllTime
        ? Statistics.TrendStatistics
        : Statistics.TrendStatistics.OverSteps(ShownPeriod.HoldsADayOf));

    /// <summary>The whole chat's line, then one per participant, over the same steps.</summary>
    protected IReadOnlyList<ActivitySeries> MessagesOverTime(ActivityChartGrouping grouping) =>
        GetOrCompute($"{nameof(MessagesOverTime)}:{grouping}", () => OverTime(Statistics.BaseChartStatistics.ActivityByMessagesChart, grouping));

    /// <inheritdoc cref="MessagesOverTime"/>
    protected IReadOnlyList<ActivitySeries> CharactersOverTime(ActivityChartGrouping grouping) =>
        GetOrCompute($"{nameof(CharactersOverTime)}:{grouping}", () => OverTime(Statistics.BaseChartStatistics.ActivityByCharsChart, grouping));

    private IReadOnlyList<ActivitySeries> OverTime(
        IReadOnlyList<Dictionary<ActivityChartGrouping, ActivitySeries>>? chart, ActivityChartGrouping grouping) =>
    [
        .. (chart ?? []).Select(byGrouping => byGrouping[grouping])
            .Select(series => series with { Points = ShownPeriod.StepsOf(series.Points, point => point.PeriodStart) }),
    ];

    /// <summary>A bare day of a moment is its statistics day; a moment shown with its time stays on the clock.</summary>
    protected string DayLabel(DateTime moment) => DateFormat.Day(DayOf(moment));

    protected DateTime DayOf(DateTime moment) => Statistics.Configuration.DayBoundary.DayOf(moment);

    protected PartialPeriodMarks MonthlyPartialPeriods(IEnumerable<DateTime> monthStarts) =>
        PartialPeriodMarks.Of(monthStarts, ActivityChartGrouping.Month, CoveredDays);

    protected PartialPeriodMarks YearlyPartialPeriods(IEnumerable<int> years) =>
        PartialPeriodMarks.Of(years.Select(year => new DateTime(year, 1, 1)), ActivityChartGrouping.Year, CoveredDays);

    protected override bool Tells(SourceData data) => Statistics.Tells(data);

    protected override string NarrowerSourceName => MissingDataNotes.ThisChatsSource;

    protected MediaTypeSet MediaTypes => Statistics.Configuration.MediaTypes;

    protected VoiceLabels VoiceLabels => VoiceLabels.For(MediaTypes);

    protected bool TellsReplies => Tells(SourceData.ReplyLinks);

    protected string? ReplyLinksNote => MissingNote(SourceData.ReplyLinks);

    protected bool TellsReactions => Tells(SourceData.Reactions);

    protected ReceivedEngagementWords ReceivedEngagement => new(TellsReplies, TellsReactions, ShownPeriod);

    protected bool TellsSeconds => Tells(SourceData.Seconds);

    protected string? SecondsNote => MissingNote(SourceData.Seconds);

    /// <summary>A gap between messages, cut to what the message times know.</summary>
    protected string FormatGap(TimeSpan span) => span.FormatSpan(TellsSeconds);

    /// <summary>For what is built on both replies and reactions: the page offers it while it knows either.</summary>
    protected string? EngagementNote => MissingNote(SourceData.ReplyLinks | SourceData.Reactions);

    protected bool IsGroup => Statistics.DialogKind == DialogKind.Group;

    [CascadingParameter(Name = CascadeNames.IsPairOfGroupMembers)]
    public bool IsPairOfGroupMembers { get; set; }

    protected string ParticipantNoun => IsGroup || IsPairOfGroupMembers ? "Member" : "User";

    protected int TopK => AppState.StatisticsSettings.EffectiveGroupTopMembers;

    protected ChartedMembers ChartedMembers => ChartedMembers.Of(TopK, UsersStatistics.Count);

    protected CommonWords CommonWords => Statistics.CommonWords;

    protected override MetricHelpContext HelpContext =>
        MetricHelpContext.Of(Statistics.Configuration, AppState.StatisticsSettings);

    // A chart-heavy tab must not re-render on background scouting or dialog-loading ticks.
    protected override StateTopic SubscribedTopics => StateTopic.Statistics;

    protected override object ShownAnalysis => Statistics;

    private GroupPresentationContext? _presentation;

    protected GroupPresentationContext Presentation =>
        _presentation ??= new GroupPresentationContext(Statistics, PageMemberColors?.For(Statistics));

    // A top-K or common-words change brings no new Statistics, but the page re-passes parameters on
    // StateTopic.Statistics, so the values derived under the old choice drop then. A page open past the start of a new
    // day passes a new shown period, whose today the partial periods and the eras count to.
    protected override object DerivedFrom => (Statistics, PageMemberColors, PageShownPeriod, TopK, ShowCommonWords);

    protected override void OnDerivedValuesDropped() => _presentation = null;

    protected UserMessagesStatistics AllUsersStatistics => Presentation.AllUsersStatistics;

    /// <summary>A chart of lengths or characters has no point to draw without a text message, so its card says this
    /// instead.</summary>
    protected bool HasTextMessages => AllUsersStatistics.CountStatistics.TextMessagesCount > 0;

    protected string NoTextMessagesLine => $"No text messages {InChatOrPeriod}.";

    protected IReadOnlyList<UserMessagesStatistics> UsersStatistics => Presentation.UsersStatistics;

    protected IReadOnlyList<UserMessagesStatistics> FilterRealUsers(Func<UserMessagesStatistics, bool> predicate) =>
        UsersStatistics.Where(predicate).ToList();

    protected IReadOnlyList<TRow> RankedMembers<TRow>(string cacheKey, Func<RankedMember, TRow> selector) =>
        Presentation.RankedMembers(cacheKey, selector);

    protected virtual IReadOnlyList<MemberOption> MemberOptions => RankedMembers(nameof(MemberOptions), MemberOption.WithMessages);

    protected GroupBreakdown BuildBreakdown(
        string cacheKey,
        Func<UserMessagesStatistics, double> rankMetric,
        IReadOnlyList<BreakdownColumn> columns) =>
        Presentation.BuildBreakdown(cacheKey, rankMetric, columns, TopK);

    protected bool FoldsMembers(Func<UserMessagesStatistics, double> rankMetric) => Presentation.FoldsMembers(rankMetric, TopK);

    protected IReadOnlyList<UserMessagesStatistics> TopMembersByMessages(int? topK = null) =>
        Presentation.TopMembersByMessages(topK ?? TopK);

    protected IReadOnlyList<GroupSeriesSelection<TSeries>> SelectGroupSeries<TSeries>(
        IReadOnlyList<TSeries> series, Func<TSeries, string?> userIdOf) =>
        Presentation.SelectGroupSeries(series, userIdOf, TopK);

    protected IReadOnlyList<UserMessagesStatistics> SeriesMembers => IsGroup ? Presentation.SeriesMembers(TopK) : UsersStatistics;

    /// <summary>The two of a private chat stand in one order on every tab, the owner first; a group keeps the ranking it
    /// is given.</summary>
    protected IReadOnlyList<TResult> InMemberOrder<TResult>(IEnumerable<TResult> ranked, Func<TResult, string> userIdOf)
    {
        if (IsGroup)
            return [.. ranked];

        var order = UsersStatistics.Select(ResolveMemberId).ToList();
        return [.. ranked.OrderBy(result => order.IndexOf(userIdOf(result)))];
    }

    protected IReadOnlyList<string> SeriesTailIds => IsGroup ? Presentation.TailUserIds(TopK) : [];

    protected IReadOnlyList<string> SeriesColors
    {
        get
        {
            List<string?> userIds = [.. SeriesMembers.Select(ResolveMemberId)];
            if (SeriesTailIds.Count > 0)
                userIds.Add(null);
            return UserColorsPalette.ShownMemberColors(GetUserColorMap(), userIds);
        }
    }

    /// <summary>The page's colors of the members a chart draws, in their order: by position a member who alone wrote in
    /// a period would take the color of whoever comes first in the chat.</summary>
    protected IReadOnlyList<string> ColorsOf(IEnumerable<UserMessagesStatistics> members) =>
        UserColorsPalette.ShownMemberColors(GetUserColorMap(), [.. members.Select(member => (string?)ResolveMemberId(member))]);

    protected IReadOnlyDictionary<string, string> SeriesColorMap => GetOrCompute(nameof(SeriesColorMap), () =>
    {
        var map = new Dictionary<string, string>(GetUserColorMap(), StringComparer.Ordinal);
        var colors = SeriesColors;
        for (int i = 0; i < SeriesMembers.Count; i++)
            map[ResolveMemberId(SeriesMembers[i])] = colors[i];
        return (IReadOnlyDictionary<string, string>)map;
    });

    /// <summary>A line per participant of a private chat or of a pair: a group's shares over time are on Trends.</summary>
    protected MemberShareChart BuildMonthlyShareChart<TMonth>(
        IReadOnlyList<(DateTime Month, TMonth? Point)> months, Func<TMonth, IReadOnlyDictionary<string, double>> sharesOf)
        where TMonth : class
    {
        var labels = months.Select(month => PeriodLabel.Month(month.Month)).ToList();

        return new MemberShareChart([.. UsersStatistics.Select(SeriesOf)], SeriesColors);

        MemberShareSeries SeriesOf(UserMessagesStatistics member) => new(ResolveMemberName(member),
        [
            .. months.Select((month, index) => new MemberSharePoint(
                labels[index],
                month.Point is { } point ? Math.Round(sharesOf(point).GetValueOrDefault(ResolveMemberId(member)), 1, MidpointRounding.ToEven) : null)),
        ]);
    }

    /// <summary>A line per member over the calendar years from the first to the last in which any of them has a
    /// share; a year without one breaks that member's line.</summary>
    /// <param name="shareIn">0..1; null where the member's year has no share.</param>
    protected MemberShareChart BuildYearlyShareChart(
        IReadOnlyList<UserMessagesStatistics> members, IEnumerable<int> years, Func<UserMessagesStatistics, int, double?> shareIn)
    {
        var all = years.Where(ShownPeriod.HoldsADayOf).ToList();
        var withShare = all.Where(year => members.Any(member => shareIn(member, year) is not null)).ToList();
        var shown = withShare.Count == 0 ? [] : all.Where(year => year >= withShare[0] && year <= withShare[^1]).ToList();

        var series = members
            .Select(member => new MemberShareSeries(ResolveMemberName(member),
            [
                .. shown.Select(year => new MemberSharePoint(
                    PeriodLabel.Format(new DateTime(year, 1, 1), ActivityChartGrouping.Year), shareIn(member, year) * 100)),
            ]))
            .ToList();
        return new MemberShareChart(series, ColorsOf(members)) { PartialPeriods = YearlyPartialPeriods(shown) };
    }

    protected static ApexCharts.ApexChartOptions<MemberSharePoint> BuildYearlyShareOptions(MemberShareChart chart, string yAxisTitle)
    {
        var options = ApexChartOptionsFactory.StartValueAxisAtZero(ApexChartOptionsFactory.CreateMarkedLineChartOptions<MemberSharePoint>(
            yAxisTitle, xAxisTitle: "Year", colors: [.. chart.Colors]));
        ApexChartOptionsFactory.UseRoundFractionalAxis(options, chart.Series.SelectMany(series => series.Points).Select(point => point.Share ?? 0));
        ApexChartOptionsFactory.MarkPartialPeriods(options, chart.PartialPeriods);
        return ApexChartOptionsFactory.WithOneDecimalShareTooltip(options);
    }

    /// <summary>The last sentence of a yearly share chart's note; empty when nobody is left out for being past the top.</summary>
    protected string DrawnMembersNote(int drawn, string most) => IsGroup && UsersStatistics.Count > drawn
        ? $" The {NumberFormat.Quantity(drawn, ParticipantNoun.ToLowerInvariant())} with the most {most} {(drawn == 1 ? "is" : "are")} drawn."
        : string.Empty;

    /// <summary>A line needs two points: with a share in one period only there is nothing to draw.</summary>
    protected static bool HasSharesInSeveralPeriods(MemberShareChart chart) =>
        chart.Series is [var first, ..]
        && Enumerable.Range(0, first.Points.Count)
            .Count(index => chart.Series.Any(series => series.Points[index].Share is not null)) > 1;

    /// <remarks>A null <paramref name="userId"/> selects the aggregate scope, whose <c>User</c> is null.</remarks>
    protected UserMessagesStatistics GetUserStatistics(string? userId) => Presentation.GetUserStatistics(userId);

    protected string ResolveUserName(string? userId) => Presentation.ResolveUserName(userId);

    protected string DisplayNameOf(string fullName) => Presentation.DisplayNameOf(fullName);

    protected static string ResolveMemberId(UserMessagesStatistics user) => GroupPresentationContext.ResolveMemberId(user);

    protected static string ResolveMemberName(UserMessagesStatistics user) => GroupPresentationContext.ResolveMemberName(user);

    protected IReadOnlyDictionary<string, string> GetUserColorMap() => Presentation.UserColorMap;

    protected string ColorOfMember(string? userId) => UserColorsPalette.MemberColor(GetUserColorMap(), userId);

    protected IReadOnlyDictionary<string, string> MemberNamesById =>
        GetOrCompute(nameof(MemberNamesById), () => (IReadOnlyDictionary<string, string>)Statistics.Users
            .GroupBy(user => user.Id).ToDictionary(group => group.Key, group => MemberDisplayName.Of(group.First())));

    protected IReadOnlyDictionary<string, int> MessagesCountByMemberId =>
        GetOrCompute(nameof(MessagesCountByMemberId), () => (IReadOnlyDictionary<string, int>)UsersStatistics
            .ToDictionary(ResolveMemberId, user => user.CountStatistics.MessagesCount));

    private DtoChatRoster? Roster => AppState.Residency.GetChatRoster(Statistics.TargetDialogId);

    protected IReadOnlyCollection<DtoUser> RosterUsers => Roster?.Users ?? [];

    /// <summary>From the whole history's authors, so a member keeps their number among namesakes in every period.</summary>
    protected IReadOnlyDictionary<string, string> RosterNameById =>
        GetOrCompute(nameof(RosterNameById), () =>
            RosterNames.Build(WholeHistory.Users, AppState.Residency.GetNamedPeople(Statistics.TargetDialogId)));

    /// <summary>Who is in the group now. Empty without a member list, though a source may still hold a roster of those who
    /// wrote or acted: no one is then known to be silent or to have left.</summary>
    protected IReadOnlySet<string> RosterMemberIds => GetOrCompute(nameof(RosterMemberIds), () =>
        Tells(SourceData.Roster) && Roster is { } roster ? GroupHeadcount.MemberIdsOf(roster) : FrozenSet<string>.Empty);

    // The users also name those who invited a member and left: known by name, but no silent members.
    protected IReadOnlyList<DtoUser> SilentRosterMembers => GetOrCompute(nameof(SilentRosterMembers), () =>
        RosterNames.Silent(Statistics.Users, RosterUsers.Where(user => user.Id?.Id is { } id && RosterMemberIds.Contains(id))));

    /// <summary>For anyone a service line may name: they need not have written in the period, or at all.</summary>
    protected string ResolveMemberOrRosterName(string userId)
    {
        var resolved = ResolveUserName(userId);
        if (!string.Equals(resolved, userId, StringComparison.Ordinal))
            return resolved;

        return MemberDisplayName.Of(RosterNameById.GetValueOrDefault(userId, userId), userId);
    }

    protected string? OwnerId => AppState.OwnerUserId;

    protected bool IsSavedMessages => SavedMessages.Is(Statistics, OwnerId);

    /// <summary>The whole chat is one person, so an "All" series beside theirs would draw the same line twice.</summary>
    protected bool HasOneParticipant => !IsGroup && ComparisonColumns.HasOneParticipant(Statistics.UsersStatistics);

    protected ConversationSource ContextSource => GetOrCompute(nameof(ContextSource), () =>
        ConversationSource.Of(Statistics, GetUserColorMap(), OwnerId, withinPeriod: !ShownPeriod.IsAllTime, RosterNameById));

    protected ConversationTarget? ContextAt(string? messageId, string heading) =>
        ConversationTarget.AtRecord(Statistics.Messages, messageId, heading);

    protected ConversationTarget? ContextReadingFrom(string? messageId, string heading) =>
        ConversationTarget.ReadingRecord(Statistics.Messages, messageId, heading);

    protected static TableStatItem Stat(
        string name,
        Func<UserMessagesStatistics, string> valueFunc,
        string? tooltip = null,
        Func<UserMessagesStatistics, double?>? magnitude = null,
        bool isDuration = false) =>
        new(name, valueFunc, tooltip, magnitude, isDuration);

    protected static TableStatItem CountStat(string name, Func<UserMessagesStatistics, long> count, string? tooltip = null) =>
        TableStatItem.Count(name, count, tooltip);

    protected static TableStatItem DurationStat(string name, Func<UserMessagesStatistics, double?> seconds) =>
        TableStatItem.Duration(name, seconds);

    protected static TableStatItem MinutesStat(string name, Func<UserMessagesStatistics, double?> minutes, string? tooltip = null) =>
        Stat(name, stats => minutes(stats).FormatMinutesAsDuration(), tooltip, minutes, isDuration: true);

    /// <summary>Truncated to whole seconds, so a measured span never reads longer than it was.</summary>
    protected static string FormatDuration(TimeSpan span) => DurationFormat.FromSeconds((long)span.TotalSeconds);

    /// <summary>Rounded to the nearest second: for an average or a sum of fractional lengths.</summary>
    protected static string FormatRoundedDuration(TimeSpan span) => DurationFormat.FromSeconds(span.TotalSeconds);

    /// <summary>A setting's pause or silence, written as the sentences and Settings write it.</summary>
    protected static string FormatThreshold(TimeSpan threshold) => ThresholdFormat.Duration(threshold);

    protected string? OmittedMembersCaption(MemberMatrixModel matrix, Func<int, int, string> caption) =>
        UsersStatistics.Count > matrix.ColumnNames.Count ? caption(matrix.ColumnNames.Count, UsersStatistics.Count) : null;

    /// <summary>Capped at <see cref="TopK"/> members by total degree; the caller flags the omitted tail. A row's total
    /// counts all of its member's edges, those to the omitted members too.</summary>
    protected MemberMatrixModel BuildEdgeMatrix(IReadOnlyList<InteractionEdge> edges)
    {
        var counts = edges.ToDictionary(edge => (edge.FromUserId, edge.ToUserId), edge => edge.Count);

        var degree = new Dictionary<string, int>(StringComparer.Ordinal);
        var outgoing = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            degree[edge.FromUserId] = degree.GetValueOrDefault(edge.FromUserId) + edge.Count;
            degree[edge.ToUserId] = degree.GetValueOrDefault(edge.ToUserId) + edge.Count;
            outgoing[edge.FromUserId] = outgoing.GetValueOrDefault(edge.FromUserId) + edge.Count;
        }

        var members = degree
            .OrderByDescending(entry => entry.Value)
            .Take(TopK)
            .Select(entry => entry.Key)
            .ToList();

        return MemberMatrixModel.Of(
            members, ResolveUserName, (from, to) => counts.GetValueOrDefault((from, to)), from => outgoing.GetValueOrDefault(from));
    }
}
