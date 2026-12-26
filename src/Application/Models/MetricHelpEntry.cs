using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models;

public enum GlossarySection
{
    Chats,
    Groups,
    Channels,
    Global,
}

public sealed record MetricHelpContext(StatisticsConfiguration Configuration, int RankingFloor, int LeagueFloor)
{
    public static MetricHelpContext Of(StatisticsSettings settings) => Of(settings.ToConfiguration(), settings);

    public static MetricHelpContext Of(StatisticsConfiguration configuration, StatisticsSettings settings) => new(
        configuration,
        settings.EffectiveGlobalMinMessagesPerChat,
        new GlobalStatisticsOptions
        {
            MinMessagesPerChat = settings.EffectiveGlobalMinMessagesPerChat,
            MinMessagesPerLeague = settings.EffectiveGlobalMinMessagesPerLeague,
        }.LeagueFloor);

    public static MetricHelpContext Of(StatisticsConfiguration configuration, GlobalStatisticsOptions options) =>
        new(configuration, options.MinMessagesPerChat, options.LeagueFloor);
}

public sealed record MetricThreshold(Func<MetricHelpContext, string> Value, string SettingsHref);

/// <param name="Meaning">What the number tells, for the glossary.</param>
/// <param name="Explanation">How it is computed, whole, as the glossary tells it; the text of every "?" hint on the
/// metric unless a shorter <see cref="Hint"/> stands in for it.</param>
public sealed record MetricHelpEntry(
    MetricKey Key,
    GlossarySection Section,
    string Name,
    string Meaning,
    Func<MetricHelpContext, string> Explanation,
    string Places,
    MetricThreshold? Threshold = null)
{
    /// <summary>The "?" text of a metric whose explanation runs past a sentence or two: the definition and what its
    /// number cannot be read right without, while the method and its exceptions stay in the glossary.</summary>
    public Func<MetricHelpContext, string>? Hint { get; init; }

    /// <summary>The kinds of data the metric is built on, any one of which keeps it; the glossary of a source lacking
    /// them all leaves it out.</summary>
    public ProviderData Needs { get; init; } = ProviderData.None;
}
