using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <param name="Aci">As <see cref="SignalPeople.AciOf"/> writes it.</param>
internal readonly record struct SignalGroupMember(string Aci, DtoChatParticipantRank Rank);

/// <summary>One chat of the export while the file is read: its messages come mixed with every other chat's, so all of
/// it stays open to the file's end. What it holds grows with its messages only by the keys a reply or a pin finds its
/// message by.</summary>
/// <param name="partner">Of a chat with one person, the person; of the chat with oneself, the account.</param>
internal sealed class SignalChat(ExportChatShape shape, string conversationId, string title, DtoUser? partner, IReadOnlyList<SignalGroupMember> members)
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> NoAffectedUsers = new Dictionary<string, IReadOnlyList<string>>();

    private readonly HashSet<(ulong Author, long SentMs)> _sent = [];
    private readonly Dictionary<(ulong Author, long SentMs), long> _shiftedIds = [];
    private readonly List<DtoUser> _participants = [];
    private readonly Dictionary<string, int> _messagesByParticipant = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pinnedIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (DateTime Date, string? InviterUserId)> _joins = new(StringComparer.Ordinal);
    private readonly List<SignalDraft> _heldLines = [];
    private readonly ExportMessageIds _ids = new();

    public ExportChatShape Shape => shape;

    public ConversationKind ConversationKind => shape == ExportChatShape.Group ? ConversationKind.Group : ConversationKind.Private;

    public string ConversationId => conversationId;

    public string Title => title;

    public DtoUser? Partner => partner;

    /// <summary>Opened at the chat's first message kept, so a chat without one never becomes a chat of the corpus.</summary>
    public IExportConversationSink? Sink { get; set; }

    public int MessagesCount { get; private set; }

    public DateTime? LastMessageDate { get; private set; }

    /// <summary>The export has no message ids, and its messages stand in the order the device stored them, not always
    /// the order they were sent in.</summary>
    public long NextId(long sentMs) => _ids.Next(sentMs);

    /// <summary>Signal finds a message by its author and the time it was first sent; only an id that is not that time's
    /// own is kept, the rest are worked out again.</summary>
    public void Remember(ulong authorRecipientId, long sentMs, long messageId)
    {
        var key = (authorRecipientId, sentMs);
        if (_sent.Add(key) && messageId != ExportMessageIds.OfMoment(sentMs))
            _shiftedIds[key] = messageId;
    }

    /// <returns><see langword="null"/> when no message of the chat read so far is the one.</returns>
    public long? Find(ulong authorRecipientId, long sentMs)
    {
        var key = (authorRecipientId, sentMs);
        if (!_sent.Contains(key))
            return null;

        return _shiftedIds.TryGetValue(key, out var id) ? id : ExportMessageIds.OfMoment(sentMs);
    }

    public void Pin(long messageId) => _pinnedIds.Add(messageId.ToString(CultureInfo.InvariantCulture));

    /// <summary>A group's event or the trace of a deleted message that came before the chat's first message waits for it,
    /// so a chat of nothing else stays a chat without messages.</summary>
    public void Hold(SignalDraft line) => _heldLines.Add(line);

    /// <returns>The lines held, oldest first; none are held after.</returns>
    public List<SignalDraft> TakeHeld()
    {
        List<SignalDraft> held = [.. _heldLines];
        _heldLines.Clear();
        return held;
    }

    /// <summary>The latest time the member joined, as the history shows it.</summary>
    public void NoteJoin(string userId, DateTime date, string? inviterUserId) => _joins[userId] = (date, inviterUserId);

    /// <summary>A message kept, and who wrote it or took the action it records.</summary>
    public void Count(DtoMessage message, DtoUser? credited)
    {
        MessagesCount++;
        if (LastMessageDate is not { } last || message.Date > last)
            LastMessageDate = message.Date;

        if (credited is null)
            return;

        var userId = credited.Id.Id;
        if (!_messagesByParticipant.TryGetValue(userId, out var count))
            _participants.Add(credited);

        _messagesByParticipant[userId] = count + 1;
    }

    public ExportConversation ToConversation(SignalPeople people)
    {
        var participants = ParticipantsOf(people);
        var end = new ExportChatEnd(MessagesCount, MessagesCount > 0 ? _ids.Last.ToString(CultureInfo.InvariantCulture) : null, LastMessageDate);
        var conversation = shape == ExportChatShape.Group
            ? ExportConversation.Group(conversationId, title, members.Count, participants, _messagesByParticipant, end) with
            {
                Roster = RosterOf(people, participants),
            }
            : ExportConversation.Private(conversationId, partner, participants, _messagesByParticipant, end);
        return conversation with { Patches = new ExportMessagePatches(_pinnedIds, NoAffectedUsers) };
    }

    // A chat with one person is between the two of them whoever wrote; a group's are those who wrote or acted.
    private List<DtoUser> ParticipantsOf(SignalPeople people)
    {
        if (shape == ExportChatShape.Group)
            return _participants;

        List<DtoUser> pair = shape == ExportChatShape.WithSelf || partner is null ? [people.Owner] : [partner, people.Owner];
        var pairIds = pair.Select(user => user.Id.Id).ToHashSet(StringComparer.Ordinal);
        return [.. pair, .. _participants.Where(user => !pairIds.Contains(user.Id.Id))];
    }

    // Everyone the group lists now, with their ranks and, when the history holds it, when they last joined and who added
    // them; the people who wrote but are no longer in it follow, so their names stay known.
    private DtoChatRoster RosterOf(SignalPeople people, List<DtoUser> participants)
    {
        var users = new List<DtoUser>();
        var places = new List<DtoChatParticipant>();
        var userIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            var user = people.MemberOf(member.Aci);
            if (!userIds.Add(user.Id.Id))
                continue;

            users.Add(user);
            var joined = _joins.TryGetValue(user.Id.Id, out var join) ? join : default;
            places.Add(new DtoChatParticipant
            {
                UserId = user.Id.Id,
                Rank = member.Rank,
                JoinedDate = joined.Date == default ? null : joined.Date,
                InviterUserId = joined.InviterUserId,
            });
        }

        users.AddRange(participants.Where(user => userIds.Add(user.Id.Id)));
        return new DtoChatRoster { Users = users, Participants = places };
    }
}
