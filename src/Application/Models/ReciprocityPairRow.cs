using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record ReciprocityPairRow(
    string UserAId, string NameA, string UserBId, string NameB, int AtoB, int BtoA, int Total, double Reciprocity,
    bool IsMutual)
{
    public static IReadOnlyList<ReciprocityPairRow> TopOf(IReadOnlyList<PairLink> pairs, Func<string, string> nameOf) =>
    [
        .. pairs.Take(StatisticsDisplayConstants.Interactions.TopPairRows).Select(pair => new ReciprocityPairRow(
            pair.UserAId, nameOf(pair.UserAId),
            pair.UserBId, nameOf(pair.UserBId),
            pair.AtoB, pair.BtoA, pair.Total, pair.Balance,
            pair.Balance >= StatisticsDisplayConstants.Interactions.MutualBalanceThreshold)),
    ];
}
