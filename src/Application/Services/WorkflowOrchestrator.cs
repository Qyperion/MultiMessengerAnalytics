using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using WorkflowCore.Interface;

namespace MultiMessengerAnalytics.Application.Services;

public sealed class WorkflowOrchestrator(IWorkflowHost workflowHost, IGlobalSummaryStore globalSummaryStore) : IWorkflowOrchestrator
{
    public Task StartDashboardAsync(ScopedAppState appState)
    {
        // A page that shows the failure waits again from now on, not from the new start's first answer.
        if (appState.DashboardFailure is not null)
        {
            appState.DashboardFailure = null;
            appState.Notifier.StateHasChangedSafe(StateTopic.DialogsList);
        }

        return StartOnceAsync(appState, MainDashboardWorkflow.WorkflowId);
    }

    public Task StartDialogScoutingAsync(ScopedAppState appState)
        => StartOnceAsync(appState, DialogListWorkflow.WorkflowId);

    public Task StartGroupScoutingAsync(ScopedAppState appState)
        => StartOnceAsync(appState, GroupListWorkflow.WorkflowId);

    public Task StartChannelScoutingAsync(ScopedAppState appState)
        => StartOnceAsync(appState, ChannelListWorkflow.WorkflowId);

    public async Task<bool> RefreshConversationsAsync(ScopedAppState appState)
    {
        // The flag is raised synchronously, so on the circuit's dispatcher this is also the double-click guard.
        if (appState.IsRefreshingConversations
            || appState.IsAnyScoutingInProgress
            || !appState.Services.Has(ProviderCapabilities.LiveUpdates))
            return false;

        appState.IsRefreshingConversations = true;
        appState.Notifier.StateHasChangedSafe(StateTopic.Scouting);
        try
        {
            await workflowHost.StartWorkflow(ConversationsRefreshWorkflow.WorkflowId, appState).ConfigureAwait(true);
        }
        catch
        {
            // Only the workflow's last step lowers the flag; a refresh that never started would hold it forever.
            appState.IsRefreshingConversations = false;
            appState.Notifier.StateHasChangedSafe(StateTopic.Scouting);
            throw;
        }

        return true;
    }

    public async Task StartDialogLoadingAsync(ScopedAppState appState, string dialogId)
    {
        // AllConversations, not Dialogs: a group has no DtoDialog and would never start loading.
        var conversation = appState.AllConversations.FirstOrDefault(x => x.Id == dialogId);
        if (conversation is null)
            return;

        await StartLoadingAsync(appState, conversation).ConfigureAwait(false);
    }

    public async Task StartChannelLoadingAsync(ScopedAppState appState, string channelId)
    {
        // A channel id and a chat id can share a raw number, so channels stay out of the dialog/group lookup.
        var channel = appState.Channels.FirstOrDefault(c => c.Id == channelId);
        if (channel is null)
            return;

        await StartLoadingAsync(appState, ConversationDescriptor.FromChannel(channel)).ConfigureAwait(false);
    }

    public async Task<bool> StartGlobalLoadingAsync(
        ScopedAppState appState, IReadOnlyList<GlobalChatSelection> selections, bool recomputeOnly = false, DialogKind? openedFromScope = null)
    {
        // The progress slot is set synchronously, so on the circuit's dispatcher this is also the double-start guard.
        // A summary is split around the owner, so an export counting no author as the user's has nothing to summarize.
        if (appState.GlobalLoading is { IsRunning: true } || selections is not { Count: > 0 } || appState.OwnerUserId is null)
            return false;

        var conversations = appState.AllConversationsById();
        var chats = selections
            .Select(selection =>
            {
                var conversation = conversations.GetValueOrDefault((selection.Kind, selection.Id));
                return new GlobalRunChat
                {
                    Selection = selection,
                    Name = conversation is not null && SavedMessages.Is(conversation, appState.OwnerUserId)
                        ? appState.Services.OwnChatName
                        : GlobalPresentationContext.ResolveChatName(conversation?.Title, selection.Id.Id),
                    PeopleMessagesCount = conversation?.PeopleMessagesCount,
                };
            })
            .ToList();

        var configuration = appState.AnalysisConfiguration;
        var progress = new GlobalLoadingProgress(chats) { OpenedFromScope = openedFromScope };
        var previous = appState.GlobalLoading;
        appState.GlobalLoading = progress;

        try
        {
            await workflowHost.StartWorkflow(GlobalLoadingWorkflow.WorkflowId, new GlobalLoadingRun
            {
                AppState = appState,
                SummaryStore = globalSummaryStore,
                Selections = selections,
                RecomputeOnly = recomputeOnly,
                Configuration = configuration,
                Zones = appState.ZoneTimeline,
                Basis = SummaryBasis.Of(configuration, appState.ZoneTimeline.Key),
                Progress = progress,
            }).ConfigureAwait(true);
        }
        catch
        {
            // Only the run's last step ends the progress; a run that never started would refuse every later start. The
            // finished run before it keeps its report and its resume.
            appState.GlobalLoading = previous;
            appState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
            throw;
        }

        return true;
    }

