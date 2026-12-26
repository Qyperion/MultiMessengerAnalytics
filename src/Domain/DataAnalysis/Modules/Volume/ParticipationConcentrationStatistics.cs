using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

public sealed class ParticipationConcentrationStatistics
{
    /// <summary>0..1, 0 = equal shares; also 0 for fewer than two members or an all-silent roster.</summary>
    public double Gini { get; }

    public ParticipationConcentrationStatistics(IReadOnlyList<UserMessagesStatistics> usersStatistics)
    {
        ArgumentNullException.ThrowIfNull(usersStatistics);

        var counts = usersStatistics
            .Participants()
            .OrderBy(stats => stats.CountStatistics.MessagesCount)
            .ThenBy(stats => stats.MemberId, StringComparer.Ordinal)
            .Select(stats => (long)stats.CountStatistics.MessagesCount)
            .ToList();

        Gini = GiniCoefficient.OfAscendingCounts(counts);
    }
}
