using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;

namespace MultiMessengerAnalytics.TestData.Live;

/// <summary>One chat of a <see cref="LiveAccount"/>. Its lines go by ids that count from 1 in the order of its history,
/// so they grow with time and a line added at its end keeps the ids before it.</summary>
public sealed class LiveChat
{
    private const long AccessHashFactor = 104729;

    private readonly Dictionary<Message, long> _messageIds = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<Message> _pinned = new(ReferenceEqualityComparer.Instance);
    private readonly LivePeople _people;

    internal LiveChat(Chat source, LivePeople people)
    {
        Source = source;
        _people = people;
        Kind = source.Kind switch
        {
            ChatKind.Group or ChatKind.Community => ConversationKind.Group,
            ChatKind.Channel => ConversationKind.Channel,
            _ => ConversationKind.Private,
        };
        Id = Kind == ConversationKind.Private ? people.UserIdOf(people.PartnerOf(source)) : LiveAccount.Text(source.Id);
        for (var index = 0; index < source.History.Count; index++)
        {
            switch (source.History[index])
            {
                case Message message:
                    _messageIds[message] = index + 1L;
                    break;
                case Pin pin:
                    _pinned.Add(pin.Pinned);
                    break;
            }
        }
    }

    public Chat Source { get; }

    public ConversationKind Kind { get; }

    /// <summary>Of a chat with one person, that person's id as the account sees it.</summary>
    public string Id { get; }

    public int Count => Source.History.Count;

    public string NewestMessageId => LiveAccount.Text(Count);

    public DtoInputPeer Peer => Kind switch
    {
        ConversationKind.Private => new DtoInputPeer { Id = Id, PeerType = DtoInputPeerType.User, AccessHash = Recipient().AccessHash },
        ConversationKind.Group => Group().InputPeer,
        _ => new DtoInputPeer { Id = Id, PeerType = DtoInputPeerType.Channel, AccessHash = ChannelAccessHash },
    };

    private string ChannelAccessHash => LiveAccount.Text(Source.Id * AccessHashFactor);

    /// <summary>The line of the history with this id; null for an id the chat does not hold.</summary>
    public Entry? EntryOf(string messageId) =>
        long.TryParse(messageId, CultureInfo.InvariantCulture, out var id) && id >= 1 && id <= Count ? Source.History[(int)id - 1] : null;

    public DtoMessage MessageAt(int index) => LiveMessages.Map(this, Source.History[index], index + 1L);

    /// <summary>A page as <see cref="IDataProvider.GetRequestedMessages"/> serves it: of the lines not above
    /// <paramref name="lastMessageId"/> and above <paramref name="minMessageId"/>, at most
    /// <see cref="ProviderLimits.MessagePageSize"/>, <paramref name="offset"/> down from the newest, newest first.</summary>
    public IReadOnlyList<DtoMessage> Page(string? lastMessageId, int offset, string? minMessageId)
    {
        var top = long.TryParse(lastMessageId, CultureInfo.InvariantCulture, out var last) ? Math.Min(last, Count) : Count;
        var bottom = long.TryParse(minMessageId, CultureInfo.InvariantCulture, out var min) ? Math.Max(min, 0) : 0;
        var first = top - Math.Max(offset, 0);
        var count = Math.Clamp(first - bottom, 0, ProviderLimits.MessagePageSize);
        return [.. Enumerable.Range(0, (int)count).Select(step => MessageAt((int)(first - step) - 1))];
    }

    public DtoMessagesContainer Newest() => new()
    {
        Count = Count,
        Messages = Count == 0 ? [] : [MessageAt(Count - 1)],
    };

    public DtoDialog Dialog()
    {
        var newest = Count == 0 ? null : MessageAt(Count - 1);
        return new DtoDialog
        {
            Id = Id,
            Recipient = Recipient(),
            LastMessageId = newest?.MessageId,
            LastMessageDate = newest?.Date,
        };
    }

    /// <summary>As a live list gives a group: the date of its newest line, without its id or a count.</summary>
    public DtoChat Group() => new()
    {
        Id = Id,
        Title = Source.Name,
        MembersCount = Source.Roster.Count > 0 ? Source.Roster.Count : Source.Members.Count,
        LastMessageDate = Count == 0 ? null : Source.History[^1].AtUtc,
        AccessHash = Source.Kind == ChatKind.Community ? ChannelAccessHash : null,
    };

    public DtoChannel Channel()
    {
        var newest = Count == 0 ? null : MessageAt(Count - 1);
        return new DtoChannel
        {
            Id = Id,
            AccessHash = ChannelAccessHash,
            Title = Source.Name,
            Username = string.Concat(Source.Name.ToLowerInvariant().Select(character => char.IsAsciiLetterOrDigit(character) ? character : '_')),
            SubscribersCount = Source.Messages.Select(message => message.Counters?.Views ?? 0).DefaultIfEmpty().Max() + Source.Members.Count,
            LastMessageId = newest?.MessageId,
            LastMessageDate = newest?.Date,
        };
    }

    /// <summary>A group's member list with ranks, join dates and who added whom; those who have left are not on it.</summary>
    public DtoChatRoster Roster()
    {
        IReadOnlyList<RosterPlace> places = Source.Roster.Count > 0
            ? Source.Roster
            : [.. Source.Members.Select(member => new RosterPlace(member, MemberRank.Member, JoinedAtUtc: null, AddedBy: null))];
        return new DtoChatRoster
        {
            Users = [.. places.Select(place => _people.UserOf(place.Person))],
            Participants = [.. places.Select(place => new DtoChatParticipant
            {
                UserId = _people.UserIdOf(place.Person),
                InviterUserId = place.AddedBy is { } addedBy ? _people.UserIdOf(addedBy) : null,
                JoinedDate = place.JoinedAtUtc,
                Rank = place.Rank switch
                {
                    MemberRank.Creator => DtoChatParticipantRank.Creator,
                    MemberRank.Admin => DtoChatParticipantRank.Admin,
                    _ => DtoChatParticipantRank.Member,
                },
            })],
        };
    }

    /// <summary>Everyone a reaction to the message names; none for a line that is not a message.</summary>
    public IReadOnlyList<DtoMessageReactor> ReactorsOf(string messageId) => EntryOf(messageId) is Message message
        ? [.. message.Reactions.SelectMany(reaction => reaction.By.Select(person =>
            new DtoMessageReactor(LiveMessages.EmojiOf(reaction), reaction.CustomEmojiId is not null, _people.UserIdOf(person))))]
        : [];

    /// <summary>Null for a line that is not a post with counters.</summary>
    public DtoMessageCounters? CountersOf(string messageId) => EntryOf(messageId) is Message { Counters: { } counters }
        ? new DtoMessageCounters(messageId, counters.Views, counters.Forwards, counters.Comments)
        : null;

    internal LivePeople People => _people;

    internal long IdOf(Message message) =>
        _messageIds.TryGetValue(message, out var id) ? id : throw new InvalidOperationException("A message answers or pins one this chat does not hold.");

    internal bool IsPinned(Message message) => _pinned.Contains(message);

    private DtoUser Recipient() => _people.UserOf(_people.PartnerOf(Source));
}
