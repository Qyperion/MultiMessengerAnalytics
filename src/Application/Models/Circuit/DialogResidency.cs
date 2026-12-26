using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>Keyed by <see cref="ResidencyKeys"/>, so an equal-id group and channel never share an entry.</summary>
/// <remarks>Shared by WorkflowCore threads and the circuit. Values are published immutable, so the lock guards only the
/// collections: keep accessor bodies to the collection operation. Scouting has its own lock.</remarks>
public class DialogResidency
{
    private readonly Lock _lock = new();

    private readonly Dictionary<DialogId, List<MessageChunk>> _messageChunks = [];
    private readonly Dictionary<DialogId, int> _expectedMessageChunks = [];
    private readonly Dictionary<DialogId, int> _expectedNetworkChunks = [];
    private readonly Dictionary<DialogId, DialogAnalysisResult> _statistics = [];
    private readonly Dictionary<DialogId, ChannelAnalysisResult> _channelStatistics = [];

    /// <summary>The domain requires at least one message, so these skip the analysis and show an empty state.</summary>
    private readonly Dictionary<DialogId, EmptyConversationKind> _emptyConversations = [];

    /// <summary>Private dialogs have no entry.</summary>
    private readonly Dictionary<DialogId, DtoChatRoster> _chatRosters = [];

    /// <summary>Only groups the provider named someone of beside the roster.</summary>
    private readonly Dictionary<DialogId, IReadOnlyCollection<DtoUser>> _outsideRosters = [];

    /// <summary>Not the list DTOs: a list refresh or a global run moves those ahead of the loaded snapshot.</summary>
    private readonly Dictionary<DialogId, LoadedCursor> _loadedCursors = [];

    /// <summary>The messages themselves stay with the load until its analysis holds them: whatever is cleared here
    /// meanwhile, the load does not lose them.</summary>
    public void MarkMessagesAssembled(DialogId dialogId)
    {
        lock (_lock)
            _assembledLoads.Add(dialogId);
    }

    public bool HasAssembledMessages(DialogId dialogId)
    {
        lock (_lock)
            return _assembledLoads.Contains(dialogId);
    }

    /// <param name="roster">Null for a private dialog.</param>
    /// <param name="outsideRoster">Whom the group's messages show and its roster lacks.</param>
    public void PublishStatistics(
        DialogId dialogId, DialogAnalysisResult statistics, DtoChatRoster? roster = null, IReadOnlyCollection<DtoUser>? outsideRoster = null)
    {
        lock (_lock)
        {
            _emptyConversations.Remove(dialogId);
            _statistics[dialogId] = statistics;
            if (roster is not null)
                _chatRosters[dialogId] = roster;
            if (outsideRoster is { Count: > 0 })
                _outsideRosters[dialogId] = outsideRoster;
        }
    }

    public DialogAnalysisResult? GetStatistics(DialogId dialogId)
    {
        lock (_lock)
            return _statistics.GetValueOrDefault(dialogId);
    }

    public bool HasStatistics(DialogId dialogId)
    {
        lock (_lock)
            return _statistics.ContainsKey(dialogId);
    }

    public void PublishChannelStatistics(DialogId channelId, ChannelAnalysisResult statistics)
    {
        lock (_lock)
        {
            _emptyConversations.Remove(channelId);
            _channelStatistics[channelId] = statistics;
        }
    }

    public ChannelAnalysisResult? GetChannelStatistics(DialogId channelId)
    {
        lock (_lock)
            return _channelStatistics.GetValueOrDefault(channelId);
    }

    public bool HasChannelStatistics(DialogId channelId)
    {
        lock (_lock)
            return _channelStatistics.ContainsKey(channelId);
    }

    /// <summary>False while another load holds the scratch; only its holder appends to it and releases it.</summary>
    public bool TryClaimMessageChunks(DialogId dialogId)
    {
        lock (_lock)
            return _messageChunks.TryAdd(dialogId, []);
    }

    public void AppendMessageChunk(DialogId dialogId, MessageChunk chunk)
    {
        lock (_lock)
            _messageChunks[dialogId].Add(chunk);
    }

