using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

/// <summary>The counters write through to the backing DTO in AppState: <c>AllConversations</c> rebuilds throwaway
/// descriptors on every enumeration.</summary>
public record ConversationDescriptor
{
    private readonly IConversationSource _source;

    private ConversationDescriptor(IConversationSource source) => _source = source;

    public DialogId Id { get; private init; } = string.Empty;
    public ConversationKind Kind { get; private init; }

    /// <summary><see langword="null"/> for a private dialog whose recipient could not be resolved.</summary>
    public string? Title { get; private init; }
    public DtoPhoto? Photo { get; private init; }

    // Every factory sets InputPeer; the initializer only satisfies the compiler for the private ctor.
    public DtoInputPeer InputPeer { get; private init; } = null!;

    public DtoUser? Recipient { get; private init; }

    /// <inheritdoc cref="DtoChat.FormerId"/>
    public string? FormerId { get; private init; }

    public int? MessagesCount
    {
        get => _source.MessagesCount;
        set => _source.MessagesCount = value;
    }

    /// <summary>What a list of conversations shows (<see cref="ConversationSourceCounts"/>).</summary>
    public int? PeopleMessagesCount => _source.PeopleMessagesCount;

    /// <summary>Anchor for the delta download.</summary>
    public string? LastMessageId
    {
        get => _source.LastMessageId;
        set => _source.LastMessageId = value;
    }

    /// <summary>UTC, service messages included: as listed, then as of the last load.</summary>
    public DateTime? LastMessageDate
    {
        get => _source.LastMessageDate;
        set => _source.LastMessageDate = value;
    }

    public string? ContentStamp => _source.ContentStamp;

    /// <inheritdoc cref="IConversationSource.Data"/>
    public ProviderData? Data => _source.Data;

    /// <summary>Tolerates a missing recipient so resolving a descriptor never throws.</summary>
    public static ConversationDescriptor FromDialog(DtoDialog dialog)
    {
        var recipient = dialog.Recipient;
        return new ConversationDescriptor(source: dialog)
        {
            Id = dialog.Id,
            Kind = ConversationKind.Private,
            Title = recipient?.FullName,
            Photo = recipient?.Photo,
            Recipient = recipient,
            InputPeer = new DtoInputPeer
            {
                Id = recipient?.Id?.Id,
                PeerType = DtoInputPeerType.User,
                AccessHash = recipient?.AccessHash,
            },
        };
    }

    public static ConversationDescriptor FromChat(DtoChat chat) => new(source: chat)
    {
        Id = chat.Id,
        Kind = ConversationKind.Group,
        Title = chat.Title,
        Photo = chat.Photo,
        Recipient = null,
        InputPeer = chat.InputPeer,
        FormerId = chat.FormerId,
    };

    public static ConversationDescriptor FromChannel(DtoChannel channel) => new(source: channel)
    {
        Id = channel.Id,
        Kind = ConversationKind.Channel,
        Title = channel.Title,
        Photo = channel.Photo,
        Recipient = null,
        InputPeer = new DtoInputPeer
        {
            Id = channel.Id,
            PeerType = DtoInputPeerType.Channel,
            AccessHash = channel.AccessHash,
        },
    };
}
