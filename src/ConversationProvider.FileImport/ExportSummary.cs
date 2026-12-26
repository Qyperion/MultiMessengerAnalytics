using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What an import took, and what it passed over and why.</summary>
[ProtoContract(SkipConstructor = true)]
[ProtoReserved(10, "Supergroups were once passed over whatever their size.")]
public sealed record ExportSummary
{
    /// <summary><see langword="null"/> when the export neither names its owner nor holds a chat with one person to
    /// tell the owner from.</summary>
    [ProtoMember(1)] public DtoUser? Owner { get; init; }

    /// <summary>The export had no account section: the owner is the one author common to its chats with one person.</summary>
    [ProtoMember(2)] public bool IsOwnerDerived { get; init; }

    [ProtoMember(3)] public int PrivateChats { get; init; }
    [ProtoMember(4)] public int BotChats { get; init; }
    [ProtoMember(5)] public bool HasSavedMessages { get; init; }
    [ProtoMember(6)] public int Groups { get; init; }
    [ProtoMember(7)] public int Channels { get; init; }
    /// <summary>A reader counts every row it hands over; what an import took is counted over the chats it keeps, their
    /// service messages left out (<see cref="ConversationSourceCounts"/>).</summary>
    [ProtoMember(8)] public long Messages { get; init; }

    /// <summary>UTC; the moment the export's data ends.</summary>
    [ProtoMember(9)] public DateTime? LatestMessageDate { get; init; }

    [ProtoMember(11)] public int SkippedLeftChats { get; init; }
    [ProtoMember(12)] public int SkippedUnknownChats { get; init; }

    [ProtoMember(13)] public IReadOnlyList<string> UnknownChatTypes { get; init; } = [];
    [ProtoMember(14)] public IReadOnlyList<string> UnknownMessageTypes { get; init; } = [];
    [ProtoMember(15)] public IReadOnlyList<string> UnknownActions { get; init; } = [];
    [ProtoMember(16)] public IReadOnlyList<string> UnknownEntityTypes { get; init; } = [];

    /// <summary>The file is the export of one chat, whose root is the chat itself.</summary>
    [ProtoMember(17)] public bool IsSingleChat { get; init; }

    /// <summary>Chats from people the account never accepted, passed over by choice.</summary>
    [ProtoMember(18)] public int SkippedMessageRequests { get; init; }

    /// <summary>Groups of more members than the app analyzes.</summary>
    [ProtoMember(19)] public int SkippedLargeGroups { get; init; }

    /// <summary>Chats with one person whose title names neither of the two or both of them, so neither can be told to
    /// be the partner.</summary>
    [ProtoMember(20)] public int SkippedUnclearChats { get; init; }

    /// <summary>Keys of a chat or a message the reader does not know, read past.</summary>
    [ProtoMember(21)] public IReadOnlyList<string> UnknownKeys { get; init; } = [];

    /// <summary>Lines of the service among the messages, left out.</summary>
    [ProtoMember(22)] public int ServiceLines { get; init; }

    /// <summary>Zero for a file that is the whole export; otherwise the part of an export of several files the format
    /// names it, which replaces only the part of that number in the corpus.</summary>
    [ProtoMember(23)] public int Part { get; init; }

    /// <summary>Of a corpus of parts: messages of a later part of a chat no later than its earlier part's last one,
    /// left out as repeats.</summary>
    [ProtoMember(24)] public int SeamDuplicates { get; init; }

    /// <summary>Of a corpus of parts: chats made of the chats of more than one part.</summary>
    [ProtoMember(25)] public int JoinedChats { get; init; }

    /// <summary>Of a corpus of parts: the numbers of the parts it holds, ascending; empty for the whole export.</summary>
    [ProtoMember(26)] public IReadOnlyList<int> Parts { get; init; } = [];

    /// <summary>Messages their author took back for everyone, of which the export keeps only a trace: kept as who took
    /// one back and when, a line of the service.</summary>
    [ProtoMember(27)] public int UnsentMessages { get; init; }

