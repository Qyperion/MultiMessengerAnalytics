using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>Handed to WorkflowCore as the workflow <c>Data</c>: a step and the circuit share one live object.</summary>
/// <remarks>
/// <see cref="Lock"/> guards the scouting collections at each call site; the dialog-loading ones are guarded inside
/// <see cref="DialogResidency"/>. Never hold <see cref="Lock"/> across I/O or <c>StateHasChangedSafe</c>.
/// </remarks>
public class ScopedAppState : IAppStateData
{
    ScopedAppState IAppStateData.AppState => this;

    public CircuitNotifier Notifier { get; } = new();
    public DialogResidency Residency { get; } = new();
    public CircuitServices Services { get; } = new();

    // default!: set by the post-auth bootstrap, non-null for the rest of the circuit.
    public UserPrincipal UserPrincipal { get; set; } = default!;
    internal readonly Lock Lock = new();

    // UTC: this is the WaitFor effectiveDate, which WorkflowCore compares against published events' UTC EventTime.
    public DateTime CreationTime { get; } = DateTime.UtcNow;

    // default!, as the user below: set by the post-auth bootstrap (MainLayout), non-null for the rest of the circuit.
    public string SessionId { get; set; } = default!;

    /// <summary>The key of the event that tells this circuit's workflows its lists are in. The session is no such key: every
    /// tab of the account shares it, and a reload whose lists are still on their way would be let go by the event of the page
    /// before it.</summary>
    public string CircuitId { get; } = Guid.NewGuid().ToString();

    public UserSettings Settings { get; set; }

    /// <summary>The one place a step or page decides whether to read or write the app's cache: a provider whose
    /// history is already on this computer gets none, whatever the settings say.</summary>
    public bool Caches(UserSettings part) => Services.Has(ProviderCapabilities.RemoteHistory) && Settings.Caches(part);

    /// <summary>The session's cache where <see cref="Caches"/> lets this part be kept; null where it does not, and while the
    /// post-auth cache has not arrived.</summary>
    public ICacheService? CacheFor(UserSettings part) => Caches(part) ? Services.CacheService : null;

    public StatisticsSettings StatisticsSettings { get; set; } = StatisticsSettings.Default;

    /// <summary>The user's statistics settings and what the session's provider tells at most: a chat's analysis narrows
    /// it to what the chat carries (<see cref="AnalysisConfigurationOf(ConversationDescriptor)"/>).</summary>
    public StatisticsConfiguration AnalysisConfiguration =>
        StatisticsSettings.ToConfiguration().WithSource(Services.KnownData, Services.MediaTypes);

    /// <summary>What an analysis of this chat is computed under.</summary>
    public StatisticsConfiguration AnalysisConfigurationOf(ConversationDescriptor conversation) =>
        AnalysisConfigurationOf(conversation, AnalysisConfiguration);

    /// <summary>The same under an <see cref="AnalysisConfiguration"/> taken earlier: a Global run keeps the one it started
    /// with.</summary>
    public StatisticsConfiguration AnalysisConfigurationOf(ConversationDescriptor conversation, StatisticsConfiguration sessionConfiguration) =>
        sessionConfiguration with { KnownData = Services.KnownDataOf(conversation.Data) };

    public DtoUser User { get; set; } = default!;

    /// <summary>Null before sign-in and for an imported export that counts no author as the user's own: then nothing
    /// is the user's — no Global summary, no Wrapped, no message on the owner's side.</summary>
    public string? OwnerUserId => User?.Id?.Id is { Length: > 0 } ownerId ? ownerId : null;

    public DtoChat[] Chats { get; set; } = [];
    public DtoDialog[] Dialogs { get; set; } = [];

    // Never merged into Chats: a chat id and a channel id can share a raw number.
    public DtoChannel[] Channels { get; set; } = [];

    /// <summary>Null while loading.</summary>
    public DateTime? ConversationsFetchedAtUtc { get; set; }

    /// <summary>Why the account and its conversation list did not load; null once they are asked for again.</summary>
    public string? DashboardFailure { get; set; }

    /// <summary>An empty array alone cannot tell "still loading" from "no conversations".</summary>
    public bool IsConversationListLoaded { get; set; }

