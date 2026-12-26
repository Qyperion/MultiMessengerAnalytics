using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class MembersTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    [CascadingParameter(Name = CascadeNames.HighlightedMemberId)]
    public string? HighlightedMemberId { get; set; }

    public enum RosterView
    {
        Lifelines,
        Strips,
        Table,
    }

    protected RosterView ActiveMembersView
    {
        get => CardView(RosterView.Lifelines);
        set => KeepCardView(value);
    }

    protected string ActiveMembersNote => ActiveMembersView switch
    {
        RosterView.Lifelines => LifelinesNote,
        RosterView.Strips => StripsNote,
        _ => TableNote,
    };

    private string StripsNote =>
        $"A row per member who posted{(ShownPeriod.IsAllTime ? string.Empty : $" {ShownPeriod.InPeriod}")}, the earliest comer on "
        + $"top, and a cell per {StripPeriodNoun}: the darker the cell, the more messages they wrote in it; a blank one is a "
        + $"{StripPeriodNoun} without a message. The color steps are shared by all rows and listed under the chart."
        + SilentMembersClause;

    /// <summary>Without a member list no one is known to have stayed silent.</summary>
    protected bool TellsRoster => Tells(SourceData.Roster);

    protected string? LeftOutNote =>
        MissingNote(SourceData.Roster | SourceData.RosterJoins | SourceData.ReplyLinks | SourceData.MemberEvents);

    protected bool TellsMemberEvents => Tells(SourceData.MemberEvents);

    private string SilentMembersClause => SilentMemberCount > 0
        ? $" Members who {(ShownPeriod.IsAllTime ? "never posted" : $"posted nothing {ShownPeriod.InPeriod}")} are listed below as silent members."
        : string.Empty;

    /// <summary>The strips' note explains cells, and there are none to explain over too short a stretch.</summary>
    protected bool ShowsActiveMembersNote => ActiveMembersView != RosterView.Strips || ActivityStrips.HasEnoughPeriods;

    private string StripPeriodNoun => ActivityStrips.Grouping == ActivityChartGrouping.Quarter ? "quarter" : "month";

    protected const string TooFewPeriodsForStripsText =
        "The strips compare a member's periods, and there are fewer than three here. Lifelines and Table show this stretch.";

    private string TableNote =>
        $"Members who posted{(ShownPeriod.IsAllTime ? string.Empty : $" {ShownPeriod.InPeriod}")}, "
        + "ranked by message count." + SilentMembersClause;

    private string LifelinesNote =>
        $"A bar per member who posted{(ShownPeriod.IsAllTime ? string.Empty : $" {ShownPeriod.InPeriod}")}, from their first message "
        + "to their last, the earliest comer on top. The darker the bar, the more of the days between they wrote on."
        + SilentMembersClause;

    /// <summary>A member past the palette is drawn neutral, like everywhere a group has more members than colors.</summary>
    protected MemberLifelines Lifelines => GetOrCompute(nameof(Lifelines), () => MemberLifelines.Of(
        Members.Select(member => new MemberLifelineSource(
            member.Name, member.FirstActive, member.LastActive, member.ActiveDays, member.Messages, ColorOfMember(member.UserId)))));

    protected TimelineRows LifelineRows => GetOrCompute(nameof(LifelineRows), () => TimelineRows.Of(Lifelines));

    protected ActivityStrips ActivityStrips => GetOrCompute(nameof(ActivityStrips), BuildActivityStrips);

    private ActivityStrips BuildActivityStrips()
    {
        var grouping = ActivityStrips.GroupingFor(MessagesOverTime(ActivityChartGrouping.Month).FirstOrDefault()?.Points.Count ?? 0);
        var seriesByMemberId = new Dictionary<string, ActivitySeries>(StringComparer.Ordinal);
        foreach (var series in MessagesOverTime(grouping))
        {
            if (series.UserId is { } memberId)
                seriesByMemberId[memberId] = series;
        }

        var periodStarts = seriesByMemberId.Values.FirstOrDefault()?.Points.Select(point => point.PeriodStart).ToList() ?? [];

        return ActivityStrips.Of(
            grouping,
            periodStarts,
            Members
                .Where(member => seriesByMemberId.ContainsKey(member.UserId))
                .Select(member => new ActivityStripSource(
                    member.Name, member.FirstActive, [.. seriesByMemberId[member.UserId].Points.Select(point => (int)point.Value)])));
    }

    protected string NoSilentMembersText => $"Everyone in the roster has posted {ShownPeriod.InPeriodOr("in the loaded history")}.";

    protected string SilentMembersNote => ShownPeriod.IsAllTime
        ? "In the roster but never posted in the loaded history."
        : $"In the roster but posted nothing {ShownPeriod.InPeriod}.";

    public sealed record MemberRow(
        int Rank, string UserId, string Name, ChatMemberRank MemberRank, bool IsBot, DateTime? Joined, int Messages,
        double Share, DateTime FirstActive, DateTime LastActive, int ActiveDays);

    public sealed record SilentMemberRow(
        string Id, string Name, string? Username, ChatMemberRank MemberRank, bool IsBot, DateTime? Joined);

    /// <param name="MemberIds">Whom the event is about and who did it.</param>
    public sealed record MembershipEventRow(int Sequence, DateTime Date, string Description, IReadOnlyList<string> MemberIds);

    protected IReadOnlyList<MemberRow> Members => RankedMembers(nameof(Members), member => new MemberRow(
        Rank: member.Rank,
        UserId: ResolveMemberId(member.Statistics),
        Name: member.Name,
        MemberRank: MetadataOf(ResolveMemberId(member.Statistics))?.Rank ?? ChatMemberRank.Member,
        IsBot: member.Statistics.User?.IsBot == true,
        Joined: JoinedDayOf(ResolveMemberId(member.Statistics)),
        Messages: member.Messages,
        Share: member.Share,
        FirstActive: member.Statistics.DateStatistics.FirstMessageDay,
        LastActive: member.Statistics.DateStatistics.LastMessageDay,
        ActiveDays: member.Statistics.DateStatistics.DaysWithMessages));

    protected int MemberCount => Members.Count;

    protected bool HasRoster => RosterUsers.Count > 0;

    // Join dates already sit in the display zone (domain roster).
    private IReadOnlyDictionary<string, ChatMember> RosterMetadata => GetOrCompute(nameof(RosterMetadata), () =>
        (IReadOnlyDictionary<string, ChatMember>)Statistics.Roster.ToDictionary(member => member.UserId, StringComparer.Ordinal));

    private ChatMember? MetadataOf(string? userId) =>
        userId is { Length: > 0 } && RosterMetadata.TryGetValue(userId, out var member) ? member : null;

    private DateTime? JoinedDayOf(string? userId) => MetadataOf(userId)?.JoinedDate is { } joined ? DayOf(joined) : null;

    // A member list without join dates may still date the joins its history shows; those alone are no join dates.
    protected bool HasJoinDates => GetOrCompute(nameof(HasJoinDates), () =>
        Tells(SourceData.RosterJoins) && RosterMetadata.Values.Any(member => member.JoinedDate is not null));

    protected IReadOnlyList<SilentMemberRow> SilentMembers => GetOrCompute(nameof(SilentMembers), () =>
        (IReadOnlyList<SilentMemberRow>)SilentRosterMembers
            .Select(member => new SilentMemberRow(
                Id: member.Id.Id,
                Name: MemberDisplayName.Of(RosterNameById[member.Id.Id], member.Id.Id),
                Username: member.UserName,
                MemberRank: MetadataOf(member.Id.Id)?.Rank ?? ChatMemberRank.Member,
                IsBot: member.IsBot,
                Joined: JoinedDayOf(member.Id.Id)))
            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList());

    protected int SilentMemberCount => SilentMembers.Count;

    // Without the roster nobody is known to be silent, so the card names no count it cannot know.
    protected string SilentMembersTitle =>
        HasRoster ? $"Silent members ({NumberFormat.Integer(SilentMemberCount)})" : "Silent members";

    protected bool EveryoneHasPosted => HasRoster && SilentMemberCount == 0;

    /// <summary>The latest first, as the table shows only its first rows until it is opened whole.</summary>
    protected IReadOnlyList<MembershipEventRow> MembershipEvents => GetOrCompute(nameof(MembershipEvents), () =>
    {
        var names = RosterNameById.ToDictionary(entry => entry.Key, entry => MemberDisplayName.Of(entry.Value, entry.Key));
        return (IReadOnlyList<MembershipEventRow>)(Statistics.Membership?.Events ?? [])
            .Reverse()
            .Select((membershipEvent, index) => new MembershipEventRow(
                index + 1,
                membershipEvent.Date,
                MembershipEventText.Describe(membershipEvent, names),
                [.. membershipEvent.AffectedUserIds.Append(membershipEvent.ActorUserId).OfType<string>()]))
            .ToList();
    });

    public sealed record RoleBadge(string Label, TagColor Color, string Tooltip);

    public sealed record MemberRoleRow(string UserId, string Name, IReadOnlyList<RoleBadge> Badges);

    protected const string RolesCaption =
        "Light heuristic badges from each member's participation pattern — a member wears at most two, and members who " +
        "fit none are omitted. A rule of thumb, not a verdict.";

    protected bool HasRoles => RoleRows.Count > 0;

    protected IReadOnlyList<MemberRoleRow> RoleRows => GetOrCompute(nameof(RoleRows), () =>
    {
        var rolesById = Statistics.MemberRoles.RolesByUserId;
        return (IReadOnlyList<MemberRoleRow>)RankedMembers(nameof(RoleRows), member => member)
            .Select(member => (Member: member, Badges: rolesById.GetValueOrDefault(ResolveMemberId(member.Statistics)) ?? []))
            .Where(entry => entry.Badges.Count > 0)
            .Select(entry => new MemberRoleRow(
                ResolveMemberId(entry.Member.Statistics),
                entry.Member.Name,
                entry.Badges.Select(Describe).ToList()))
            .ToList();
    });

    private static RoleBadge Describe(MemberRole role) => role switch
    {
        MemberRole.Starter => new("Starter", TagColor.GeekBlue,
            "Opens conversations far more often than they talk — a disproportionate share of the initiatives."),
        MemberRole.Responder => new("Responder", TagColor.Green,
            "Answers others much more than they are answered — replies sent well above replies received."),
        MemberRole.Broadcaster => new("Broadcaster", TagColor.Orange,
            "Talks in long uninterrupted runs that draw little reply engagement per message."),
        MemberRole.Connector => new("Connector", TagColor.Purple,
            "Bridges otherwise-separate parts of the group — high betweenness in the reply graph."),
        _ => new("Companion", TagColor.Cyan,
            "Around for most conversations yet says little — high session attendance, modest message share."),
    };
}
