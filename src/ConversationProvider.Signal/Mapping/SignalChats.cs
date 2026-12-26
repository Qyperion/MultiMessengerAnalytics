using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>The recipients of the export and the chats the import takes: one with each contact, the chat with
/// oneself and groups up to the size the app analyzes. A group has no key that stays the same between two exports, so
/// its id is made from its name.</summary>
internal sealed class SignalChats(SignalPeople people, SignalDiagnostics diagnostics)
{
    /// <summary>What Signal calls the chat with oneself.</summary>
    public const string OwnChatName = "Note to Self";

    private readonly Dictionary<ulong, Recipient> _recipients = [];
    private readonly Dictionary<ulong, SignalChat> _chats = [];
    private readonly HashSet<(ConversationKind Kind, string Id)> _conversationIds = [];
    private readonly Dictionary<string, int> _groupsByTitle = new(StringComparer.Ordinal);

    private enum RecipientKind
    {
        Person,
        Self,
        Group,
        ReleaseNotes,
        NotAChat,
    }

    public IEnumerable<SignalChat> Chats => _chats.Values;

    public void TakeRecipient(JsonElement recipient)
    {
        var id = recipient.UInt64Of("id") ?? 0;
        var kind = recipient.EnumerateObject().Select(property => property.Name).FirstOrDefault(SignalKeys.RecipientKinds.Contains);
        foreach (var property in recipient.EnumerateObject())
        {
            if (property.Name == "id" || property.Name == kind)
                continue;

            if (kind is null)
                diagnostics.UnknownChatTypes.Add(property.Name);
            else
                diagnostics.UnknownKeys.Add($"recipient.{property.Name}");
        }

        switch (kind)
        {
            case SignalKeys.Contact:
                people.TakeContact(id, recipient.GetProperty(kind));
                _recipients[id] = new Recipient(RecipientKind.Person);
                break;

            case SignalKeys.Self:
                people.TakeSelf(id);
                _recipients[id] = new Recipient(RecipientKind.Self);
                break;

            case SignalKeys.Group:
                _recipients[id] = GroupOf(recipient.GetProperty(kind));
                break;

            case SignalKeys.ReleaseNotes:
                _recipients[id] = new Recipient(RecipientKind.ReleaseNotes);
                break;

            default:
                _recipients[id] = new Recipient(RecipientKind.NotAChat);
                break;
        }
    }

    public void TakeChat(JsonElement chat)
    {
        var id = chat.UInt64Of("id") ?? 0;
        if (chat.UInt64Of("recipientId") is not { } recipientId || !_recipients.TryGetValue(recipientId, out var recipient))
        {
            diagnostics.SkippedUnknownChats++;
            return;
        }

        switch (recipient.Kind)
        {
            case RecipientKind.Person when people.ByRecipient(recipientId) is { } partner:
                Accept(id, new SignalChat(ExportChatShape.WithOnePerson, partner.Id.Id, SignalPeople.ShownNameOf(partner), partner, []));
                break;

            case RecipientKind.Self:
                Accept(id, new SignalChat(ExportChatShape.WithSelf, people.Owner.Id.Id, OwnChatName, people.Owner, []));
                break;

            case RecipientKind.Group when recipient.Members.Count > ProviderLimits.MaxGroupMembers:
                diagnostics.SkippedLargeGroups++;
                break;

            case RecipientKind.Group:
                Accept(id, new SignalChat(ExportChatShape.Group, GroupIdOf(recipient.Title), recipient.Title, partner: null, recipient.Members));
                break;

            case RecipientKind.ReleaseNotes:
                diagnostics.SkippedServiceChats++;
                break;

            default:
                diagnostics.SkippedUnknownChats++;
                break;
        }
    }

    public SignalChat? ChatOf(ulong chatId) => _chats.GetValueOrDefault(chatId);

    private void Accept(ulong chatId, SignalChat chat)
    {
        if (_chats.ContainsKey(chatId) || !_conversationIds.Add((chat.ConversationKind, chat.ConversationId)))
        {
            diagnostics.SkippedUnknownChats++;
            return;
        }

        _chats[chatId] = chat;
    }

    private Recipient GroupOf(JsonElement group)
    {
        var snapshot = group.ObjectOf("snapshot");
        var title = snapshot?.ObjectOf("title")?.StringOf("title") ?? string.Empty;
        var members = new List<SignalGroupMember>();
        foreach (var member in snapshot?.ItemsOf("members") ?? [])
        {
            if (SignalPeople.AciOf(member.BytesOf("userId")) is not { } aci)
                continue;

            people.NoteMember(aci);
            members.Add(new SignalGroupMember(aci, RankOf(member.EnumOf("role"))));
        }

        return new Recipient(RecipientKind.Group, title, members);
    }

    private DtoChatParticipantRank RankOf(string? role)
    {
        switch (role)
        {
            case "ADMINISTRATOR":
                return DtoChatParticipantRank.Admin;
            case null or "DEFAULT" or "UNKNOWN":
                return DtoChatParticipantRank.Member;
            default:
                diagnostics.NoteUnknownValue("member.role", role);
                return DtoChatParticipantRank.Member;
        }
    }

    private string GroupIdOf(string title)
    {
        var place = _groupsByTitle.GetValueOrDefault(title) + 1;
        _groupsByTitle[title] = place;
        return ExportIds.OfNamesake(title, place);
    }

    private sealed record Recipient(RecipientKind Kind, string Title = "", IReadOnlyList<SignalGroupMember>? GroupMembers = null)
    {
        public IReadOnlyList<SignalGroupMember> Members => GroupMembers ?? [];
    }
}
