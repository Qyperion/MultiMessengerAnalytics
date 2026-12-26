using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class RapidFireMessagingAnalysis
{
    public TimeSpan MaxIntraBurstGap { get; }
    public int MinBurstSize { get; }
    public int MaxMedianWordsPerMessage { get; }

    public IReadOnlyList<RapidFireUserResult> UsersResults { get; } = [];

    /// <param name="orderedMessages">Service messages do not break chains.</param>
    internal RapidFireMessagingAnalysis(
        IReadOnlyList<Message> orderedMessages,
        IReadOnlyList<MessageRun> runs,
        IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(orderedMessages);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(users);

        MaxIntraBurstGap = configuration.RapidFireMaxIntraBurstGap;
        MinBurstSize = configuration.RapidFireMinBurstSize;
        MaxMedianWordsPerMessage = configuration.RapidFireMaxMedianWordsPerMessage;

        if (MaxIntraBurstGap <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(configuration), "Max intra-burst gap must be positive.");
        if (MinBurstSize < StatisticsConstants.RapidFire.MinBurstSize)
            throw new ArgumentOutOfRangeException(nameof(configuration),
                $"Minimum burst size must be ≥ {StatisticsConstants.RapidFire.MinBurstSize}.");
        if (MaxMedianWordsPerMessage < 1)
            throw new ArgumentOutOfRangeException(nameof(configuration), "Max median words per message must be ≥ 1.");

        if (orderedMessages.IsEmpty())
            return;

        var statsByUser = AccumulateUserStats(orderedMessages, runs);

        UsersResults = users
            .Select(user => BuildResult(user, statsByUser))
            .OrderByDescending(result => result.RapidFireMessagesPercentage)
            .ThenByDescending(result => result.RapidFireBurstsCount)
            .ToList();
    }

    private Dictionary<string, UserStats> AccumulateUserStats(
        IReadOnlyList<Message> orderedMessages, IReadOnlyList<MessageRun> runs)
    {
        var statsByUser = new Dictionary<string, UserStats>();
        var textMessages = new List<Message>();

        foreach (var run in runs)
        {
            textMessages.Clear();
            for (int i = run.StartIndex; i <= run.EndIndex; i++)
            {
                var message = orderedMessages[i];
                if (string.Equals(message.FromId, run.UserId, StringComparison.Ordinal) && message.IsTextMessage)
                    textMessages.Add(message);
            }

            CommitRun(statsByUser, run.UserId, textMessages);
        }

        return statsByUser;
    }

    private void CommitRun(Dictionary<string, UserStats> statsByUser, string userId, List<Message> textMessages)
    {
        if (textMessages.IsEmpty())
            return;

        if (!statsByUser.TryGetValue(userId, out var stats))
        {
            stats = new UserStats();
            statsByUser.Add(userId, stats);
        }

        stats.TextMessagesCount += textMessages.Count;

        int chainStart = 0;
        for (int i = 1; i <= textMessages.Count; i++)
        {
            bool isChainBoundary = i == textMessages.Count
                || textMessages[i].Date - textMessages[i - 1].Date > MaxIntraBurstGap;

            if (!isChainBoundary)
                continue;

            CommitChain(stats, textMessages, chainStart, i - chainStart);
            chainStart = i;
        }
    }

    private void CommitChain(UserStats stats, List<Message> textMessages, int start, int count)
    {
        if (count < MinBurstSize)
            return;
        if (MedianWordsPerMessage(textMessages, start, count) > MaxMedianWordsPerMessage)
            return;

        stats.MessagesInRapidFireBursts += count;
        stats.RapidFireBurstSizes.Add(count);
    }

    private static double MedianWordsPerMessage(List<Message> messages, int start, int count) =>
        messages.GetRange(start, count).Median(message => CountWords(message.Text));

    // The same count as Split(null, RemoveEmptyEntries): runs of non-whitespace.
    private static int CountWords(string? text)
    {
        int words = 0;
        bool inWord = false;
        foreach (char ch in text.AsSpan())
        {
            bool isWordChar = !char.IsWhiteSpace(ch);
            if (isWordChar && !inWord)
                words++;
            inWord = isWordChar;
        }

        return words;
    }

    private static RapidFireUserResult BuildResult(User user, Dictionary<string, UserStats> statsByUser)
    {
        if (!statsByUser.TryGetValue(user.Id, out var stats))
            return new RapidFireUserResult { UserId = user.Id, Username = user.FullName };

        return new RapidFireUserResult
        {
            UserId = user.Id,
            Username = user.FullName,
            RapidFireMessagesPercentage = PercentageShares.Of(stats.MessagesInRapidFireBursts, stats.TextMessagesCount),
            RapidFireBurstsCount = stats.RapidFireBurstSizes.Count,
            AverageBurstSize = stats.RapidFireBurstSizes.Count > 0 ? stats.RapidFireBurstSizes.Average() : null,
            LongestBurstSize = stats.RapidFireBurstSizes.Count > 0 ? stats.RapidFireBurstSizes.Max() : null,
        };
    }

    private sealed class UserStats
    {
        public int TextMessagesCount;
        public int MessagesInRapidFireBursts;
        public readonly List<int> RapidFireBurstSizes = [];
    }
}
