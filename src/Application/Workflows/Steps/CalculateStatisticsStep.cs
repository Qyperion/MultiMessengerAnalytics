using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <param name="shared">Null in a host whose user is alone with their chats: there each load computes its own.</param>
public class CalculateStatisticsStep(TimeProvider? clock = null, SharedAnalyses? shared = null) : StepBodyAsync
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public DialogLoadingRun Run { get; set; } = default!;

    private ScopedAppState AppState => Run.AppState;
    private ConversationDescriptor Conversation => Run.Conversation;
    private IReadOnlyCollection<Message> Messages => Run.Messages;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        var token = context.CancellationToken;

        if (Conversation.Kind == ConversationKind.Channel)
        {
            var countersRefreshedAtUtc = await ReadCountersRefreshedAtUtcAsync().ConfigureAwait(false);
            await Task.Run(() => CalculateChannel(countersRefreshedAtUtc, token), token).ConfigureAwait(false);
        }
        else
        {
            await Task.Run(() => CalculateDialog(token), token).ConfigureAwait(false);
        }

        Run.Messages = [];
        return ExecutionResult.Next();
    }

    private void CalculateDialog(CancellationToken token)
    {
        // An empty group is a real case; it and a chat of pins alone get an empty state.
        if (!DialogAnalysisResult.HasAnalyzableMessages(Messages))
        {
            AppState.Residency.MarkEmptyConversation(Conversation.ResidencyKey, EmptinessOf(Messages));
            return;
        }

        var people = Conversation.Kind == ConversationKind.Group ? Run.People : null;
        CalculateUnderCurrentSettings(
            configuration => ConversationParticipants.Analyze(AppState, Conversation, Run.People, Messages, configuration, Run.Zones, token),
            statistics => AppState.Residency.PublishStatistics(Conversation.ResidencyKey, statistics, people?.Roster, people?.OutsideRoster));
    }

    private void CalculateChannel(DateTime? countersRefreshedAtUtc, CancellationToken token)
    {
        // A channel's own service records (its creation, a rename) are not posts, and the domain needs one.
        if (!Messages.Any(message => message.IsPost))
        {
            AppState.Residency.MarkEmptyConversation(Conversation.ResidencyKey, EmptinessOf(Messages));
            return;
        }

        var channel = AppState.Channels.FirstOrDefault(c => c.Id == Conversation.Id);

        // The date RefreshPostCountersStep keeps, so a failed refresh never overclaims freshness; the load moment only
        // without a cache, where every load downloads the counters anew. Read here because the domain never reads the wall
        // clock.
        var countersFetchedAt = AppState.ToDisplayTime(countersRefreshedAtUtc ?? _clock.GetUtcNow().UtcDateTime);

        CalculateUnderCurrentSettings(
            configuration => new ChannelAnalysisResult(
                Conversation.Id, Conversation.Title ?? string.Empty, Messages,
                configuration,
                channel?.SubscribersCount,
                countersFetchedAt,
                token),
            statistics => AppState.Residency.PublishChannelStatistics(Conversation.ResidencyKey, statistics));
    }

    /// <summary>A setting saved while the analysis is computed has already cleared the others: published after it, this one
    /// would stay outdated.</summary>
    private void CalculateUnderCurrentSettings<TAnalysis>(Func<StatisticsConfiguration, TAnalysis> compute, Action<TAnalysis> publish)
        where TAnalysis : class
    {
        StatisticsConfiguration configuration;
        TAnalysis statistics;
        do
        {
            configuration = AppState.AnalysisConfigurationOf(Conversation);
            statistics = Compute(configuration, compute);
        }
        while (configuration != AppState.AnalysisConfigurationOf(Conversation));

        // Another time zone needs the chunks, released by now: the load ends without a result, and a page that waits for one
        // starts it anew.
        if (Run.Zones.Key == AppState.ZoneTimeline.Key)
            publish(statistics);
    }

    private TAnalysis Compute<TAnalysis>(StatisticsConfiguration configuration, Func<StatisticsConfiguration, TAnalysis> compute)
        where TAnalysis : class =>
        shared is null
            ? compute(configuration)
            : shared.GetOrCompute(
                new AnalysisKey(Conversation.ResidencyKey, Messages.Count, Messages.Last().MessageId, configuration, Run.Zones.Key),
                () => compute(configuration));

    private async Task<DateTime?> ReadCountersRefreshedAtUtcAsync()
    {
        if (AppState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return null;

        var (found, value) = await cache.TryGet(Conversation.Id, CacheConstants.ChannelCountersMetaStoreName).ConfigureAwait(false);
        return found && value is ChannelCountersManifest manifest ? manifest.RefreshedAtUtc : null;
    }

    private static EmptyConversationKind EmptinessOf(IReadOnlyCollection<Message> messages) =>
        messages.Count == 0 ? EmptyConversationKind.NoMessages : EmptyConversationKind.ServiceLinesOnly;
}
