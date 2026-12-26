using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class ReciprocityStatistics
{
    /// <summary>0..1, 1 = perfectly even; for two users <c>1 − |shareA − shareB|</c>.</summary>
    public double OverallBalanceScore { get; }

    public IReadOnlyDictionary<string, double> OverallSharePercentByUserId { get; } = new Dictionary<string, double>();
    public IReadOnlyList<YearlyShare> YearlyShares { get; } = [];

    public ReciprocityStatistics(IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(users);

        var userIds = users.ToAttributableUserIds();

        if (messages.IsEmpty() || userIds.Count == 0)
            return;

        var userIdSet = userIds.ToHashSet(StringComparer.Ordinal);
        var attributable = messages
            .Where(m => m.IsAuthored && userIdSet.Contains(m.FromId))
            .ToList();

        if (attributable.Count == 0)
            return;

        OverallSharePercentByUserId = BuildShare(attributable, userIds);
        OverallBalanceScore = BalanceScore.FromSharePercentages(OverallSharePercentByUserId.Values, userIds.Count);

        YearlyShares = attributable
            .GroupBy(m => m.Date.Year)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var shares = BuildShare(g.ToList(), userIds);
                return new YearlyShare
                {
                    Year = g.Key,
                    TotalMessages = g.Count(),
                    SharePercentByUserId = shares,
                    BalanceScore = BalanceScore.FromSharePercentages(shares.Values, userIds.Count),
                };
            })
            .ToList();
    }

    /// <summary>Null unless two of the years with enough messages differ in balance.</summary>
    public static (YearlyShare MostEven, YearlyShare LeastEven)? EvennessRange(IEnumerable<YearlyShare> years)
    {
        var comparedYears = years
            .Where(year => year.TotalMessages >= StatisticsConstants.Reciprocity.MinMessagesPerComparedYear)
            .ToList();

        return comparedYears.MaxBy(year => year.BalanceScore) is { } mostEven
            && comparedYears.MinBy(year => year.BalanceScore) is { } leastEven
            && mostEven.BalanceScore > leastEven.BalanceScore
            ? (mostEven, leastEven)
            : null;
    }

    private static IReadOnlyDictionary<string, double> BuildShare(
        IReadOnlyCollection<Message> messages, IReadOnlyList<string> userIds)
    {
        int total = messages.Count;
        var counts = userIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);

        foreach (var message in messages)
            counts.IncrementIfPresent(message.FromId);

        return PercentageShares.ByUserId(userIds, counts, total);
    }
}