    /// <summary>The live workflow-owned list: its step may enumerate it outside the lock, the circuit must never
    /// mutate it.</summary>
    public IReadOnlyList<MessageChunk>? GetMessageChunks(DialogId dialogId)
    {
        lock (_lock)
            return _messageChunks.GetValueOrDefault(dialogId);
    }

    public int GetLoadedChunkCount(DialogId dialogId)
    {
        lock (_lock)
            return _messageChunks.TryGetValue(dialogId, out var chunks) ? chunks.Count : 0;
    }

    public bool HasMessageChunks(DialogId dialogId)
    {
        lock (_lock)
            return _messageChunks.ContainsKey(dialogId);
    }

    public void SetExpectedChunks(DialogId dialogId, int expectedChunks, int networkChunks)
    {
        lock (_lock)
        {
            _expectedMessageChunks[dialogId] = expectedChunks;
            _expectedNetworkChunks[dialogId] = networkChunks;
        }
    }

    public int GetExpectedChunkCount(DialogId dialogId)
    {
        lock (_lock)
            return _expectedMessageChunks.GetValueOrDefault(dialogId);
    }

    public int GetExpectedNetworkChunkCount(DialogId dialogId)
    {
        lock (_lock)
            return _expectedNetworkChunks.GetValueOrDefault(dialogId);
    }

    public void MarkEmptyConversation(DialogId dialogId, EmptyConversationKind kind)
    {
        lock (_lock)
            _emptyConversations[dialogId] = kind;
    }

    public bool IsEmptyConversation(DialogId dialogId)
    {
        lock (_lock)
            return _emptyConversations.ContainsKey(dialogId);
    }

    /// <summary>Null for a conversation not known to be empty.</summary>
    public EmptyConversationKind? GetEmptyConversationKind(DialogId dialogId)
    {
        lock (_lock)
            return _emptyConversations.TryGetValue(dialogId, out var kind) ? kind : null;
    }

    public DtoChatRoster? GetChatRoster(DialogId dialogId)
    {
        lock (_lock)
            return _chatRosters.GetValueOrDefault(dialogId);
    }

    /// <summary>Everyone the group's service lines can name beside its authors: the roster's people and those outside
    /// it, who are no members and count nowhere.</summary>
    public IReadOnlyCollection<DtoUser> GetNamedPeople(DialogId dialogId)
    {
        DtoChatRoster? roster;
        IReadOnlyCollection<DtoUser>? outside;
        lock (_lock)
        {
            roster = _chatRosters.GetValueOrDefault(dialogId);
            outside = _outsideRosters.GetValueOrDefault(dialogId);
        }

        return [.. roster?.Users ?? [], .. outside ?? []];
    }

    /// <summary>Null while the conversation's first load is still in flight, and once it is evicted or reset.</summary>
    public LoadedCursor? GetLoadedCursor(DialogId dialogId)
    {
        lock (_lock)
            return _loadedCursors.TryGetValue(dialogId, out var cursor) ? cursor : null;
    }

    public void ReleaseChunks(DialogId dialogId)
    {
        lock (_lock)
        {
            _messageChunks.Remove(dialogId);
            _expectedMessageChunks.Remove(dialogId);
            _expectedNetworkChunks.Remove(dialogId);
        }
    }

    // Every reset and eviction drops a marker together with its data, or the next open would find a stale one.
    private readonly HashSet<DialogId> _startedLoads = [];

    // The chunks, whose count shows the progress, are freed once the messages are assembled.
    private readonly HashSet<DialogId> _assembledLoads = [];

    private readonly Dictionary<DialogId, string> _failedLoads = [];

    private readonly Dictionary<DialogId, ProviderWait> _providerWaits = [];

    public void BeginProviderWait(DialogId dialogId, ProviderWait wait)
    {
        lock (_lock)
            _providerWaits[dialogId] = wait;
    }

    public void EndProviderWait(DialogId dialogId)
    {
        lock (_lock)
            _providerWaits.Remove(dialogId);
    }

