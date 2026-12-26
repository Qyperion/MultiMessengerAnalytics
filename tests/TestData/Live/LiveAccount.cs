using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;

namespace MultiMessengerAnalytics.TestData.Live;

/// <summary>A world as a live messenger serves it to one account: what its conversation list, its histories, member
/// lists and lookups answer, in the provider's DTOs. The owner goes by the account's own id and name, so two accounts
/// made from one world stay apart. Every answer is a new object, as an answer over the network would be: the app writes
/// into what it gets.</summary>
public sealed class LiveAccount
{
    private readonly Dictionary<string, LiveChat> _privateChats;
    private readonly Dictionary<string, LiveChat> _groups;
    private readonly Dictionary<string, LiveChat> _channels;
    private readonly Dictionary<string, Person> _people;
    private readonly Dictionary<long, string> _stickerPacks;

    private LiveAccount(World world, Person owner)
    {
        World = world;
        People = new LivePeople(world.Owner.Id, owner);
        Chats = [.. world.Chats.Where(IsListed).Select(chat => new LiveChat(chat, People))];
        _privateChats = ChatsOf(ConversationKind.Private);
        _groups = ChatsOf(ConversationKind.Group);
        _channels = ChatsOf(ConversationKind.Channel);
        _people = world.People.Select(People.Of).ToDictionary(person => LivePeople.IdOf(person), StringComparer.Ordinal);
        _stickerPacks = world.Chats
            .SelectMany(chat => chat.Messages)
            .Select(message => message.Attachment?.Sticker?.Pack)
            .OfType<StickerPack>()
            .DistinctBy(pack => pack.Id)
            .ToDictionary(pack => pack.Id, pack => pack.Title);
    }

    /// <param name="owner">Stands for the world's owner wherever the world names them: in their messages, the chat with
    /// themself and the member lists.</param>
    public static LiveAccount Of(World world, Person owner)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(owner);

        return new LiveAccount(world, owner);
    }

    public World World { get; }

    public LivePeople People { get; }

    /// <summary>The chats the list holds: a chat the owner has left is not among them.</summary>
    public IReadOnlyList<LiveChat> Chats { get; }

    public DtoUser Owner => People.UserOf(People.Owner);

    /// <summary>People and bots first, each kind in the order of the world.</summary>
    public DtoUserConversations Conversations() => new()
    {
        Dialogs = [.. Chats.Where(chat => chat.Kind == ConversationKind.Private).OrderBy(chat => chat.Source.Kind == ChatKind.Bot).Select(chat => chat.Dialog())],
        Chats = [.. Chats.Where(chat => chat.Kind == ConversationKind.Group).Select(chat => chat.Group())],
        Channels = [.. Chats.Where(chat => chat.Kind == ConversationKind.Channel).Select(chat => chat.Channel())],
    };

    public LiveChat? ChatOf(DtoInputPeer peer)
    {
        ArgumentNullException.ThrowIfNull(peer);

        var chats = peer.PeerType switch
        {
            DtoInputPeerType.User => _privateChats,
            DtoInputPeerType.Chat or DtoInputPeerType.Supergroup => _groups,
            _ => _channels,
        };
        return peer.Id is { } id ? chats.GetValueOrDefault(id) : null;
    }

    /// <summary>Anyone of the world by their id as the account sees it.</summary>
    public DtoUser? UserOf(string userId) => _people.TryGetValue(userId, out var person) ? People.UserOf(person) : null;

    public string? StickerPackTitle(long setId) => _stickerPacks.GetValueOrDefault(setId);

    private Dictionary<string, LiveChat> ChatsOf(ConversationKind kind) =>
        Chats.Where(chat => chat.Kind == kind).ToDictionary(chat => chat.Id, StringComparer.Ordinal);

    private static bool IsListed(Chat chat) => !chat.OwnerHasLeft;

    internal static string Text(long id) => id.ToString(CultureInfo.InvariantCulture);
}
