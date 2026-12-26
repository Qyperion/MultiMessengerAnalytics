using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <summary>Takes one chat's messages as they are read and keeps only what the whole chat is needed for: who took
/// part, what was pinned, which members the membership actions meant.</summary>
internal sealed class TelegramExportChatAssembler
{
    private readonly TelegramExportChatHeader _header;
    private readonly TelegramExportChatType _type;
    private readonly TelegramExportMessageMapper _mapper;

    private readonly HashSet<string> _seenMessageIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _participantNames = new(StringComparer.Ordinal);
    private readonly List<string> _participantIds = [];
    private readonly Dictionary<string, int> _messagesByParticipant = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pinnedMessageIds = new(StringComparer.Ordinal);
    private readonly List<MembershipEvent> _membershipEvents = [];

    // A supergroup's admin may write as the group itself, and anyone as a channel of theirs: authors, but no members.
    private readonly Dictionary<string, string?> _chatAuthorNames = new(StringComparer.Ordinal);
    private bool _hasLineOfNoUser;

    // The export numbers a supergroup's messages from before its upgrade, when the group had another id, below zero.
    private bool _hasMessagesFromBeforeUpgrade;

    private long _lastMessageNumber = long.MinValue;
    private string? _lastMessageId;
    private DateTime? _lastMessageDate;

    public TelegramExportChatAssembler(TelegramExportChatHeader header, TelegramExportChatType type, long chatId, TelegramExportDiagnostics diagnostics)
    {
        _header = header;
        _type = type;
        ChatId = chatId.ToString(CultureInfo.InvariantCulture);
        _mapper = new TelegramExportMessageMapper(type, ChatId, diagnostics);
    }

    public string ChatId { get; }

    public ConversationKind Kind => _type switch
    {
        TelegramExportChatType.Group or TelegramExportChatType.Supergroup => ConversationKind.Group,
        TelegramExportChatType.Channel => ConversationKind.Channel,
        _ => ConversationKind.Private,
    };

    public bool IsWithOnePerson => _type is TelegramExportChatType.Personal or TelegramExportChatType.Bot;

    public bool IsSavedMessages => _type == TelegramExportChatType.SavedMessages;

    public bool IsSupergroup => _type == TelegramExportChatType.Supergroup;

    /// <summary>Known as soon as the messages read so far name more members than the app analyzes in a group.</summary>
    public bool IsLargeGroup => _type.IsGroup && _participantIds.Count > ProviderLimits.MaxGroupMembers;

    /// <summary>Whether no one but the user left a line in it, a message or an action.</summary>
    public bool HoldsOnlyLinesOf(string userId) => !_hasLineOfNoUser && _participantIds is [var only] && only == userId;

    public IReadOnlyList<string> ParticipantIds => _participantIds;

    public DateTime? LastMessageDate => _lastMessageDate;

    public string? NameOf(string userId) => _participantNames.GetValueOrDefault(userId);

    /// <returns><see langword="null"/> for a message that is unusable or repeats an id already taken.</returns>
    public DtoMessage? Add(JsonElement message)
    {
        if (_mapper.Map(message) is not { } mapped)
            return null;

        var dto = mapped.Message;
        if (!_seenMessageIds.Add(dto.MessageId))
            return null;

        RememberParticipant(mapped.AuthorUserId, mapped.AuthorName);
        if (mapped.AuthorUserId.Length == 0)
            RememberChatAuthor(dto, mapped.AuthorName);

        if (dto.ServiceEvent is { Kind: DtoServiceEventKind.Pinned, TargetMessageId: { } pinnedMessageId })
            _pinnedMessageIds.Add(pinnedMessageId);

        if (mapped.MemberNames is { } memberNames)
            _membershipEvents.Add(new MembershipEvent(dto.MessageId, memberNames, mapped.AuthorUserId, mapped.AuthorName));

        var messageNumber = long.Parse(dto.MessageId, CultureInfo.InvariantCulture);
        _hasMessagesFromBeforeUpgrade |= IsSupergroup && messageNumber < 0;
        if (messageNumber > _lastMessageNumber)
        {
            _lastMessageNumber = messageNumber;
            _lastMessageId = dto.MessageId;
            _lastMessageDate = dto.Date;
        }

        return dto;
    }

