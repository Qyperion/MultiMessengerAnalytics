using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>Nothing conversation-semantic is computed: a channel is not the N = 1 case of a group
/// (docs/ChannelStatistics.md).</summary>
public sealed record ChannelAnalysisResult
{
    public string TargetChannelId { get; }
    public string TargetChannelName { get; }

    /// <summary>Null = unknown, which suppresses the engagement-reach rate.</summary>
    public int? SubscribersCount { get; }

    public DateTime CountersFetchedAt { get; }

    /// <summary>Every downloaded record, service records (creation, renames, pins, live streams) included: the
    /// conversation panel shows them in place. The statistics read <see cref="Posts"/>.</summary>
    public IReadOnlyCollection<Message> Messages { get; }

    public IReadOnlyList<Message> Posts { get; }

    public StatisticsConfiguration Configuration { get; }

    /// <inheritdoc cref="StatisticsConfiguration.Tells"/>
    public bool Tells(SourceData data) => Configuration.Tells(data);

    public DateTime FirstCoveredDay { get; }

    /// <summary>Left out of the word and emoji rankings and the highlights drawn from them.</summary>
    public ChannelSignature Signature { get; }

    public ChannelCorpusStatistics ChannelStatistics { get; }

    public CommonWords CommonWords { get; }

    // Set once by the parallel wave in the constructor.
    public ChartStatistics BaseChartStatistics { get; private set; } = null!;
    public PostPerformanceStatistics PostPerformance { get; private set; } = null!;
    public EngagementStatistics Engagement { get; private set; } = null!;
    public PostTimingStatistics PostTiming { get; private set; } = null!;
    public ContentPerformanceStatistics ContentPerformance { get; private set; } = null!;
    public AuthorSignatureStatistics Authors { get; private set; } = null!;
    public ChannelTrendStatistics Trends { get; private set; } = null!;
    public ChannelHighlights Highlights { get; private set; } = null!;

    /// <param name="subscribersCount">Null or 0 where the source does not tell it.</param>
    /// <param name="countersFetchedAt">Never read from the clock, so the result stays deterministic.</param>
    public ChannelAnalysisResult(
        string targetChannelId, string targetChannelName,
        IReadOnlyCollection<Message> messages,
        StatisticsConfiguration configuration,
        int? subscribersCount = null,
        DateTime countersFetchedAt = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(configuration);

        TargetChannelId = targetChannelId;
        TargetChannelName = targetChannelName;
        SubscribersCount = subscribersCount is > 0 ? subscribersCount : null;
        CountersFetchedAt = countersFetchedAt;
        Messages = messages;
        Posts = [.. messages.Where(message => message.IsPost)];
        if (Posts.Count == 0)
            throw new InvalidOperationException("No posts");

        Configuration = configuration;

        var parallelOptions = AnalysisParallelism.For(cancellationToken);

        var context = DialogAnalysisContext.ForChannel(Posts, configuration, parallelOptions);
        FirstCoveredDay = configuration.DayBoundary.DayOf(context.OrderedMessages[0].Date);
        (Signature, ChannelStatistics, CommonWords) = BuildChannelScope(context);

        var posts = Posts;
        var albums = AlbumPost.Of(posts);

        cancellationToken.ThrowIfCancellationRequested();

        // No channel module consumes another's output, so a single wave suffices.
        Parallel.Invoke(parallelOptions,
            () => BaseChartStatistics = new ChartStatistics(context),
            () => PostPerformance = new PostPerformanceStatistics(context.AggregateScope.Facts, albums, configuration),
            () => Engagement = new EngagementStatistics(albums, subscribersCount, configuration),
            () => PostTiming = new PostTimingStatistics(posts, albums),
            () => ContentPerformance = new ContentPerformanceStatistics(context.AggregateScope.Facts, albums, configuration),
            () => Authors = new AuthorSignatureStatistics(context.AggregateScope.Facts, albums, configuration),
            () => Trends = new ChannelTrendStatistics(context.AggregateScope.Facts, albums, subscribersCount, configuration),
            () => Highlights = new ChannelHighlights(
                posts, albums, ChannelStatistics.WordsStatistics, ChannelStatistics.DateStatistics, configuration.DayBoundary));

        cancellationToken.ThrowIfCancellationRequested();
    }

    private static (ChannelSignature Signature, ChannelCorpusStatistics Statistics, CommonWords CommonWords) BuildChannelScope(
        DialogAnalysisContext context)
    {
        var channelScope = context.AggregateScope;
        var signature = ChannelSignature.Find(channelScope.TextFacts);
        var textWithoutSignature = MessagesCache.FromTextFacts(signature.LeaveOut(channelScope.TextFacts));
        var wordsStatistics = new WordsStatistics(textWithoutSignature);
        var posts = new MessagesCache(channelScope);
        var statistics = new ChannelCorpusStatistics(
            new CountStatistics(posts, context.Configuration),
            wordsStatistics,
            new MediaStatistics(posts, signature.LinksOutside),
            new DateStatistics(posts, context.Configuration.DayBoundary));
        var commonWords = CommonWords.ForWords(wordsStatistics.WordsCounts, textWithoutSignature.TotalWordsCount);
        return (signature, statistics, commonWords);
    }
}
