namespace MultiMessengerAnalytics.Domain.DataAnalysis;

/// <summary>What the analyzed messages are known to carry beyond their text, author and time: the analysis's own copy
/// of the list a messenger gives, kind for kind. What is not known is left out, never counted as a zero.</summary>
[Flags]
public enum SourceData
{
    None = 0,

    /// <summary>Views, forwards and comments of a post, and the subscribers of a channel.</summary>
    PostCounters = 1 << 0,

    /// <summary>A group's full member list with ranks, not only those who wrote.</summary>
    Roster = 1 << 1,

    /// <summary>Audio and video calls are told apart.</summary>
    CallKinds = 1 << 2,

    /// <summary>Which messages were edited.</summary>
    Edits = 1 << 3,

    /// <summary>An edit date is the edit's own, not moved by a reaction.</summary>
    ExactEdits = 1 << 4,

    /// <summary>The photos of one album share an album id.</summary>
    Albums = 1 << 5,

    /// <summary>Which messages were forwarded.</summary>
    Forwards = 1 << 6,

    /// <summary>A forwarded message keeps the date it was first sent.</summary>
    ForwardDates = 1 << 7,

    /// <summary>Which message a reply answers.</summary>
    ReplyLinks = 1 << 8,

    /// <summary>Links, mentions, hashtags and bot commands marked in the text.</summary>
    TextEntities = 1 << 9,

    /// <summary>Who joined and who left a group, and when.</summary>
    MemberEvents = 1 << 10,

    /// <summary>The size of an attached file and the length of a recording.</summary>
    MediaDetails = 1 << 11,

    /// <summary>The usernames and phone numbers of the people in the chats, not only the account's own.</summary>
    PeopleContacts = 1 << 12,

    /// <summary>A call the callee declined is told apart from one nobody answered.</summary>
    DeclinedCalls = 1 << 13,

    /// <summary>How long every answered call lasted, not only some of them.</summary>
    CallDurations = 1 << 14,

    /// <summary>When each member of the list joined and who added them, not only those whose join the history shows.</summary>
    RosterJoins = 1 << 15,

    /// <summary>The reactions left on messages.</summary>
    Reactions = 1 << 16,

    /// <summary>Message times carry their seconds, not only the minute.</summary>
    Seconds = 1 << 17,

    /// <summary>The calls themselves: who called whom, and when.</summary>
    Calls = 1 << 18,

    /// <summary>When a message was edited, not only that it was.</summary>
    EditDates = 1 << 19,

    /// <summary>Who a forwarded message came from.</summary>
    ForwardSources = 1 << 20,

    /// <summary>Which sticker a message holds and the pack it comes from.</summary>
    StickerPacks = 1 << 21,

    /// <summary>Which messages were written through an inline bot, and which bot.</summary>
    InlineBots = 1 << 22,

    /// <summary>What a poll asked, its options and how they were voted.</summary>
    Polls = 1 << 23,

    /// <summary>How a text is formatted: bold, italic, code and the like.</summary>
    Formatting = 1 << 24,

    All = PostCounters | Roster | CallKinds | Edits | ExactEdits | Albums | Forwards | ForwardDates | ReplyLinks
          | TextEntities | MemberEvents | MediaDetails | PeopleContacts | DeclinedCalls | CallDurations | RosterJoins | Reactions | Seconds | Calls
          | EditDates | ForwardSources | StickerPacks | InlineBots | Polls | Formatting,
}