    public ExportConversation Complete(DtoUser? owner)
    {
        // The export names a deleted account nowhere; left out of the roster, it reads "Deleted Account" as it does
        // in a live session.
        var participants = _participantIds
            .Where(id => !string.IsNullOrEmpty(_participantNames[id]))
            .Select(id => UserOf(id, _participantNames[id], isBot: _type == TelegramExportChatType.Bot && id == ChatId))
            .Concat(_chatAuthorNames.Select(author => UserOf(author.Key, author.Value, isBot: false)))
            .ToList();

        return new ExportConversation
        {
            Kind = Kind,
            Id = ChatId,
            Dialog = Kind == ConversationKind.Private ? ToDialog(owner) : null,
            Chat = Kind == ConversationKind.Group ? ToChat() : null,
            Channel = Kind == ConversationKind.Channel ? ToChannel() : null,
            Participants = participants,
            MessagesByParticipant = _messagesByParticipant,
            Patches = new ExportMessagePatches(_pinnedMessageIds, ResolveMembers()),
            IsUpgradedGroup = _hasMessagesFromBeforeUpgrade,
        };
    }

    private void RememberParticipant(string userId, string? name)
    {
        if (userId.Length == 0)
            return;

        _messagesByParticipant[userId] = _messagesByParticipant.GetValueOrDefault(userId) + 1;
        if (!_participantNames.TryGetValue(userId, out var knownName))
        {
            _participantIds.Add(userId);
            _participantNames[userId] = name;
        }
        else if (!string.IsNullOrEmpty(name) && !string.Equals(name, knownName, StringComparison.Ordinal))
        {
            _participantNames[userId] = name;
        }
    }

    private void RememberChatAuthor(DtoMessage message, string? name)
    {
        _hasLineOfNoUser = true;
        var authorId = message.FromId.Length > 0 ? message.FromId : message.ServiceAction?.ActorUserId;
        if (_type.IsGroup && !string.IsNullOrEmpty(authorId) && !string.IsNullOrEmpty(name))
            _chatAuthorNames[authorId] = name;
    }

    // A name maps to an id only when exactly one participant of this chat carries it; the acting member is known by
    // id whatever the name. A name that maps to no one stays as an empty id: an empty list would read as the actor
    // joining or leaving themself.
    private Dictionary<string, IReadOnlyList<string>> ResolveMembers()
    {
        var idsByName = _participantNames
            .Where(pair => !string.IsNullOrEmpty(pair.Value))
            .GroupBy(pair => pair.Value!, pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var resolved = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var membership in _membershipEvents)
        {
            var userIds = new List<string>();
            foreach (var name in membership.MemberNames)
            {
                string? userId = null;
                if (name is not null && membership.ActorUserId.Length > 0 && string.Equals(name, membership.ActorName, StringComparison.Ordinal))
                    userId = membership.ActorUserId;
                else if (name is not null && idsByName.TryGetValue(name, out var candidates) && candidates.Count == 1)
                    userId = candidates[0];

                userId ??= UnknownMemberId;
                if (!userIds.Contains(userId, StringComparer.Ordinal))
                    userIds.Add(userId);
            }

            if (userIds.Count > 0)
                resolved[membership.MessageId] = userIds;
        }

        return resolved;
    }

    private DtoDialog ToDialog(DtoUser? owner)
    {
        var recipient = IsSavedMessages && owner is not null && owner.Id.Id == ChatId
            ? owner
            : UserOf(ChatId, _header.Name ?? NameOf(ChatId), isBot: _type == TelegramExportChatType.Bot);

        return new DtoDialog
        {
            Id = new DialogId { Id = ChatId },
            Recipient = recipient,
            MessagesCount = _seenMessageIds.Count,
            LastMessageId = _lastMessageId,
            LastMessageDate = _lastMessageDate,
        };
    }

    private DtoChat ToChat() => new()
    {
        Id = ChatId,
        Title = _header.Name ?? string.Empty,
        MembersCount = _participantIds.Count,
        MessagesCount = _seenMessageIds.Count,
        LastMessageId = _lastMessageId,
        LastMessageDate = _lastMessageDate,
    };

    private DtoChannel ToChannel() => new()
    {
        Id = ChatId,
        Title = _header.Name ?? string.Empty,
        MessagesCount = _seenMessageIds.Count,
        LastMessageId = _lastMessageId,
        LastMessageDate = _lastMessageDate,
    };

    internal static DtoUser UserOf(string id, string? displayName, bool isBot) => ExportUsers.OfDisplayName(id, displayName) with { IsBot = isBot };

    private const string UnknownMemberId = "";

    private sealed record MembershipEvent(string MessageId, string?[] MemberNames, string ActorUserId, string? ActorName);
}
