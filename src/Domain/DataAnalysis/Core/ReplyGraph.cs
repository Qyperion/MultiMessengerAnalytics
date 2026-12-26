using MultiMessengerAnalytics.Domain.Models;

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>A duplicated id names its earliest message (of equal dates, the first listed), so reply pairs, credited
/// authors and threads agree on the original.</summary>
internal sealed class ReplyGraph
{
    private readonly Lazy<Dictionary<string, int>> _earliestIndexById;
    private readonly Lazy<IReadOnlyList<ReplyPair>> _pairs;
    private readonly Lazy<ILookup<string, double>> _responseTimesByAuthor;
    private readonly Lazy<IReadOnlyList<ReplyThread>> _threads;

    /// <param name="messages">Chronological inside the pipeline; <see cref="ReplyPair.ReplyIndex"/> points into
    /// it.</param>
    public ReplyGraph(IReadOnlyList<Message> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        Messages = messages;
        _earliestIndexById = new Lazy<Dictionary<string, int>>(BuildEarliestIndexById);
        _pairs = new Lazy<IReadOnlyList<ReplyPair>>(BuildPairs);
        _responseTimesByAuthor = new Lazy<ILookup<string, double>>(() => Pairs.ToLookup(
            pair => Messages[pair.ReplyIndex].FromId,
            pair => pair.ResponseTimeMinutes,
            StringComparer.Ordinal));
        _threads = new Lazy<IReadOnlyList<ReplyThread>>(BuildThreads);
    }

    public IReadOnlyList<Message> Messages { get; }

    public IReadOnlyList<ReplyPair> Pairs => _pairs.Value;

    /// <summary>In minutes, keyed by the replier.</summary>
    public ILookup<string, double> ResponseTimesByAuthor => _responseTimesByAuthor.Value;

    public IReadOnlyList<ReplyThread> Threads => _threads.Value;

    public bool TryGetOriginal(string messageId, [MaybeNullWhen(false)] out Message original)
    {
        if (_earliestIndexById.Value.TryGetValue(messageId, out var index))
        {
            original = Messages[index];
            return true;
        }

        original = null;
        return false;
    }

    /// <summary>The one rule every reply count shares: a reply between two different participants, credited to the
    /// earliest message of the id it answers.</summary>
    public bool TryGetRepliedMessage(
        Message reply, IReadOnlySet<string> participantIds, [MaybeNullWhen(false)] out Message original)
    {
        if (!string.IsNullOrEmpty(reply.ReplyToMessageId)
            && reply.IsAuthored && participantIds.Contains(reply.FromId)
            && TryGetOriginal(reply.ReplyToMessageId, out var candidate)
            && candidate.IsAuthored && participantIds.Contains(candidate.FromId)
            && candidate.FromId != reply.FromId)
        {
            original = candidate;
            return true;
        }

        original = null;
        return false;
    }

    public bool TryGetRepliedParticipant(
        Message reply, IReadOnlySet<string> participantIds, [MaybeNullWhen(false)] out string repliedToId)
    {
        if (TryGetRepliedMessage(reply, participantIds, out var original))
        {
            repliedToId = original.FromId;
            return true;
        }

        repliedToId = null;
        return false;
    }

    private Dictionary<string, int> BuildEarliestIndexById()
    {
        var earliestIndexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Messages.Count; i++)
        {
            var id = Messages[i].MessageId;
            if (string.IsNullOrEmpty(id))
                continue;
            if (!earliestIndexById.TryGetValue(id, out var existing) || Messages[i].Date < Messages[existing].Date)
                earliestIndexById[id] = i;
        }

        return earliestIndexById;
    }

    private List<ReplyPair> BuildPairs()
    {
        var earliestIndexById = _earliestIndexById.Value;
        var pairs = new List<ReplyPair>();
        for (int i = 0; i < Messages.Count; i++)
        {
            var replyTo = Messages[i].ReplyToMessageId;
            if (string.IsNullOrEmpty(replyTo))
                continue;
            if (!earliestIndexById.TryGetValue(replyTo, out var originalIndex))
                continue;

            double minutes = (Messages[i].Date - Messages[originalIndex].Date).TotalMinutes;
            if (minutes > 0)
                pairs.Add(new ReplyPair(i, minutes));
        }

        return pairs;
    }

    private List<ReplyThread> BuildThreads()
    {
        var replyIdsByParentId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var message in Messages)
        {
            if (string.IsNullOrEmpty(message.ReplyToMessageId) || string.IsNullOrEmpty(message.MessageId))
                continue;

            ref var replyIds = ref CollectionsMarshal.GetValueRefOrAddDefault(replyIdsByParentId, message.ReplyToMessageId, out _);
            (replyIds ??= []).Add(message.MessageId);
        }

        var threads = new List<ReplyThread>();
        var threadedIds = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<string>();

        foreach (var message in Messages)
        {
            if (string.IsNullOrEmpty(message.MessageId) || threadedIds.Contains(message.MessageId))
                continue;

            var root = WalkUp(message);

            if (!replyIdsByParentId.ContainsKey(root.MessageId))
            {
                threadedIds.Add(root.MessageId);
                continue;
            }

            var threadIds = CollectThread(root.MessageId, replyIdsByParentId, pending);
            threadedIds.UnionWith(threadIds);
            if (threadIds.Count > 1)
                threads.Add(new ReplyThread(root, threadIds));
        }

        return threads;
    }

    // Stops below the first id seen twice, so a reply cycle ends the walk instead of looping.
    private Message WalkUp(Message message)
    {
        var current = message;
        HashSet<string>? walkedIds = null;
        while (!string.IsNullOrEmpty(current.ReplyToMessageId)
               && TryGetOriginal(current.ReplyToMessageId, out var parent)
               && (walkedIds ??= new HashSet<string>(StringComparer.Ordinal) { message.MessageId }).Add(parent.MessageId))
        {
            current = parent;
        }

        return current;
    }

    private static HashSet<string> CollectThread(
        string rootId, Dictionary<string, List<string>> replyIdsByParentId, Queue<string> pending)
    {
        var threadIds = new HashSet<string>(StringComparer.Ordinal) { rootId };
        pending.Enqueue(rootId);

        while (pending.TryDequeue(out var id))
        {
            if (!replyIdsByParentId.TryGetValue(id, out var replyIds))
                continue;
            foreach (var replyId in replyIds)
                if (threadIds.Add(replyId))
                    pending.Enqueue(replyId);
        }

        return threadIds;
    }
}
