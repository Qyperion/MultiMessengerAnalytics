using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

public sealed class MemberDynamicsStatistics
{
    /// <summary>Timeline only: roster join dates never redraw history.</summary>
    public IReadOnlyList<MembershipChangePoint> NetChangePoints { get; } = [];

    /// <summary>The people who joined after the group was created — its founders are no newcomers — and, of a slice, in
    /// its days.</summary>
    public IReadOnlyList<NewcomerResult> Newcomers { get; } = [];

    public NewcomerCounts NewcomerCounts { get; } = NewcomerCounts.None;

    /// <summary>Those the group's creation names, when the loaded history opens with it: there from the start.</summary>
    public IReadOnlySet<string> Founders { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Authors only; the UI adds never-posted members from the roster.</summary>
    public IReadOnlyList<MemberRecency> ActivityRecency { get; } = [];

    /// <summary>The statistics day quiet days count to; null when no participant wrote.</summary>
    public DateTime? LastMessageDay { get; }

    /// <summary>Inside the pipeline the internal overload reuses the dialog's reply graph.</summary>
    /// <param name="window">A slice's covered days. The roster is the chat's current one, so a join date it gives outside
    /// them makes no newcomer of the slice.</param>
    public MemberDynamicsStatistics(
        IReadOnlyList<Message> orderedMessages, IReadOnlyCollection<User> users,
        IReadOnlyList<UserMessagesStatistics> usersStatistics, MembershipStatistics? membership, DayBoundary dayBoundary,
        IReadOnlyCollection<ChatMember>? roster = null, TimePeriod? window = null)
        : this(new ReplyGraph(orderedMessages), users, usersStatistics, membership, dayBoundary, roster, window)
    {
    }

    /// <param name="replies">Over the chronological messages.</param>
    internal MemberDynamicsStatistics(
        ReplyGraph replies, IReadOnlyCollection<User> users,
        IReadOnlyList<UserMessagesStatistics> usersStatistics, MembershipStatistics? membership, DayBoundary dayBoundary,
        IReadOnlyCollection<ChatMember>? roster, TimePeriod? window)
    {
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(usersStatistics);

        var orderedMessages = replies.Messages;
        roster ??= [];
        var events = membership?.Events ?? [];

        // A member the roster lists is a newcomer even before their first message.
        var knownIds = users.ToAttributableUserIdSet()
            .Union(roster.Select(member => member.UserId).Where(id => !string.IsNullOrEmpty(id)), StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        NetChangePoints = BuildChangePoints(events, dayBoundary);
        Founders = FoundersOf(orderedMessages);
        // The history runs before a slice, so a join in the slice's days is never older than the history.
        DateTime? historyStart = window is null && orderedMessages.Count > 0 ? orderedMessages[0].Date : null;
        Newcomers = BuildNewcomers(events, replies, knownIds, Founders, RosterJoinsWithin(roster, window, dayBoundary), historyStart);
        NewcomerCounts = CountPeople(Newcomers);
        LastMessageDay = LastMessageDayOf(usersStatistics);
        ActivityRecency = LastMessageDay is { } lastMessageDay ? BuildRecency(lastMessageDay, usersStatistics) : [];
    }

    private static IReadOnlyList<MembershipChangePoint> BuildChangePoints(
        IReadOnlyList<MembershipEvent> events, DayBoundary dayBoundary)
    {
        var byDay = events
            .Where(membershipEvent => membershipEvent.Type is MembershipEventType.Joined or MembershipEventType.Left)
            .GroupBy(membershipEvent => dayBoundary.DayOf(membershipEvent.Date))
            .OrderBy(group => group.Key);

        var points = new List<MembershipChangePoint>();
        int cumulative = 0;
        foreach (var day in byDay)
        {
            cumulative += NetOf(day);
            points.Add(new MembershipChangePoint(day.Key, cumulative));
        }

        return points;
    }

    // A member counts once per day, by end state against start state; the day's events are already chronological.
    private static int NetOf(IEnumerable<MembershipEvent> dayEvents) =>
        dayEvents
            .SelectMany(membershipEvent => WhoActed(membershipEvent).Select(id => (Id: id, membershipEvent.Type)))
            .GroupBy(move => move.Id, StringComparer.Ordinal)
            .Sum(moves => (moves.Last().Type == MembershipEventType.Joined ? 1 : 0)
                          - (moves.First().Type == MembershipEventType.Left ? 1 : 0));

    // A self join/leave carries an empty affected list and names the person only in the actor field.
    private static IEnumerable<string> WhoActed(MembershipEvent membershipEvent) =>
        membershipEvent.AffectedUserIds.Count > 0
            ? membershipEvent.AffectedUserIds.Where(id => !string.IsNullOrEmpty(id))
            : string.IsNullOrEmpty(membershipEvent.ActorUserId) ? [] : [membershipEvent.ActorUserId];

    private static IEnumerable<RosterJoin> RosterJoinsWithin(
        IReadOnlyCollection<ChatMember> roster, TimePeriod? window, DayBoundary dayBoundary) =>
        roster
            .Select(member => member.JoinedDate is { } joined ? new RosterJoin(member.UserId, joined) : null)
            .OfType<RosterJoin>()
            .Where(rosterJoin => window is not { } covered
                || (dayBoundary.DayOf(rosterJoin.JoinedDate) is var day && day >= covered.StartOfPeriod && day <= covered.EndOfPeriod));

    // A group's creation is a join of its first members that names its creator among them, and it opens the group's
    // history. A join by link names its actor alone, and an addition never names the one who adds.
    private static HashSet<string> FoundersOf(IReadOnlyList<Message> orderedMessages)
    {
        if (orderedMessages.Count == 0
            || orderedMessages[0].ServiceAction is not { Type: MembershipEventType.Joined } creation
            || creation.ActorUserId is not { Length: > 0 } creator
            || creation.AffectedUserIds.Count < 2
            || !creation.AffectedUserIds.Contains(creator, StringComparer.Ordinal))
            return new HashSet<string>(StringComparer.Ordinal);

        return creation.AffectedUserIds.Where(id => !string.IsNullOrEmpty(id)).ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlyList<NewcomerResult> BuildNewcomers(
        IReadOnlyList<MembershipEvent> events, ReplyGraph replies, IReadOnlySet<string> knownIds,
        IReadOnlySet<string> founders, IEnumerable<RosterJoin> datedRosterJoins, DateTime? historyStart)
    {
        var joins = events.Where(membershipEvent => membershipEvent.Type == MembershipEventType.Joined).ToList();

        // Roster join dates only fill in joins older than the loaded history; timeline rows keep precedence.
        var timelineJoinIds = joins
            .SelectMany(WhoActed)
            .ToHashSet(StringComparer.Ordinal);
        var rosterJoins = datedRosterJoins
            .Where(rosterJoin => !string.IsNullOrEmpty(rosterJoin.UserId)
                && knownIds.Contains(rosterJoin.UserId)
                && !founders.Contains(rosterJoin.UserId)
                && !timelineJoinIds.Contains(rosterJoin.UserId))
            .DistinctBy(rosterJoin => rosterJoin.UserId)
            .ToList();

        if (joins.Count == 0 && rosterJoins.Count == 0)
            return [];

        var byAuthor = replies.Messages
            .Where(message => message.IsAuthored)
            .GroupBy(message => message.FromId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var repliedMessages = RepliedMessages(replies, knownIds);

        var rows = new List<NewcomerResult>();
        foreach (var join in joins)
            foreach (var id in WhoActed(join).Where(id => knownIds.Contains(id) && !founders.Contains(id)))
                rows.Add(BuildNewcomer(id, join.Date, historyStart, byAuthor.GetValueOrDefault(id) ?? [], repliedMessages));

        foreach (var rosterJoin in rosterJoins)
            rows.Add(BuildNewcomer(
                rosterJoin.UserId, rosterJoin.JoinedDate, historyStart, byAuthor.GetValueOrDefault(rosterJoin.UserId) ?? [], repliedMessages));

        return rows
            .OrderBy(row => row.JoinDate)
            .ThenBy(row => row.UserId, StringComparer.Ordinal)
            .ToList();
    }

    // The rows come in join order, so a person's first row is their earliest join.
    private static NewcomerCounts CountPeople(IReadOnlyList<NewcomerResult> newcomers)
    {
        var firstJoins = newcomers
            .Where(newcomer => !newcomer.JoinedBeforeHistory)
            .DistinctBy(newcomer => newcomer.UserId, StringComparer.Ordinal)
            .ToList();
        var counted = firstJoins.Select(newcomer => newcomer.UserId).ToHashSet(StringComparer.Ordinal);

        return new NewcomerCounts(
            People: firstJoins.Count,
            Posted: firstJoins.Count(newcomer => newcomer.FirstMessageDate is not null),
            GotReply: firstJoins.Count(newcomer => newcomer.FirstMessageGotReply == true),
            JoinedBeforeHistory: newcomers
                .Where(newcomer => newcomer.JoinedBeforeHistory && !counted.Contains(newcomer.UserId))
                .Select(newcomer => newcomer.UserId)
                .Distinct(StringComparer.Ordinal)
                .Count());
    }

    private sealed record RosterJoin(string UserId, DateTime JoinedDate);

    // Messages repeat ids, so a message is told by reference: the earliest of an id is the one its replies answer.
    private static HashSet<Message> RepliedMessages(ReplyGraph replies, IReadOnlySet<string> participantIds)
    {
        var replied = new HashSet<Message>(ReferenceEqualityComparer.Instance);
        foreach (var message in replies.Messages)
        {
            if (replies.TryGetRepliedMessage(message, participantIds, out var original))
                replied.Add(original);
        }

        return replied;
    }

    private static NewcomerResult BuildNewcomer(
        string id, DateTime joinDate, DateTime? historyStart, IReadOnlyList<Message> ownMessages, IReadOnlySet<Message> repliedMessages)
    {
        var firstAfter = ownMessages.FirstOrDefault(message => message.Date >= joinDate);
        if (joinDate < historyStart)
            return new NewcomerResult(id, joinDate, JoinedBeforeHistory: true, firstAfter?.Date, null, null, null);

        var windowEnd = joinDate.AddDays(StatisticsConstants.MemberDynamics.NewcomerWindowDays);
        int inWindow = ownMessages.Count(message => message.Date >= joinDate && message.Date <= windowEnd);

        bool gotReply = firstAfter is not null && repliedMessages.Contains(firstAfter);

        return new NewcomerResult(
            UserId: id,
            JoinDate: joinDate,
            JoinedBeforeHistory: false,
            FirstMessageDate: firstAfter?.Date,
            TimeToFirstMessage: firstAfter is null ? null : firstAfter.Date - joinDate,
            FirstMessageGotReply: gotReply,
            MessagesInFirstDays: inWindow);
    }

    // Not the day of the last line: a member leaving a group long silent is no message of it.
    private static DateTime? LastMessageDayOf(IReadOnlyList<UserMessagesStatistics> usersStatistics) =>
        usersStatistics.Participants().Max(stats => (DateTime?)stats.DateStatistics.LastMessageDay);

    private static IReadOnlyList<MemberRecency> BuildRecency(
        DateTime lastMessageDay, IReadOnlyList<UserMessagesStatistics> usersStatistics) =>
        usersStatistics
            .Participants()
            .Select(stats =>
            {
                int daysQuiet = (lastMessageDay - stats.DateStatistics.LastMessageDay).Days;
                return new MemberRecency(
                    stats.MemberId, stats.DateStatistics.LastMessageDate, daysQuiet, RecencyClassifier.Classify(daysQuiet));
            })
            .OrderByDescending(recency => recency.LastMessageDate)
            .ThenBy(recency => recency.UserId, StringComparer.Ordinal)
            .ToList();
}
