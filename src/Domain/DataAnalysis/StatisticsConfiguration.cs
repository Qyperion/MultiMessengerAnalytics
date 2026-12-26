using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis;

public sealed record StatisticsConfiguration
{
    public DayBoundary DayBoundary { get; init; } = DayBoundary.Default;

    public TimeSpan SessionPauseThreshold { get; init; } = StatisticsConstants.Sessions.DefaultPauseThreshold;
    public TimeSpan InitiativeGapThreshold { get; init; } = StatisticsConstants.Initiative.DefaultGapThreshold;
    public int MonologueMinLength { get; init; } = StatisticsConstants.Monologue.DefaultMinLength;
    public int MicroMessageMaxLength { get; init; } = StatisticsConstants.Count.MicroMessageMaxLength;
    public int LongMessageMinLength { get; init; } = StatisticsConstants.Count.LongMessageMinLength;
    public TimeSpan RapidFireMaxIntraBurstGap { get; init; } = StatisticsConstants.RapidFire.DefaultMaxIntraBurstGap;
    public int RapidFireMinBurstSize { get; init; } = StatisticsConstants.RapidFire.DefaultMinBurstSize;
    public int RapidFireMaxMedianWordsPerMessage { get; init; } = StatisticsConstants.RapidFire.DefaultMaxMedianWordsPerMessage;

    public int TopPostsCount { get; init; } = StatisticsConstants.Channel.DefaultTopPostsCount;
    public int ErrWindowPosts { get; init; } = StatisticsConstants.Channel.DefaultErrWindowPosts;
    public int MinViewsForRateMetrics { get; init; } = StatisticsConstants.Channel.DefaultMinViewsForRateMetrics;

    /// <summary>Not a setting: what the messages' source tells, the same for every analysis of a session. A slice
    /// takes it from the analysis it is cut from (<see cref="WithSourceOf"/>).</summary>
    public SourceData KnownData { get; init; } = SourceData.All;

    /// <summary>Not a setting either: the media types the messages' source has at all, taken along the same way.</summary>
    public MediaTypeSet MediaTypes { get; init; } = MediaTypeSet.Attachments;

    /// <summary>These settings under what the messages' source has and tells: every member that is not a setting is set
    /// here, so a new one cannot stay at its default in some analysis.</summary>
    public StatisticsConfiguration WithSource(SourceData knownData, MediaTypeSet mediaTypes) =>
        this with { KnownData = knownData, MediaTypes = mediaTypes };

    /// <summary>These settings under the source <paramref name="source"/> was built for.</summary>
    public StatisticsConfiguration WithSourceOf(StatisticsConfiguration source) => WithSource(source.KnownData, source.MediaTypes);

    /// <summary>Whether the messages are known to carry this; what is built on unknown data is left out.</summary>
    public bool Tells(SourceData data) => KnownData.HasFlag(data);

    /// <param name="textLength">In chars.</param>
    public bool IsMicro(int textLength) => textLength < MicroMessageMaxLength;

    /// <param name="textLength">In chars.</param>
    public bool IsLong(int textLength) => textLength >= LongMessageMinLength;
}
