using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>Written by an import together with the list of chats, so a corpus without it does not exist; one of
/// another <see cref="SchemaVersion"/> is not read at all and takes a new import.</summary>
[ProtoContract(SkipConstructor = true)]
internal sealed record ExportCorpusMeta
{
    public const int CurrentSchemaVersion = 1;

    [ProtoMember(1)] public int SchemaVersion { get; init; }

    /// <summary>Null when neither the file nor the user told which author is the account's own.</summary>
    [ProtoMember(2)] public DtoUser? Owner { get; init; }

    [ProtoMember(3)] public DateTime ImportedAtUtc { get; init; }

    /// <summary>Of the whole corpus; what was passed over is the last file's.</summary>
    [ProtoMember(4)] public required ExportSummary Summary { get; init; }

    /// <summary>Which rows each chat is read from.</summary>
    [ProtoMember(5)] public required IReadOnlyList<ExportCorpusChat> Chats { get; init; }

    /// <summary>Each file of an export of several, as it was read, ascending by number; the corpus is assembled from
    /// them. Null for a corpus of whole exports.</summary>
    [ProtoMember(6)] public IReadOnlyList<ExportCorpusPart>? Parts { get; init; }

    [ProtoMember(7)] public ExportOwnerSource OwnerSource { get; init; }

    /// <summary>No file can name an owner: the user said none of the authors is theirs.</summary>
    public bool StaysWithoutOwner => Owner is null && OwnerSource == ExportOwnerSource.Nobody;

    /// <summary>The chats whose rows the corpus keeps: those it is read from, and the parts' own.</summary>
    public IEnumerable<ExportCorpusChat> ReferencedChats => Chats.Concat((Parts ?? []).SelectMany(part => part.Chats));
}

[ProtoContract(SkipConstructor = true)]
internal sealed record ExportCorpusChat
{
    [ProtoMember(1)] public ConversationKind Kind { get; init; }
    [ProtoMember(2)] public required string Id { get; init; }

    /// <summary>Null only for a chat a join has made, until the commit writes its rows under the commit's token.</summary>
    [ProtoMember(3)] public string? Token { get; init; }

    [ProtoMember(4)] public string? ContentStamp { get; init; }

    /// <inheritdoc cref="ExportConversation.JoinKey"/>
    [ProtoMember(5)] public string? JoinKey { get; init; }

    /// <summary>The id of the zone the chat's times were read in, for a format whose times carry none; null where they
    /// carry their own.</summary>
    [ProtoMember(6)] public string? TimeZone { get; init; }

    /// <inheritdoc cref="ExportConversation.IsStretch"/>
    [ProtoMember(7)] public bool IsStretch { get; init; }

    /// <inheritdoc cref="ExportConversation.NameId"/>
    [ProtoMember(8)] public string? NameId { get; init; }

    public ExportCorpusChatKey Key => new(
        Kind, Id, Token ?? throw new InvalidOperationException($"The {Kind} chat {Id} of a join has no rows until the commit writes them."));

    /// <summary>A row of the chat the analysis counts as no one's message (<see cref="IConversationSource.ServiceMessagesCount"/>):
    /// a member event or a rename, and any other row without an author but a channel's own post — a pin, a new photo, a
    /// theme.</summary>
    public static bool IsServiceMessage(DtoMessage message) =>
        IsMemberEvent(message) || (string.IsNullOrEmpty(message.FromId) && !message.IsPost);

    /// <summary>A join, a leave or a rename: a group's history (<see cref="IConversationSource.MemberEventsCount"/>).</summary>
    public static bool IsMemberEvent(DtoMessage message) => message.ServiceAction is not null;
}

[ProtoContract(SkipConstructor = true)]
internal sealed record ExportCorpusPart
{
    [ProtoMember(1)] public int Number { get; init; }
    [ProtoMember(2)] public required ExportSummary Summary { get; init; }
    [ProtoMember(3)] public required DtoUserConversations Conversations { get; init; }
    [ProtoMember(4)] public required IReadOnlyList<ExportCorpusChat> Chats { get; init; }

    public static ExportCorpusPart Of(StagedExport staged) => new()
    {
        Number = staged.Summary.Part,
        Summary = staged.Summary,
        Conversations = staged.Conversations,
        Chats = staged.Chats,
    };
}

/// <summary>The meta and the list of chats of one committed corpus.</summary>
internal sealed record ExportCorpus(ExportCorpusMeta Meta, DtoUserConversations Conversations)
{
    public IReadOnlyList<ExportCorpusChat> Chats => Meta.Chats;

    /// <summary>Each file the corpus was made of, as it was read: the parts of an export of several files, or the corpus
    /// itself.</summary>
    public IReadOnlyList<ExportCorpusPart> Files =>
        Meta.Parts is { Count: > 0 } parts
            ? parts
            : [new ExportCorpusPart { Number = 0, Summary = Meta.Summary, Conversations = Conversations, Chats = Chats }];

    public static IEnumerable<(ConversationKind Kind, string Id, IConversationSource Source)> ConversationsOf(DtoUserConversations conversations) =>
        conversations.Dialogs.Select(dialog => (ConversationKind.Private, dialog.Id.Id, (IConversationSource)dialog))
            .Concat(conversations.Chats.Select(chat => (ConversationKind.Group, chat.Id, (IConversationSource)chat)))
            .Concat(conversations.Channels.Select(channel => (ConversationKind.Channel, channel.Id, (IConversationSource)channel)));
}
