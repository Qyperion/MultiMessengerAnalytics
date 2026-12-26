using MultiMessengerAnalytics.ConversationProvider.Models.Base;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

public enum WhatsAppEntryKind
{
    Message,

    /// <summary>A line WhatsApp writes itself: encryption, a group's event, a pinned message.</summary>
    Service,

    Call,

    /// <summary>Deleted for everyone by its author: only the line saying so is left.</summary>
    Unsent,

    /// <summary>Deleted by a group's admin: only the line saying so is left, under the author's name.</summary>
    DeletedByAdmin,

    /// <summary>The line before the photos of an album, which come as messages of their own after it.</summary>
    AlbumWrapper,
}

public enum WhatsAppServiceKind
{
    Other,

    /// <summary>A group created, renamed, joined or left: only a group has such a line.</summary>
    GroupEvent,

    /// <summary>The line only a chat with oneself has.</summary>
    ChatWithSelf,
}

/// <summary>What a message holds instead of text, as far as its line tells.</summary>
public enum WhatsAppMedia
{
    None,
    Photo,
    Video,
    Audio,
    Voice,
    VideoMessage,
    Gif,
    Sticker,
    File,
    Contact,
    Poll,
    Location,

    /// <summary>Media of a kind the line does not tell.</summary>
    Other,
}

public enum WhatsAppCallKind
{
    /// <summary>Web writes every call alike.</summary>
    Unknown,
    Voice,
    Video,

    /// <summary>A group's call whose line tells not whether it was voice or video.</summary>
    Group,
}

/// <param name="Outcome">What the line says the call came to after its kind, as written: "43 sec", "No answer".</param>
internal sealed record WhatsAppCall(WhatsAppCallKind Kind, bool IsMissed, string? Outcome);

/// <summary>A change of a group's members or title, as its line names the people: by name or by a word for "you".</summary>
/// <param name="By">Who made the change; null when the members made it themselves.</param>
/// <param name="IsOfTheOwner">The line names no member, as it names the owner: "Daria added you".</param>
internal sealed record WhatsAppMembership(DtoMembershipEventType Type, string? By, IReadOnlyList<string> Members, bool IsOfTheOwner, string? NewTitle);

/// <summary>One entry of a chat's text: everything its line tells, nothing made up. Turning it into a message of the
/// corpus — the zone of its time, its id, its author's id — is left to whoever knows the whole chat.</summary>
/// <param name="Time">As the file writes it, the device's clock without a zone; on Android to the minute.</param>
/// <param name="Author">As the file writes it, marks of direction and all; null for a line of the service that names
/// no author.</param>
internal sealed record WhatsAppEntry(DateTime Time, WhatsAppEntryKind Kind, string? Author)
{
    /// <summary>The message's text, a media's caption or a poll's question; null when there is none.</summary>
    public string? Text { get; init; }

    public WhatsAppMedia Media { get; init; }

    /// <summary>The file the line names, which the archive may hold.</summary>
    public string? FileName { get; init; }

    public bool IsEdited { get; init; }

    public bool IsForwarded { get; init; }

    public WhatsAppServiceKind Service { get; init; }

    /// <summary>Of a group's event that changes its members or title.</summary>
    public WhatsAppMembership? Membership { get; init; }

    public WhatsAppCall? Call { get; init; }
}
