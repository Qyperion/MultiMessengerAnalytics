using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <summary>Ids by display name within one chat: the partner of a chat with one person takes the chat's id, so two
/// partners of the same name stay apart; everyone else, the owner included, takes the id of their name.</summary>
internal sealed class MetaChatPeople
{
    private readonly MetaChatRoles _roles;
    private readonly IReadOnlySet<string> _ownLineSenders;
    private readonly Dictionary<string, string> _idsByName = new(StringComparer.Ordinal);
    private readonly HashSet<string> _userIds = new(StringComparer.Ordinal);
    private readonly List<DtoUser> _users = [];

    /// <param name="ownLineSenders">Those who sent the owner's line about an attachment.</param>
    public MetaChatPeople(IEnumerable<string> participants, MetaChatRoles roles, IReadOnlySet<string> ownLineSenders)
    {
        _roles = roles;
        _ownLineSenders = ownLineSenders;
        foreach (var name in participants)
        {
            var id = string.Equals(name, roles.PartnerName, StringComparison.Ordinal) ? roles.ConversationId : MetaPeople.IdOf(name);
            Add(name, id);
        }
    }

    /// <summary>The participants as listed, then the authors they do not list.</summary>
    public IReadOnlyList<DtoUser> Users => _users;

    /// <summary>Those who sent the owner's line about an attachment, which no one else's message carries.</summary>
    public static HashSet<string> OwnLineSendersOf(IEnumerable<ThreadMessage> messages, Func<string, bool> isOwnLine) =>
    [
        .. messages
            .Where(message => message.Raw.Content is { } content && isOwnLine(content))
            .Select(message => message.SenderName),
    ];

    /// <summary>A name the participants do not list is, in a group, a person of their own; in a chat with one person
    /// it is one of the two: the owner when it sent the owner's line about an attachment, else the partner.</summary>
    public string IdOf(string name)
    {
        if (_idsByName.TryGetValue(name, out var id))
            return id;

        if (_roles.Shape == ExportChatShape.Group)
        {
            id = MetaPeople.IdOf(name);
            Add(name, id);
            return id;
        }

        id = _roles.OwnerName is { } ownerName && (_roles.Shape == ExportChatShape.WithSelf || _ownLineSenders.Contains(name))
            ? MetaPeople.IdOf(ownerName)
            : _roles.ConversationId;
        _idsByName[name] = id;
        return id;
    }

    /// <summary>A person a group's event names: one the participants do not list is a member of their own, though no
    /// author.</summary>
    public string IdOfNamed(string name)
    {
        if (_idsByName.TryGetValue(name, out var id))
            return id;

        id = MetaPeople.IdOf(name);
        Add(name, id);
        return id;
    }

    /// <summary>The owner a group's event names as "you" where nothing has told the owner yet: a member, under the
    /// stand-in.</summary>
    public string IdOfOwnerPlaceholder()
    {
        if (_userIds.Add(ExportOwnerPlaceholder.UserId))
            _users.Add(ExportOwnerPlaceholder.User);

        return ExportOwnerPlaceholder.UserId;
    }

    private void Add(string name, string id)
    {
        _idsByName.TryAdd(name, id);
        if (_userIds.Add(id))
            _users.Add(ExportUsers.OfDisplayName(id, name));
    }
}

/// <summary>Whose account it is, as the chats tell: the one who is not the partner of every chat with one person, and
/// the one of every chat with oneself. A group tells it only by who is in it.</summary>
internal sealed class MetaOwnerVotes
{
    private readonly Dictionary<string, int> _votes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _membersOfAnyGroup = new(StringComparer.Ordinal);
    private HashSet<string>? _membersOfEveryGroup;
    private int _chatsTelling;

    /// <summary>Whether any chat with one person or with oneself has been observed.</summary>
    public bool IsTold => _chatsTelling > 0;

    /// <summary>The name every chat that tells the owner gives; null while none tells, or where they differ.</summary>
    public string? Told => IsTold ? _votes.FirstOrDefault(vote => vote.Value == _chatsTelling).Key : null;

    /// <summary>The one person every group has; null with no group, or where the groups share more or no one.</summary>
    public string? OnlyMemberOfEveryGroup => _membersOfEveryGroup is { Count: 1 } members ? members.First() : null;

    /// <summary>The owner as far as the chats alone tell: <see cref="Told"/>, or where no chat tells it,
    /// <see cref="OnlyMemberOfEveryGroup"/>.</summary>
    public string? Derived => IsTold ? Told : OnlyMemberOfEveryGroup;

    public void Observe(MetaChatRoles roles, IEnumerable<string> participants)
    {
        if (roles.OwnerName is { } ownerName)
        {
            _chatsTelling++;
            _votes[ownerName] = _votes.GetValueOrDefault(ownerName) + 1;
        }
        else if (roles.Shape == ExportChatShape.Group)
        {
            List<string> members = [.. participants];
            _membersOfAnyGroup.UnionWith(members);
            if (_membersOfEveryGroup is null)
                _membersOfEveryGroup = new HashSet<string>(members, StringComparer.Ordinal);
            else
                _membersOfEveryGroup.IntersectWith(members);
        }
    }

    public bool IsMemberOfAGroup(string name) => _membersOfAnyGroup.Contains(name);
}