    /// <summary>Messages an admin deleted for everyone, which the export marks under their author's name; left out, as
    /// the author did not take them back.</summary>
    [ProtoMember(28)] public int AdminDeletedMessages { get; init; }

    /// <summary>Chats with no message to keep, left out.</summary>
    [ProtoMember(29)] public int EmptyChats { get; init; }

    /// <summary>Chats the messenger itself keeps with the account, such as its release notes, passed over by their kind.</summary>
    [ProtoMember(30)] public int SkippedServiceChats { get; init; }

    /// <summary>Texts the export holds only the start of, kept as they are.</summary>
    [ProtoMember(31)] public int TruncatedTexts { get; init; }

    /// <summary>Kinds of a record of the file the reader does not know, read past.</summary>
    [ProtoMember(32)] public IReadOnlyList<string> UnknownFrames { get; init; } = [];

    /// <summary>Replies whose message replied to is not in the export, kept without a link to it.</summary>
    [ProtoMember(33)] public int UnlinkedReplies { get; init; }

    /// <summary>Values of a known field the reader does not know, as <c>field=value</c>, read past.</summary>
    [ProtoMember(34)] public IReadOnlyList<string> UnknownValues { get; init; } = [];

    /// <summary>Messages whose whole text is a marker of the export the reader does not know, such as one of a language
    /// it knows only in part: kept as their text, or as media of no kind where the export marks them as media.</summary>
    [ProtoMember(35)] public int UnknownMarkerMessages { get; init; }

    /// <summary>Chats the export holds only the newest messages of.</summary>
    [ProtoMember(36)] public int TruncatedChats { get; init; }

    /// <summary>Chats whose every date reads in order both day first and month first, so the order was taken from how
    /// the dates are written rather than from the dates themselves.</summary>
    [ProtoMember(37)] public int GuessedDateOrderChats { get; init; }

    /// <summary>Chats whose replies the export names in a second text that does not match the first line for line, so
    /// none of their replies is linked.</summary>
    [ProtoMember(38)] public int UnmatchedReplyChats { get; init; }

    /// <summary>The file calls every author, the owner too, by the name their own profile gives them, so an author the
    /// user picks as theirs is named as the account is.</summary>
    [ProtoMember(39)] public bool AuthorsGoByProfileNames { get; init; }

    /// <summary>Joins, leaves and renames among the kept chats' rows: a group's history, but no one's message, so not
    /// among <see cref="Messages"/>. Counted by the import over the chats it keeps, never by a reader.</summary>
    [ProtoMember(40)] public long MemberEvents { get; init; }

    /// <summary>Groups kept whose joins and leaves the reader does not know every word for in the file's language, so it
    /// reads none of them: they stay among <see cref="ServiceLines"/>.</summary>
    [ProtoMember(41)] public int GroupsWithUnreadMemberEvents { get; init; }

    /// <summary>Calls the file writes too sparsely for the reader to take any — no kind, no length, only the missed ones —
    /// or in a language whose words for calls the reader knows only in part; they stay among
    /// <see cref="ServiceLines"/>.</summary>
    [ProtoMember(42)] public int UnreadCalls { get; init; }

    /// <summary>Groups the export holds only the account's own messages of, passed over.</summary>
    [ProtoMember(43)] public int SkippedOwnMessagesGroups { get; init; }

    public int Conversations => PrivateChats + BotChats + (HasSavedMessages ? 1 : 0) + Groups + Channels;

