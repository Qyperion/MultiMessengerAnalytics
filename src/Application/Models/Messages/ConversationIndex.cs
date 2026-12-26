using MultiMessengerAnalytics.Domain.Models;

using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.Application.Models.Messages;

/// <summary>The messages in the order of the analysis that shows them (<see cref="MessageOrder"/>).</summary>
public sealed class ConversationIndex
{
    private static readonly ConditionalWeakTable<IReadOnlyCollection<Message>, ConversationIndex> Indexes = [];

    private readonly Message[] _ordered;
    private readonly Dictionary<string, int> _positions;

    private ConversationIndex(IReadOnlyCollection<Message> messages)
    {
        _ordered = messages.InSentOrder().ToArray();

        _positions = new Dictionary<string, int>(_ordered.Length, StringComparer.Ordinal);
        for (int position = 0; position < _ordered.Length; position++)
            _positions.TryAdd(_ordered[position].MessageId, position);
    }

    /// <summary>Keyed by reference: an analysis keeps its message collection for life.</summary>
    public static ConversationIndex Of(IReadOnlyCollection<Message> messages) =>
        Indexes.GetValue(messages, static collection => new ConversationIndex(collection));

    public int Count => _ordered.Length;

    public Message this[int position] => _ordered[position];

    public int? PositionOf(string messageId) => _positions.TryGetValue(messageId, out var position) ? position : null;

    public Message? Find(string messageId) => PositionOf(messageId) is { } position ? _ordered[position] : null;
}
