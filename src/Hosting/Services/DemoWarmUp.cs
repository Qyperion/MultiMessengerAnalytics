using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Serilog;

using System.Diagnostics;

namespace MultiMessengerAnalytics.Hosting.Services;

/// <summary>Opens every chat of the demo's account once, right after the start, so its analysis waits in
/// <see cref="SharedAnalyses"/> for the first visitor too. A chat that fails here is computed when a visitor opens it.</summary>
public sealed class DemoWarmUp(IServiceScopeFactory scopeFactory, DemoAccount account, IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await HostStartedAsync(stoppingToken).ConfigureAwait(false);
            await WarmUpAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host stops before every chat was opened.
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "The demo's chats were not all counted ahead of its visitors");
        }
    }

    // The workflows run only once the pipeline is configured, and the first page should not wait for a chat.
    private async Task HostStartedAsync(CancellationToken cancellationToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using (lifetime.ApplicationStarted.Register(started.SetResult))
            await started.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    internal async Task WarmUpAsync(CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var appState = await account.OpenCircuitAsync(scope.ServiceProvider, cancellationToken).ConfigureAwait(false);
            var orchestrator = scope.ServiceProvider.GetRequiredService<IWorkflowOrchestrator>();

            await orchestrator.StartDashboardAsync(appState).ConfigureAwait(false);
            await UntilAsync(appState, () => appState.IsConversationListLoaded || appState.DashboardFailure is not null, cancellationToken).ConfigureAwait(false);

            var chats = appState.AllConversations.Concat(appState.Channels.Select(ConversationDescriptor.FromChannel)).ToList();
            // The largest first: its visitor would wait the longest.
            foreach (var chat in chats.OrderByDescending(chat => chat.MessagesCount))
                await OpenAsync(orchestrator, appState, chat, cancellationToken).ConfigureAwait(false);

            Log.Information("The demo's {Chats} chats are counted, in {Elapsed:0.0}s", chats.Count, watch.Elapsed.TotalSeconds);
        }
    }

    private static async Task OpenAsync(
        IWorkflowOrchestrator orchestrator, ScopedAppState appState, ConversationDescriptor chat, CancellationToken cancellationToken)
    {
        await (chat.Kind == ConversationKind.Channel
            ? orchestrator.StartChannelLoadingAsync(appState, chat.Id)
            : orchestrator.StartDialogLoadingAsync(appState, chat.Id)).ConfigureAwait(false);

        var residency = appState.Residency;
        await UntilAsync(
            appState,
            () => residency.HasStatistics(chat.ResidencyKey) || residency.HasChannelStatistics(chat.ResidencyKey)
                || residency.IsEmptyConversation(chat.ResidencyKey) || residency.GetLoadFailure(chat.ResidencyKey) is not null,
            cancellationToken).ConfigureAwait(false);

        if (residency.GetLoadFailure(chat.ResidencyKey) is { } reason)
            Log.Warning("Chat {ChatId} of the demo was not counted ahead of its visitors: {Reason}", chat.Id, reason);
    }

    // The steps announce to the circuit what they have finished, as they do to a page.
    private static async Task UntilAsync(ScopedAppState appState, Func<bool> happened, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check(CircuitNotifier sender, StateTopic topic)
        {
            if (happened())
                done.TrySetResult();
        }

        appState.Notifier.StateChanged += Check;
        try
        {
            Check(appState.Notifier, StateTopic.None);
            await done.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            appState.Notifier.StateChanged -= Check;
        }
    }
}
