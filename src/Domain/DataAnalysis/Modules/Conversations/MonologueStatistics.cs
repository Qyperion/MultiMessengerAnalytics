using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Globalization;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>Ignores timing; time-dense chains are <see cref="RapidFireMessagingAnalysis"/>.</summary>
public sealed class MonologueStatistics
{
    public int MinMonologueLength { get; }
    public IReadOnlyList<MonologueUserResult> UsersResults { get; }

    internal MonologueStatistics(
        IReadOnlyList<MessageRun> runs,
        IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(users);

        int minMonologueLength = configuration.MonologueMinLength;
        if (minMonologueLength < 1)
            throw new ArgumentOutOfRangeException(nameof(configuration), "Minimum monologue length must be ≥ 1.");

        MinMonologueLength = minMonologueLength;

        var lengthBuckets = StatisticsConstants.Monologue.LengthBuckets
            .Where(bucket => bucket.Max >= minMonologueLength)
            .Select(bucket => (Min: Math.Max(bucket.Min, minMonologueLength), bucket.Max))
            .Select(bucket => (Label: LabelOf(bucket.Min, bucket.Max), bucket.Min, bucket.Max))
            .ToList();
        var totalByUser = new Dictionary<string, int>();
        var qualifyingLengthsByUser = new Dictionary<string, List<int>>();

        foreach (var run in runs)
        {
            totalByUser.Increment(run.UserId, run.Length);

            if (run.Length < minMonologueLength)
                continue;

            if (!qualifyingLengthsByUser.TryGetValue(run.UserId, out var list))
            {
                list = [];
                qualifyingLengthsByUser[run.UserId] = list;
            }
            list.Add(run.Length);
        }

        UsersResults = users
            .Select(user => BuildResult(user, totalByUser, qualifyingLengthsByUser, lengthBuckets))
            .OrderByDescending(r => r.MonologuesCount)
            .ThenByDescending(r => r.LongestMonologueLength)
            .ToList();
    }

    private static string LabelOf(int min, int max) =>
        max == int.MaxValue ? string.Create(CultureInfo.InvariantCulture, $"{min}+")
        : min == max ? min.ToString(CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{min}–{max}");

    private static MonologueUserResult BuildResult(
        User user,
        IReadOnlyDictionary<string, int> totalByUser,
        IReadOnlyDictionary<string, List<int>> qualifyingLengthsByUser,
        IReadOnlyList<(string Label, int Min, int Max)> lengthBuckets)
    {
        int total = totalByUser.GetValueOrDefault(user.Id);
        var qualifyingLengths = qualifyingLengthsByUser.TryGetValue(user.Id, out var list) ? list : [];

        int monologuesCount = qualifyingLengths.Count;
        int longest = qualifyingLengths.Count > 0 ? qualifyingLengths.Max() : 0;
        double average = qualifyingLengths.Count > 0 ? qualifyingLengths.Average() : 0;
        int messagesInMonologues = qualifyingLengths.Sum();
        double percentage = PercentageShares.Of(messagesInMonologues, total);

        return new MonologueUserResult
        {
            UserId = user.Id,
            Username = user.FullName,
            MonologuesCount = monologuesCount,
            LongestMonologueLength = longest,
            AverageMonologueLength = average,
            MonologueMessagesPercentage = percentage,
            LengthBuckets = BuildBuckets(qualifyingLengths, lengthBuckets)
        };
    }

    private static IReadOnlyDictionary<string, int> BuildBuckets(
        IReadOnlyList<int> qualifyingLengths, IReadOnlyList<(string Label, int Min, int Max)> lengthBuckets)
    {
        var buckets = lengthBuckets.ToDictionary(b => b.Label, _ => 0);
        foreach (int length in qualifyingLengths)
        {
            foreach (var (label, min, max) in lengthBuckets)
            {
                if (length >= min && length <= max)
                {
                    buckets[label]++;
                    break;
                }
            }
        }
        return buckets;
    }
}
