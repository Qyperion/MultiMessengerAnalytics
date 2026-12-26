using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Security.Claims;

using WorkflowCore.Interface;
using WorkflowCore.Models.LifeCycleEvents;

namespace MultiMessengerAnalytics.DemoExport;

/// <summary>The way of a first sign-in through the app's services: import, first setup, the chat lists, Global.</summary>
/// <param name="circuit">A scope of its own, as a browser tab has.</param>
internal sealed class DemoSession(IServiceProvider circuit, CancellationToken stopping)
{
    private const string ProviderName = TelegramExportConversationProviderInfo.Name;
    private const string RegionalFormat = "en-US";
    private const int DayStartHour = 4;

    // The largest world takes under half a minute on one core: past this a step hangs.
    private static readonly TimeSpan WorkflowTimeout = TimeSpan.FromMinutes(10);

    private readonly ISessionManager _sessions = circuit.GetRequiredService<ISessionManager>();
    private readonly IWorkflowOrchestrator _orchestrator = circuit.GetRequiredService<IWorkflowOrchestrator>();
    private readonly IWorkflowHost _workflows = circuit.GetRequiredService<IWorkflowHost>();
    private readonly ScopedAppState _appState = circuit.GetRequiredService<ScopedAppState>();

    public async Task<PreparedDemo> PrepareAsync(World world)
    {
        // Found first, for a machine without the zone fails here; then taken in as a browser's zone is, so the session
        // holds the id its Settings page lists.
        var zone = BrowserTimeZone.Resolve(TimeZoneInfo.FindSystemTimeZoneById(KyivTime.ZoneId).Id);

        var (provider, summary) = await SignInAsync(world, zone).ConfigureAwait(false);
        DemoCircuit.Open(circuit, provider);
        await LoadChatListsAsync().ConfigureAwait(false);
        var global = await SummarizeAsync().ConfigureAwait(false);

        return new PreparedDemo(
            summary,
            GlobalPrivateChats: global.Count(outcome => outcome.Kind == ConversationKind.Private),
            GlobalGroups: global.Count(outcome => outcome.Kind == ConversationKind.Group));
    }

    private async Task<(IDataProvider Provider, FileImportSummary Summary)> SignInAsync(World world, TimeZoneInfo zone)
    {
        var sessionId = (await _sessions.CreatePendingSession(ProviderName).ConfigureAwait(false)).SessionId;

        // The cache takes its key from the session that is active when the provider is made.
        await _sessions.ActivateSession(sessionId, zone).ConfigureAwait(false);
        var provider = await circuit.GetRequiredService<IDataProviderLocator>()
            .Locate(sessionId, ProviderName, shouldBeAuthorized: false, cancellationToken: stopping).ConfigureAwait(false);

        var imported = await ImportAsync(provider, world, zone).ConfigureAwait(false);
        await _sessions.FinalizeLogin(
            sessionId, await provider.GetUserInfo(stopping).ConfigureAwait(false), zone, imported.Summary.LatestMessageDate).ConfigureAwait(false);

        _sessions.SavePreferences(sessionId,
        [
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(zone)),
            new Claim(CustomClaimTypes.RegionalFormat, RegionalFormat),
            new Claim(CustomClaimTypes.StatisticsSettings, (StatisticsSettings.Default with { DayStartHour = DayStartHour }).Serialize()),
            new Claim(CustomClaimTypes.UserSettings, UserSettings.Default.With(UserSettings.SimpleView, false).ToClaimValue()),
        ]);
        _sessions.CompleteFirstSetup(sessionId);

        // Once more, for a principal with the saved preferences. The desktop host finds its sign-in in the folder.
        var token = await _sessions.ActivateSession(sessionId, zone).ConfigureAwait(false);
        await circuit.GetRequiredService<IAuthTokenStore>().StoreToken(token).ConfigureAwait(false);
        return (provider, imported.Summary);
    }

    private async Task<FileImportedAuthProvider> ImportAsync(IDataProvider provider, World world, TimeZoneInfo zone)
    {
        using var export = new MemoryStream(TelegramDesktopExport.Write(world), writable: false);
        var step = await provider.GetNextAuthProvider(
            new FileImportAuthProvider
            {
                Content = export,
                Length = export.Length,
                FileName = TelegramDesktopExport.FileName,
                TimeZone = zone,
            },
            stopping).ConfigureAwait(false);
        if (step is not FileImportedAuthProvider imported)
            throw new InvalidOperationException($"The import stopped at {step?.GetType().Name ?? "no step"}.");

        return await provider.GetNextAuthProvider(imported, stopping).ConfigureAwait(false) is { } extra
            ? throw new InvalidOperationException($"The sign-in asks for {extra.GetType().Name} after the import.")
            : imported;
    }

    private async Task LoadChatListsAsync()
    {
        await RunAsync(MainDashboardWorkflow.WorkflowId, () => _orchestrator.StartDashboardAsync(_appState)).ConfigureAwait(false);
        await RunAsync(DialogListWorkflow.WorkflowId, () => _orchestrator.StartDialogScoutingAsync(_appState)).ConfigureAwait(false);
        await RunAsync(GroupListWorkflow.WorkflowId, () => _orchestrator.StartGroupScoutingAsync(_appState)).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<GlobalChatOutcome>> SummarizeAsync()
    {
        var inputs = GlobalPickerInputs.Defaults;
        var rows = new[] { ConversationKind.Private, ConversationKind.Group }
            .SelectMany(kind => inputs.RowsFor(_appState, kind, (_, _) => GlobalSummaryState.None));
        var selections = inputs.Selection.ToSelections(rows);

        await RunAsync(GlobalLoadingWorkflow.WorkflowId, async () =>
        {
            if (!await _orchestrator.StartGlobalLoadingAsync(_appState, selections).ConfigureAwait(false))
                throw new InvalidOperationException("Global statistics has no chats to count.");
        }).ConfigureAwait(false);

        // The run ends well whatever its chats came to.
        var outcomes = _appState.GlobalLoading?.SnapshotOutcomes() ?? [];
        var missed = outcomes.Where(outcome => outcome.Result != GlobalChatResult.Summarized).ToList();
        if (missed.Count > 0)
            throw new InvalidOperationException("Global statistics did not count every chat: "
                + string.Join("; ", missed.Select(outcome => $"{outcome.Name} {outcome.Result} {outcome.Reason}")));
        if (outcomes.Count != selections.Count)
            throw new InvalidOperationException($"Global statistics counted {outcomes.Count} of {selections.Count} chats.");

        return outcomes;
    }

    private async Task RunAsync(string workflowId, Func<Task> start)
    {
        var ended = new TaskCompletionSource<LifeCycleEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Watch(LifeCycleEvent happened)
        {
            if (happened.WorkflowDefinitionId == workflowId && happened is WorkflowCompleted or WorkflowTerminated)
                ended.TrySetResult(happened);
        }

        _workflows.OnLifeCycleEvent += Watch;
        try
        {
            await start().ConfigureAwait(false);
            if (await ended.Task.WaitAsync(WorkflowTimeout, stopping).ConfigureAwait(false) is WorkflowTerminated)
                throw new InvalidOperationException($"The {workflowId} workflow failed: {_appState.DashboardFailure ?? "the log says why"}.");
        }
        finally
        {
            _workflows.OnLifeCycleEvent -= Watch;
        }
    }
}
