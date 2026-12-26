using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class InitiativeStatistics
{
    public TimeSpan GapThreshold { get; }
    public int TotalInitiatives { get; }
    public IReadOnlyList<InitiativeUserResult> UsersResults { get; }

    internal InitiativeStatistics(
        IReadOnlyList<InitiativeEvent> events,
        IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(users);

        GapThreshold = configuration.InitiativeGapThreshold;
        TotalInitiatives = events.Count;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var initiative in events)
            counts.Increment(initiative.UserId);

        UsersResults = users
            .Select(user => new InitiativeUserResult
            {
                UserId = user.Id,
                Username = user.FullName,
                InitiativesCount = counts.GetValueOrDefault(user.Id),
                InitiativesPercentage = PercentageShares.Of(counts.GetValueOrDefault(user.Id), TotalInitiatives)
            })
            .OrderByDescending(r => r.InitiativesCount)
            .ToList();
    }
}