    public LinkedList<DtoDialog> DialogScoutingQueue { get; } = [];

    public ISet<DialogId> LoadedPhotoDialogIds { get; } = new HashSet<DialogId>();
    public ISet<DialogId> FailedPhotoDialogIds { get; } = new HashSet<DialogId>();

    // Apart from the private sets: chat ids vs user ids. "Resolved" includes "confirmed has no photo".
    public ISet<DialogId> LoadedGroupPhotoIds { get; } = new HashSet<DialogId>();
    public ISet<DialogId> FailedGroupPhotoIds { get; } = new HashSet<DialogId>();
    public ISet<DialogId> LoadedChannelPhotoIds { get; } = new HashSet<DialogId>();
    public ISet<DialogId> FailedChannelPhotoIds { get; } = new HashSet<DialogId>();

    public IEnumerable<ConversationDescriptor> AllConversations =>
        Dialogs.Select(ConversationDescriptor.FromDialog)
            .Concat(Chats.Select(ConversationDescriptor.FromChat));

    /// <summary><see cref="AllConversations"/> by kind and id; of an id listed twice, the first.</summary>
    public IReadOnlyDictionary<(ConversationKind Kind, DialogId Id), ConversationDescriptor> AllConversationsById() =>
        AllConversations
            .GroupBy(conversation => (conversation.Kind, conversation.Id))
            .ToDictionary(group => group.Key, group => group.First());

    /// <summary>Null while the session's lists do not hold it. A channel is looked for among the channels, which
    /// <see cref="AllConversations"/> leaves out.</summary>
    public ConversationDescriptor? FindConversation(ConversationKind kind, string id)
    {
        if (kind == ConversationKind.Channel)
            return Channels.FirstOrDefault(channel => channel.Id == id) is { } found ? ConversationDescriptor.FromChannel(found) : null;

        return AllConversations.FirstOrDefault(conversation => conversation.Kind == kind && conversation.Id == id);
    }

    // Read and written on the circuit only: no step touches a list's view.
    private readonly Dictionary<ConversationKinds, ConversationListView> _listViews = [];

    public ConversationListView ListView(DialogListLink list)
    {
        if (!_listViews.TryGetValue(list.Kind, out var view))
            _listViews[list.Kind] = view = new ConversationListView();

        return view;
    }

    // Marked on the circuit thread, read and forgotten on a WorkflowCore thread: touch only under its own lock.
    private readonly HashSet<string> _startedWorkflows = [];

    public void MarkWorkflowStarted(string workflowId)
    {
        lock (_startedWorkflows)
            _startedWorkflows.Add(workflowId);
    }

    public void ForgetWorkflowStarted(string workflowId)
    {
        lock (_startedWorkflows)
            _startedWorkflows.Remove(workflowId);
    }

    public bool IsWorkflowStarted(string workflowId)
    {
        lock (_startedWorkflows)
            return _startedWorkflows.Contains(workflowId);
    }

    /// <summary>The queue empties up front, so this flag, not the queue size, tells whether scouting runs.</summary>
    public bool IsScouting { get; set; }

    /// <summary>Kept apart from <see cref="IsScouting"/>: a shared flag would show the groups panel "loading" during
    /// the dialog scout.</summary>
    public bool IsGroupScouting { get; set; }

    public bool IsChannelScouting { get; set; }

    /// <summary>Raised before the list refresh is scheduled, lowered by its last step: a scout started meanwhile would
    /// write into the retired conversation arrays.</summary>
    public bool IsRefreshingConversations { get; set; }

    public bool IsAnyScoutingInProgress => IsScouting || IsGroupScouting || IsChannelScouting;

    /// <summary>Whether a chat without a count may still get one: a scout runs or waits for its queue, or a refresh brings
    /// new lists. After that it stays without, as its messenger did not answer.</summary>
    public bool IsCountingMessages
    {
        get
        {
            lock (Lock)
                return IsRefreshingConversations || IsAnyScoutingInProgress || DialogScoutingQueue.Count > 0;
        }
    }

    /// <summary>Assigned before the workflow is scheduled, so its <c>IsRunning</c> doubles as the one-run-per-circuit
    /// guard.</summary>
    public GlobalLoadingProgress? GlobalLoading { get; set; }
}
