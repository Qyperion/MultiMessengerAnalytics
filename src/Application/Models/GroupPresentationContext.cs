using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Collections.ObjectModel;
using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record RankedMember(int Rank, string Name, int Messages, double Share, UserMessagesStatistics Statistics);

public sealed record GroupSeriesSelection<TSeries>(TSeries Series, string Color);

/// <param name="userColorMap">The hosting page's map for this same analysis, returned as is.</param>
public sealed class GroupPresentationContext(
    DialogAnalysisResult statistics, IReadOnlyDictionary<string, string>? userColorMap = null)
{
    /// <summary>Tuned so a group chart stays legible without going monochrome past two members.</summary>
    public const int DefaultTopK = 10;

    /// <summary>Past five, overlapping whole-day curves tangle into one band.</summary>
    public const int OverlayTopK = 5;

    private readonly MemoCache _memo = new();

    public DialogAnalysisResult Statistics { get; } = statistics;

    private TValue GetOrCompute<TValue>(string key, Func<TValue> valueFactory)
        where TValue : notnull =>
        _memo.GetOrCompute(key, valueFactory);

    public UserMessagesStatistics AllUsersStatistics => Statistics.WholeDialogStatistics;

    public IReadOnlyList<UserMessagesStatistics> UsersStatistics => Statistics.ParticipantsStatistics;

    private IReadOnlyDictionary<string, UserMessagesStatistics> UserStatisticsById =>
        GetOrCompute(nameof(UserStatisticsById), () =>
        {
            // A duplicate id throws here, at build, rather than at the matching query.
            var byId = new Dictionary<string, UserMessagesStatistics>(StringComparer.Ordinal);
            foreach (var stats in Statistics.UsersStatistics)
                if (stats.User is { } account)
                    byId.Add(account.Id, stats);
            return (IReadOnlyDictionary<string, UserMessagesStatistics>)byId;
        });

    /// <summary>A null id selects the whole-dialog aggregate scope.</summary>
    public UserMessagesStatistics GetUserStatistics(string? userId)
    {
        if (userId is null)
            return AllUsersStatistics;

        return UserStatisticsById.TryGetValue(userId, out var stats)
            ? stats
            : throw new InvalidOperationException($"No user statistics found for user id '{userId}'.");
    }

    /// <summary><see cref="RankedMember.Share"/> is 0..1, and the shares sum to 1.</summary>
    public IReadOnlyList<TRow> RankedMembers<TRow>(string cacheKey, Func<RankedMember, TRow> selector) =>
        GetOrCompute(cacheKey, () => (IReadOnlyList<TRow>)UsersStatistics
            .OrderByDescending(user => user.CountStatistics.MessagesCount)
            .Select((user, index) => selector(new RankedMember(
                Rank: index + 1,
                Name: ResolveMemberName(user),
                Messages: user.CountStatistics.MessagesCount,
                Share: Statistics.MessageShareOf(user),
                Statistics: user)))
            .ToList());

    public static string ResolveMemberName(UserMessagesStatistics user) =>
        user.User is { } member ? MemberDisplayName.Of(member) : Placeholder.Missing;

    /// <summary>Only for entries of <see cref="UsersStatistics"/>, which drop the null-User aggregate scope.</summary>
    public static string ResolveMemberId(UserMessagesStatistics user) => user.MemberId;

    /// <summary>Members with a non-positive metric are dropped: they don't belong on a magnitude breakdown.</summary>
    public GroupBreakdown BuildBreakdown(
        string cacheKey,
        Func<UserMessagesStatistics, double> rankMetric,
        IReadOnlyList<BreakdownColumn> columns,
        int topK = DefaultTopK) =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{cacheKey}:{topK}"), () =>
        {
            var ranked = UsersStatistics
                .Select(user => (User: user, Metric: rankMetric(user)))
                .Where(entry => entry.Metric > 0)
                .OrderByDescending(entry => entry.Metric)
                .ToList();

            var breakdown = FoldTopK(
                ranked,
                columns.Select(column => column.Title).ToList(),
                topK,
                rowFactory: (entry, rank) => new GroupBreakdownRow(
                    Rank: rank,
                    Name: ResolveMemberName(entry.User),
                    BarValue: entry.Metric,
                    Cells: columns.Select(column => column.Format([entry.User])).ToList(),
                    IsOthers: false,
                    UserId: ResolveMemberId(entry.User))
                {
                    SortValues = columns.Select(column => column.SortValue?.Invoke(entry.User)).ToList(),
                },
                othersCells: tail => columns.Select(column => column.Format(tail.Select(entry => entry.User).ToList())).ToList());

            return breakdown with
            {
                ColumnHints = [.. columns.Select(column => column.Hint)],
                BlankColumns = Enumerable.Range(0, columns.Count)
                    .Where(index => ranked.Count > 0 && ranked.All(entry => columns[index].IsBlankFor(entry.User)))
                    .ToHashSet(),
            };
        });

    /// <summary><paramref name="rankedItems"/> must be ordered best-first, and <paramref name="rowFactory"/> must set
    /// <c>BarValue</c> to the ranking metric: the "Others" bar sums the tail's.</summary>
    public static GroupBreakdown FoldTopK<TItem>(
        IReadOnlyList<TItem> rankedItems,
        IReadOnlyList<string> columnTitles,
        int topK,
        Func<TItem, int, GroupBreakdownRow> rowFactory,
        Func<IReadOnlyList<TItem>, IReadOnlyList<string>> othersCells)
    {
        var (top, tail) = SplitTopK(rankedItems, topK);
        var rows = new List<GroupBreakdownRow>(top.Count + 1);
        for (int i = 0; i < top.Count; i++)
            rows.Add(rowFactory(top[i], i + 1));

        var tailRows = new List<GroupBreakdownRow>(tail.Count);
        for (int i = 0; i < tail.Count; i++)
            tailRows.Add(rowFactory(tail[i], top.Count + 1 + i));

        if (tail.Count > 0)
        {
            rows.Add(new GroupBreakdownRow(
                Rank: top.Count + 1,
                Name: OthersLabel(tail.Count),
                BarValue: tailRows.Sum(row => row.BarValue),
                Cells: othersCells(tail),
                IsOthers: true)
            {
                SortValues = new double?[columnTitles.Count],
            });
        }

        return new GroupBreakdown(columnTitles, rows) { TailRows = tailRows };
    }

    /// <summary>A tail of one would only hide a name behind "Others (1)", so that item is shown on its own.</summary>
    public static bool FoldsTail(int rankedCount, int topK) => rankedCount > topK + 1;

    /// <summary>Whether <see cref="BuildBreakdown"/> over this metric folds an "Others" row.</summary>
    public bool FoldsMembers(Func<UserMessagesStatistics, double> rankMetric, int topK = DefaultTopK) =>
        FoldsTail(UsersStatistics.Count(user => rankMetric(user) > 0), topK);

    /// <summary>The tail is empty unless it folds (<see cref="FoldsTail"/>).</summary>
    public static (IReadOnlyList<TItem> Top, IReadOnlyList<TItem> Tail) SplitTopK<TItem>(IReadOnlyList<TItem> rankedItems, int topK)
    {
        int shown = FoldsTail(rankedItems.Count, topK) ? topK : rankedItems.Count;
        return (rankedItems.Take(shown).ToList(), rankedItems.Skip(shown).ToList());
    }

    public static string OthersLabel(int count) => $"Others ({count})";

    private IReadOnlyList<UserMessagesStatistics> MembersByMessages => GetOrCompute(nameof(MembersByMessages), () =>
        (IReadOnlyList<UserMessagesStatistics>)UsersStatistics.OrderByDescending(user => user.CountStatistics.MessagesCount).ToList());

    /// <summary>For a chart that leaves the rest out; one that folds it into "Others" draws <see cref="SeriesMembers"/>.</summary>
    public IReadOnlyList<UserMessagesStatistics> TopMembersByMessages(int topK = DefaultTopK) =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(TopMembersByMessages)}:{topK}"), () =>
            (IReadOnlyList<UserMessagesStatistics>)MembersByMessages.Take(topK).ToList());

    /// <summary>The members drawn on their own beside the "Others" of <see cref="TailUserIds"/>, busiest first.</summary>
    public IReadOnlyList<UserMessagesStatistics> SeriesMembers(int topK = DefaultTopK) =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(SeriesMembers)}:{topK}"), () => SplitTopK(MembersByMessages, topK).Top);

    public IReadOnlyList<string> TailUserIds(int topK = DefaultTopK) =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(TailUserIds)}:{topK}"), () =>
            (IReadOnlyList<string>)SplitTopK(MembersByMessages, topK).Tail.Select(ResolveMemberId).ToList());

    /// <summary>Aggregate first, then the top-K members; the tail is dropped, as the aggregate holds it.</summary>
    public IReadOnlyList<GroupSeriesSelection<TSeries>> SelectGroupSeries<TSeries>(
        IReadOnlyList<TSeries> series, Func<TSeries, string?> userIdOf, int topK = DefaultTopK)
    {
        var rankById = TopMembersByMessages(topK)
            .Select((member, rank) => (Id: ResolveMemberId(member), Rank: rank))
            .Where(entry => !string.IsNullOrEmpty(entry.Id))
            .ToDictionary(entry => entry.Id, entry => entry.Rank, StringComparer.Ordinal);

        var aggregates = new List<GroupSeriesSelection<TSeries>>();
        var members = new List<(int Rank, string UserId, TSeries Series)>();
        foreach (var item in series)
        {
            var userId = userIdOf(item);
            if (string.IsNullOrEmpty(userId))
                aggregates.Add(new GroupSeriesSelection<TSeries>(item, UserColorsPalette.Aggregate));
            else if (rankById.TryGetValue(userId, out var rank))
                members.Add((rank, userId, item));
        }

        var ranked = members.OrderBy(member => member.Rank).ToList();
        var colors = UserColorsPalette.ShownMemberColors(UserColorMap, [.. ranked.Select(member => (string?)member.UserId)]);
        return [.. aggregates, .. ranked.Select((member, index) => new GroupSeriesSelection<TSeries>(member.Series, colors[index]))];
    }

    /// <summary>For a row that carries no id: a name-less participant's <c>FullName</c> is its id.</summary>
    public string DisplayNameOf(string fullName) =>
        UserStatisticsById.ContainsKey(fullName) ? MemberDisplayName.Of(fullName, fullName) : fullName;

    public string ResolveUserName(string? userId)
    {
        if (string.IsNullOrEmpty(userId))
            return Placeholder.Missing;

        var user = Statistics.Users.FirstOrDefault(u => u.Id == userId);
        return user is not null ? MemberDisplayName.Of(user) : userId;
    }

    public IReadOnlyDictionary<string, string> UserColorMap =>
        userColorMap ?? GetOrCompute(nameof(UserColorMap), () => UserColorMapKeeping(ReadOnlyDictionary<string, string>.Empty));

    /// <summary>Switching periods recolors no one; a member the history grays out takes a free vivid color. Who wrote
    /// nothing in the period, yet stands in a card of earlier years or of service lines, keeps the history's color unless
    /// it was lent so.</summary>
    public IReadOnlyDictionary<string, string> UserColorMapKeeping(IReadOnlyDictionary<string, string> historyColorMap)
    {
        var ordered = OrderedForColors();
        var heldColors = ordered
            .Select(user => historyColorMap.GetValueOrDefault(ResolveMemberId(user)))
            .Where(color => color is not null && color != UserColorsPalette.Others)
            .ToHashSet(StringComparer.Ordinal);
        var freeColors = new Queue<string>(Enumerable.Range(0, UserColorsPalette.TopColorCount)
            .Select(UserColorsPalette.ColorAt)
            .Where(color => !heldColors.Contains(color)));

        var map = new Dictionary<string, string>();
        for (int i = 0; i < ordered.Count; i++)
        {
            var userId = ResolveMemberId(ordered[i]);
            if (string.IsNullOrEmpty(userId))
                continue;

            if (historyColorMap.TryGetValue(userId, out var color) && color != UserColorsPalette.Others)
                map[userId] = color;
            else
                map[userId] = i < UserColorsPalette.TopColorCount && freeColors.TryDequeue(out var free)
                    ? free
                    : UserColorsPalette.Others;
        }

        var worn = map.Values.Append(UserColorsPalette.Others).ToHashSet(StringComparer.Ordinal);
        foreach (var (absentId, color) in historyColorMap.Where(entry => !map.ContainsKey(entry.Key) && !worn.Contains(entry.Value)).ToList())
            map[absentId] = color;
        return map;
    }

    // A private dialog honors the domain order (owner first); a group ranks busiest-first.
    private IReadOnlyList<UserMessagesStatistics> OrderedForColors()
    {
        var realUsers = UsersStatistics;
        return realUsers.Count <= 2
            ? realUsers
            : realUsers.OrderByDescending(user => user.CountStatistics.MessagesCount).ToList();
    }
}
