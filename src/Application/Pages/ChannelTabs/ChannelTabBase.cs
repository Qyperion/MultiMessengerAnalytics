using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

/// <summary>A deliberate sibling of <see cref="StatisticTabs.StatisticsTabBase"/>, not a subclass.</summary>
public abstract class ChannelTabBase : AnalysisTabBase
{
    [Parameter] public ChannelAnalysisResult Statistics { get; set; } = default!;

    protected CoveredDays CoveredDays =>
        ShownPeriod.AllTimeAsOf(AppState.StatisticsToday, AppState.HistoryGoesOn).CoveredDays(Statistics.FirstCoveredDay);

    /// <summary>A bare day of a moment is its statistics day; a moment shown with its time stays on the clock.</summary>
    protected string DayLabel(DateTime moment) => DateFormat.Day(Statistics.Configuration.DayBoundary.DayOf(moment));

    // A chart-heavy tab must not re-render on background scouting or dialog-loading ticks.
    protected override StateTopic SubscribedTopics => StateTopic.Statistics;

    protected override object ShownAnalysis => Statistics;

    protected override object DerivedFrom => (Statistics, ShowCommonWords);

    protected override bool Tells(SourceData data) => Statistics.Tells(data);

    protected bool HasComments => Statistics.Engagement.TotalComments is > 0;

    /// <summary>Views, forwards, comments and subscribers: without them every tab leaves out what is built on them.</summary>
    protected bool HasPostCounters => Tells(SourceData.PostCounters);

    protected string? PostCountersNote => MissingNote(SourceData.PostCounters);

    protected IReadOnlyList<string> CompositionPriority =>
        CompositionCategoryLabels.ChannelPriority(Statistics.Configuration.MediaTypes, Tells(SourceData.Forwards));

    protected CommonWords CommonWords => Statistics.CommonWords;

    protected string PostsAboveViewFloor => MetricHelp.PostsAboveViewFloor(HelpContext);

    protected override MetricHelpContext HelpContext =>
        MetricHelpContext.Of(Statistics.Configuration, AppState.StatisticsSettings);

    protected static string Compact(double? value) => value.HasValue ? NumberFormat.Compact(value.Value) : Placeholder.Missing;

    protected static string Compact(long? value) => value.HasValue ? NumberFormat.Compact(value.Value) : Placeholder.Missing;

    protected static string CompactInColumn(double? value) =>
        value.HasValue ? NumberFormat.CompactInColumn(value.Value) : Placeholder.Missing;

    protected static string Integer(long? value) => value.HasValue ? NumberFormat.Integer(value.Value) : Placeholder.Missing;

    protected static string Percent(double? fraction) => fraction.HasValue ? NumberFormat.Percent(fraction.Value) : Placeholder.Missing;

    /// <summary>Kept with the derived values: the panel rebuilds its window on a new source.</summary>
    protected ConversationSource ContextSource => GetOrCompute(nameof(ContextSource), () => ConversationSource.Of(Statistics));

    protected ConversationTarget? ContextAt(string? messageId, string heading) =>
        ConversationTarget.AtRecord(Statistics.Messages, messageId, heading);

    protected ConversationTarget? ContextReadingFrom(string? messageId, string heading) =>
        ConversationTarget.ReadingRecord(Statistics.Messages, messageId, heading);
}
