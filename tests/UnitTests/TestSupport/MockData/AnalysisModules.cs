using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>A module built from bare messages the way the pipeline builds its input: facts, runs, initiatives, albums and
/// the reply graph come from the same builders, under the default configuration unless one is given.</summary>
internal static class AnalysisModules
{
    public static AuthorSignatureStatistics AuthorSignatures(
        IReadOnlyCollection<Message> messages, StatisticsConfiguration? configuration = null) =>
        new(MessageFactsBuilder.BuildAll(messages), AlbumPost.Of(messages), configuration ?? new StatisticsConfiguration());

    public static ChannelTrendStatistics ChannelTrends(
        IReadOnlyCollection<Message> messages, int? subscribersCount = null, StatisticsConfiguration? configuration = null) =>
        new(MessageFactsBuilder.BuildAll(messages), AlbumPost.Of(messages), subscribersCount, configuration ?? new StatisticsConfiguration());

    public static EngagementStatistics Engagement(
        IReadOnlyCollection<Message> messages, int? subscribersCount = null, StatisticsConfiguration? configuration = null) =>
        new(AlbumPost.Of(messages), subscribersCount, configuration ?? new StatisticsConfiguration());

    public static ContentPerformanceStatistics ContentPerformance(
        IReadOnlyCollection<Message> messages, StatisticsConfiguration? configuration = null) =>
        new(MessageFactsBuilder.BuildAll(messages), AlbumPost.Of(messages), configuration ?? new StatisticsConfiguration());

    public static PostPerformanceStatistics PostPerformance(
        IReadOnlyCollection<Message> messages, StatisticsConfiguration? configuration = null) =>
        new(MessageFactsBuilder.BuildAll(messages), AlbumPost.Of(messages), configuration ?? new StatisticsConfiguration());

    public static PostTimingStatistics PostTiming(IReadOnlyCollection<Message> messages) => new(messages, AlbumPost.Of(messages));

    public static ChannelHighlights ChannelHighlights(
        IReadOnlyCollection<Message> messages, WordsStatistics words, DateStatistics dates, DayBoundary dayBoundary) =>
        new(messages, AlbumPost.Of(messages), words, dates, dayBoundary);

    public static MonologueStatistics Monologues(
        IReadOnlyList<Message> orderedMessages, IReadOnlyCollection<User> users, StatisticsConfiguration? configuration = null) =>
        new(MonologueDetector.DetectRuns(orderedMessages), users, configuration ?? new StatisticsConfiguration());

    public static RapidFireMessagingAnalysis RapidFire(
        IReadOnlyList<Message> orderedMessages, IReadOnlyCollection<User> users, StatisticsConfiguration? configuration = null) =>
        new(orderedMessages, MonologueDetector.DetectRuns(orderedMessages), users, configuration ?? new StatisticsConfiguration());

    public static InitiativeStatistics Initiatives(
        IReadOnlyList<Message> orderedMessages, IReadOnlyCollection<User> users, StatisticsConfiguration? configuration = null)
    {
        var actual = configuration ?? new StatisticsConfiguration();
        return new(InitiativeDetector.Detect(orderedMessages, actual.InitiativeGapThreshold), users, actual);
    }

    public static InteractionNetworkStatistics InteractionNetwork(
        IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users, bool entitiesAreComplete = true) =>
        new(Replies(messages), users, entitiesAreComplete);

    public static GroupRecordsStatistics GroupRecords(
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        DialogSessionStatistics sessions,
        InteractionNetworkStatistics network,
        DayBoundary dayBoundary) =>
        new(Replies(messages), users, sessions, network, dayBoundary);

    public static MessagesPattern WritingPattern(IReadOnlyCollection<Message> messages) =>
        MessagesPattern.FromTextFacts(new MessagesCache(messages).TextFacts);

    private static ReplyGraph Replies(IReadOnlyCollection<Message> messages) =>
        new(messages.OrderBy(message => message.Date).ToList());
}