    /// <summary>What the parts passed over, added up; what they took is counted over the corpus they make.</summary>
    internal static ExportSummary PassedOverOf(IEnumerable<ExportSummary> parts) =>
        parts.Aggregate(new ExportSummary(), (sum, part) => sum with
        {
            SkippedLeftChats = sum.SkippedLeftChats + part.SkippedLeftChats,
            SkippedUnknownChats = sum.SkippedUnknownChats + part.SkippedUnknownChats,
            UnknownChatTypes = Union(sum.UnknownChatTypes, part.UnknownChatTypes),
            UnknownMessageTypes = Union(sum.UnknownMessageTypes, part.UnknownMessageTypes),
            UnknownActions = Union(sum.UnknownActions, part.UnknownActions),
            UnknownEntityTypes = Union(sum.UnknownEntityTypes, part.UnknownEntityTypes),
            SkippedMessageRequests = sum.SkippedMessageRequests + part.SkippedMessageRequests,
            SkippedLargeGroups = sum.SkippedLargeGroups + part.SkippedLargeGroups,
            SkippedUnclearChats = sum.SkippedUnclearChats + part.SkippedUnclearChats,
            UnknownKeys = Union(sum.UnknownKeys, part.UnknownKeys),
            ServiceLines = sum.ServiceLines + part.ServiceLines,
            UnsentMessages = sum.UnsentMessages + part.UnsentMessages,
            AdminDeletedMessages = sum.AdminDeletedMessages + part.AdminDeletedMessages,
            EmptyChats = sum.EmptyChats + part.EmptyChats,
            SkippedServiceChats = sum.SkippedServiceChats + part.SkippedServiceChats,
            TruncatedTexts = sum.TruncatedTexts + part.TruncatedTexts,
            UnknownFrames = Union(sum.UnknownFrames, part.UnknownFrames),
            UnlinkedReplies = sum.UnlinkedReplies + part.UnlinkedReplies,
            UnknownValues = Union(sum.UnknownValues, part.UnknownValues),
            UnknownMarkerMessages = sum.UnknownMarkerMessages + part.UnknownMarkerMessages,
            TruncatedChats = sum.TruncatedChats + part.TruncatedChats,
            GuessedDateOrderChats = sum.GuessedDateOrderChats + part.GuessedDateOrderChats,
            UnmatchedReplyChats = sum.UnmatchedReplyChats + part.UnmatchedReplyChats,
            GroupsWithUnreadMemberEvents = sum.GroupsWithUnreadMemberEvents + part.GroupsWithUnreadMemberEvents,
            UnreadCalls = sum.UnreadCalls + part.UnreadCalls,
            SkippedOwnMessagesGroups = sum.SkippedOwnMessagesGroups + part.SkippedOwnMessagesGroups,
        });

    /// <summary>What files of one chat each passed over: their lines and messages add up, and what is said of the chat is
    /// said of it once, however many of the files show it.</summary>
    internal static ExportSummary PassedOverOfOneChat(IReadOnlyCollection<ExportSummary> files) => PassedOverOf(files) with
    {
        TruncatedChats = files.Max(file => file.TruncatedChats),
        GuessedDateOrderChats = files.Max(file => file.GuessedDateOrderChats),
        UnmatchedReplyChats = files.Max(file => file.UnmatchedReplyChats),
        GroupsWithUnreadMemberEvents = files.Max(file => file.GroupsWithUnreadMemberEvents),
    };

    /// <summary>What one chat's file passed over stays its own; what is taken is counted over the corpus it joins.</summary>
    internal ExportSummary CountedOver(IReadOnlyList<ExportCorpusEntry> entries, DtoUser? owner, DateTime? dataEndsAt)
    {
        var conversations = ExportCorpusEntry.ConversationsOf(entries);
        var ownerId = owner?.Id.Id;
        bool IsSaved(DtoDialog dialog) => ownerId is { Length: > 0 } && dialog.Id.Id == ownerId;

        return this with
        {
            PrivateChats = conversations.Dialogs.Count(dialog => dialog.Recipient?.IsBot != true && !IsSaved(dialog)),
            BotChats = conversations.Dialogs.Count(dialog => dialog.Recipient?.IsBot == true),
            HasSavedMessages = conversations.Dialogs.Any(IsSaved),
            Groups = conversations.Chats.Count,
            Channels = conversations.Channels.Count,
            Messages = ExportCorpusEntry.PeopleMessagesOf(entries),
            MemberEvents = ExportCorpusEntry.MemberEventsOf(entries),
            LatestMessageDate = dataEndsAt,
        };
    }

    private static IReadOnlyList<string> Union(IReadOnlyList<string> sum, IReadOnlyList<string> part) =>
        [.. sum.Union(part, StringComparer.Ordinal)];
}