    public void CancelGlobalLoading(ScopedAppState appState)
    {
        if (appState.GlobalLoading is not { IsRunning: true } progress)
            return;

        progress.RequestCancellation();
        appState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
    }

    private async Task StartLoadingAsync(ScopedAppState appState, ConversationDescriptor conversation)
    {
        if (appState.Residency.IsLoadStarted(conversation.ResidencyKey))
        {
            if (!await HasNewMessagesAsync(appState, conversation).ConfigureAwait(true))
                return;

            appState.Residency.ClearDialogLoadState(conversation.ResidencyKey);
        }

        // Marked before the start: a load that fails at once drops the marker, and one set after it would block every
        // later open.
        appState.Residency.MarkLoadStarted(conversation.ResidencyKey);
        try
        {
            // The run captures its target once, so a navigation during the load does not move it.
            await workflowHost.StartWorkflow(DialogLoadingWorkflow.WorkflowId, new DialogLoadingRun { AppState = appState, Conversation = conversation }).ConfigureAwait(true);
        }
        catch
        {
            appState.Residency.ClearDialogLoadState(conversation.ResidencyKey);
            throw;
        }
    }

    private async Task StartOnceAsync(ScopedAppState appState, string workflowId)
    {
        if (appState.IsWorkflowStarted(workflowId))
            return;

        // Before the start, like a load's marker: the dashboard forgets its own when it fails.
        appState.MarkWorkflowStarted(workflowId);
        try
        {
            await workflowHost.StartWorkflow(workflowId, appState).ConfigureAwait(true);
        }
        catch
        {
            appState.ForgetWorkflowStarted(workflowId);
            throw;
        }
    }

    /// <summary>The loading page waits on this check and a FLOOD_WAIT can hold it for a minute; past this the resident
    /// snapshot is reused, as on a failed check.</summary>
    internal static readonly TimeSpan NewMessagesCheckTimeout = TimeSpan.FromSeconds(3);

    internal static async Task<bool> HasNewMessagesAsync(ScopedAppState appState, ConversationDescriptor conversation, TimeSpan? timeout = null)
    {
        // InputPeer.Id is null only for a private dialog whose recipient never resolved; a group always has one.
        if (appState.Services.DataProvider is null
            || !appState.Services.Has(ProviderCapabilities.LiveUpdates)
            || conversation.InputPeer?.Id is null)
            return false;

        // A load still on its way has no cursor yet. A message that came since it began waits for the next open: another
        // load beside it would only bring the same statistics twice.
        if (appState.Residency.GetLoadedCursor(conversation.ResidencyKey) is not { } loaded)
            return false;

        using var timeoutSource = new CancellationTokenSource(timeout ?? NewMessagesCheckTimeout);
        try
        {
            // WaitAsync as well as the token: the Telegram history call itself does not observe cancellation.
            var container = await appState.Services.DataProvider
                .GetLastMessageContainer(conversation.InputPeer, timeoutSource.Token)
                .WaitAsync(timeoutSource.Token).ConfigureAwait(false);
            var freshNewestMessageId = container.Messages?.FirstOrDefault()?.MessageId;

            // Against what the load saw, not the list DTO, which a list refresh or a global run moves up to the provider.
            return container.Count != loaded.MessagesCount
                || (!string.IsNullOrEmpty(freshNewestMessageId) && freshNewestMessageId != loaded.LastMessageId);
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
        {
            Log.Information("Calculate refresh check for conversation {ConversationId} did not answer in time; using cached snapshot", conversation.Id);
            return false;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Calculate refresh check failed for conversation {ConversationId}; using cached snapshot", conversation.Id);
            return false;
        }
    }
}