    /// <summary>The pause the messenger asked the conversation's load to sit out; null while the load does not wait.</summary>
    public ProviderWait? GetProviderWait(DialogId dialogId)
    {
        lock (_lock)
            return _providerWaits.GetValueOrDefault(dialogId);
    }

    public void MarkLoadStarted(DialogId dialogId)
    {
        lock (_lock)
        {
            _startedLoads.Add(dialogId);
            _failedLoads.Remove(dialogId);
        }
    }

    /// <summary>Drops the marker with what the load left, so the next open starts anew.</summary>
    public void RecordLoadFailure(DialogId dialogId, string reason)
    {
        lock (_lock)
        {
            RemoveLoadState(dialogId);
            _failedLoads[dialogId] = reason;
        }
    }

    /// <summary>Why the last load ended without a result; null once another one starts.</summary>
    public string? GetLoadFailure(DialogId dialogId)
    {
        lock (_lock)
            return _failedLoads.GetValueOrDefault(dialogId);
    }

    public bool IsLoadStarted(DialogId dialogId)
    {
        lock (_lock)
            return _startedLoads.Contains(dialogId);
    }

    /// <summary>The chunk scratch of a load still in flight stays: that load releases it itself.</summary>
    public void ClearDialogLoadState(DialogId dialogId)
    {
        lock (_lock)
            RemoveLoadState(dialogId);
    }

    // Caller holds _lock.
    private void RemoveLoadState(DialogId dialogId)
    {
        _statistics.Remove(dialogId);
        _channelStatistics.Remove(dialogId);
        _emptyConversations.Remove(dialogId);
        _chatRosters.Remove(dialogId);
        _outsideRosters.Remove(dialogId);
        _loadedCursors.Remove(dialogId);
        _startedLoads.Remove(dialogId);
        _assembledLoads.Remove(dialogId);
        _providerWaits.Remove(dialogId);
        // A chat loaded anew keeps no place of its earlier load: the end of another load would evict it half-way.
        _loadedDialogOrder.Remove(dialogId);
    }

    /// <summary>For a setting or a time zone that outdates every analysis, with the messages it holds. A load still in
    /// flight sees the change itself (<see cref="Workflows.Steps.CalculateStatisticsStep"/>).</summary>
    public void ClearCalculatedStatistics()
    {
        lock (_lock)
        {
            foreach (var dialogId in _statistics.Keys.Concat(_channelStatistics.Keys).ToList())
                RemoveLoadState(dialogId);
        }
    }

    /// <summary>The current dialog plus the previous one, so flipping back is instant.</summary>
    private const int MaxResidentDialogs = 2;

    // Least-recent first.
    private readonly LinkedList<DialogId> _loadedDialogOrder = [];

    private (object Page, DialogId DialogId)? _open;

    /// <summary>The conversation whose statistics are on screen: loads that end behind it do not evict it.</summary>
    /// <param name="page">Whose hold it is: the page that shows the conversation.</param>
    public void KeepOpen(object page, DialogId dialogId)
    {
        lock (_lock)
            _open = (page, dialogId);
    }

    /// <summary>Leaves another page's hold, one on the same conversation too: the page after this one opens before this one
    /// closes.</summary>
    public void ReleaseOpen(object page)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_open?.Page, page))
                _open = null;
        }
    }

    /// <summary>Call once a dialog finishes loading, never on navigation.</summary>
    public void RegisterLoadedDialogAndEvict(DialogId dialogId, LoadedCursor cursor)
    {
        lock (_lock)
        {
            // A load outdated on its way ends without a result: the next open starts anew.
            if (!_statistics.ContainsKey(dialogId) && !_channelStatistics.ContainsKey(dialogId) && !_emptyConversations.ContainsKey(dialogId))
            {
                RemoveLoadState(dialogId);
                return;
            }

            _loadedCursors[dialogId] = cursor;
            _loadedDialogOrder.Remove(dialogId);
            _loadedDialogOrder.AddLast(dialogId);

            while (_loadedDialogOrder.Count > MaxResidentDialogs)
                RemoveLoadState(_loadedDialogOrder.First(loaded => loaded != _open?.DialogId));
        }
    }
}
