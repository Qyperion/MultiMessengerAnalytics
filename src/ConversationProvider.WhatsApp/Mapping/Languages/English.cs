namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

/// <summary>From other people's exports in public repositories and from the code of WhatsApp Web; no export of the
/// owner's account is in English.</summary>
internal static class English
{
    public static WhatsAppLanguage Language { get; } = new()
    {
        Code = "en",
        You = new(Android: Words.NotWritten, Web: Words.Of("You"), IPhone: Words.Of("You")),
        Someone = new(Android: Words.Unknown, Web: Words.Of("Someone"), IPhone: Words.Unknown),
        ChatFilePrefix = new(Android: Words.Of("WhatsApp Chat with "), Web: Words.NotWritten, IPhone: Words.NotWritten),
        ArchiveNamePrefix = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Of("WhatsApp Chat - ")),
        MediaOmitted = new(Android: Words.Of("<Media omitted>"), Web: Words.Of("<media omitted>"), IPhone: Words.Unknown),
        PhotoOmitted = new(Android: Words.NotWritten, Web: Words.Of("<image omitted>"), IPhone: Words.Of("image omitted")),
        VideoOmitted = new(Android: Words.NotWritten, Web: Words.Of("<video omitted>"), IPhone: Words.Of("video omitted")),
        AudioOmitted = new(Android: Words.NotWritten, Web: Words.Of("<audio omitted>"), IPhone: Words.Of("audio omitted")),
        VoiceOmitted = new(Android: Words.NotWritten, Web: Words.Of("<voice message omitted>"), IPhone: Words.Unknown),
        VideoMessageOmitted = new(Android: Words.NotWritten, Web: Words.Of("<video message omitted>"), IPhone: Words.Unknown),
        GifOmitted = new(Android: Words.NotWritten, Web: Words.Of("<GIF omitted>"), IPhone: Words.Of("GIF omitted")),
        StickerOmitted = new(Android: Words.NotWritten, Web: Words.Of("<sticker omitted>"), IPhone: Words.Of("sticker omitted")),
        DocumentOmitted = new(Android: Words.NotWritten, Web: Words.Of("<document omitted>"), IPhone: Words.Of("document omitted")),
        ContactOmitted = new(Android: Words.NotWritten, Web: Words.Of("<Contact card omitted>"), IPhone: Words.Of("Contact card omitted")),
        LocationOmitted = new(Android: Words.Unknown, Web: Words.Of("<Location omitted>", "<Live location omitted>"), IPhone: Words.Unknown),
        FileAttached = new(Android: Words.Of("file attached"), Web: Words.Of("file attached"), IPhone: Words.Of("attached")),
        GifAttached = new(Android: Words.NotWritten, Web: Words.Of("GIF attached"), IPhone: Words.NotWritten),
        Poll = new(Android: Words.Of("POLL:"), Web: Words.Of("Poll"), IPhone: Words.Of("POLL:")),
        Contact = new(Android: Words.NotWritten, Web: Words.Of("Contact"), IPhone: Words.NotWritten),
        ContactsShared = new(Android: Words.Unknown, Web: Words.Of("contacts shared", "contact shared"), IPhone: Words.Unknown),
        Location = new(Android: Words.Of("location"), Web: Words.Of("Location", "Live location"), IPhone: Words.Of("Location")),
        LiveLocation = new(Android: Words.Of("live location shared"), Web: Words.Unknown, IPhone: Words.Unknown),
        Deleted = new(
            Android: Words.Of("You deleted this message", "This message was deleted"),
            Web: Words.Of("You deleted this message", "This message was deleted"),
            IPhone: Words.Of("You deleted this message.", "This message was deleted.")),
        DeletedByAdmin = new(
            Android: Words.Unknown,
            Web: Words.Of("You deleted this message as admin", "This message was deleted by admin {name}", "This message was deleted by an admin"),
            IPhone: Words.Unknown),
        Edited = new(Android: Words.Of("<This message was edited>"), Web: Words.NotWritten, IPhone: Words.Of("<This message was edited>")),
        Forwarded = new(Android: Words.NotWritten, Web: Words.Of("[Forwarded many times]", "[Forwarded]"), IPhone: Words.NotWritten),
        Waiting = new(
            Android: Words.Of("Waiting for this message"),
            Web: Words.Of("Waiting for this message. This may take a while."),
            IPhone: Words.Of("Waiting for this message. This may take a while.")),
        NotExported = new(Android: Words.Unknown, Web: Words.Of("<This message could not be exported>"), IPhone: Words.Unknown),
        OtherKind = new(Android: Words.Unknown, Web: Words.Of("<{kind} message>", "<Zap>"), IPhone: Words.Unknown),
        Invitation = new(
            Android: Words.Unknown,
            Web: Words.Unknown,
            IPhone: Words.Of("Open this link to join my WhatsApp Group: ", "Open this link to join my WhatsApp Community: ")),
        ViewOnce = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Of("You received a view once message")),
        MissedVoiceCall = new(Android: Words.Of("Missed voice call"), Web: Words.NotWritten, IPhone: Words.Of("Missed voice call")),
        MissedVideoCall = new(Android: Words.Of("Missed video call"), Web: Words.NotWritten, IPhone: Words.Of("Missed video call")),
        MissedGroupCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Of("Missed group call")),
        VoiceCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Of("Voice call")),
        VideoCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Of("Video call")),
        SilencedVoiceCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Of("Silenced voice call")),
        GroupCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Of("Group call")),
        CallSeconds = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Of("sec")),
        CallMinutes = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Of("min")),
        CallHours = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Of("hrs")),
        CallAnsweredElsewhere = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Of("Answered on other device")),
        Call = new(Android: Words.NotWritten, Web: Words.Of("[Call]"), IPhone: Words.NotWritten),
        Encryption = new(
            Android: Words.Of("Messages and calls are end-to-end encrypted."),
            Web: Words.Of("Messages and calls are end-to-end encrypted."),
            IPhone: Words.Of("Messages and calls are end-to-end encrypted.")),
        ChatWithSelf = new(Android: Words.Of("Messages to yourself are end-to-end encrypted."), Web: Words.NotWritten, IPhone: Words.Unknown),
        GroupCreated = new(
            Android: Words.Of("{name} created group \"{title}\""),
            Web: Words.Of("{name} created the group"),
            IPhone: Words.Of("{name} created group “{title}”", "{name} created the group “{title}”", "{name} created this group")),
        MemberAdded = new(
            Android: Words.Of("{by} added you", "{by} added {name}", "{name} was added", "{name} were added"),
            Web: Words.Of("{by} added {name}"),
            IPhone: Words.Of(
                "{by} added you", "{by} added you.", "{by} added {name}. Tap to see all.", "{by} added {name}. Tap to change who can add other members.",
                "{by} added {name}", "{name} were added")),
        MemberLeft = new(Android: Words.Of("{name} left"), Web: Words.Of("{name} left"), IPhone: Words.Of("{name} left")),
        MemberRemoved = new(
            Android: Words.Of("{by} removed {name}"),
            Web: Words.Of("{by} removed {name}"),
            IPhone: Words.Of("{by} removed {name}")),
        JoinedByLink = new(
            Android: Words.Of("{name} joined using this group's invite link"),
            Web: Words.Of("{name} joined via invite link"),
            IPhone: Words.Of("{name} joined using a group link.", "{name} joined using this group's invite link", "{name} joined using your invite")),
        AdminChanged = new(
            Android: Words.Of("You're now an admin", "You're no longer an admin"),
            Web: Words.Of("{by} made {name} an admin", "{by} removed {name} as admin"),
            IPhone: Words.Of("You're now an admin")),
        GroupRenamed = new(
            Android: Words.Of("{by} changed the subject from \"{title}\" to \"{title}\"", "{by} changed the group name from \"{title}\" to \"{title}\""),
            Web: Words.Of("{by} changed the group name to '{title}'"),
            IPhone: Words.Of("{by} changed the group name to “{title}”")),
        NamesJoinedBy = new(Android: Words.Of(", and ", " and ", ", "), Web: Words.Of(", and ", " and ", ", "), IPhone: Words.Of(", and ", " and ", ", ")),
        MorePeople = new(Android: Words.Of("others", "other"), Web: Words.Unknown, IPhone: Words.Of("others", "other")),
        GroupIconChanged = SourceWords.Unknown,
        GroupDescriptionChanged = SourceWords.Unknown,
        Pinned = new(Android: Words.Unknown, Web: Words.Unknown, IPhone: Words.Of("{name} pinned a message")),
        SecurityCodeChanged = new(
            Android: Words.Of("Your security code with {name} changed.{rest}"),
            Web: Words.Of("{name}'s security code changed.{rest}", "Security code changed.{rest}"),
            IPhone: Words.Unknown),
        SystemNotice = new(Android: Words.NotWritten, Web: Words.Unknown, IPhone: Words.NotWritten),
        CutShort = new(Android: Words.NotWritten, Web: Words.Of("Some earlier messages may not be available."), IPhone: Words.NotWritten),
        PhotoName = new(Android: Words.NotWritten, Web: Words.Of("Image"), IPhone: Words.NotWritten),
        VideoName = new(Android: Words.NotWritten, Web: Words.Of("Video"), IPhone: Words.NotWritten),
        AudioName = new(Android: Words.NotWritten, Web: Words.Of("Audio"), IPhone: Words.NotWritten),
        VoiceName = new(Android: Words.NotWritten, Web: Words.Of("Voice message"), IPhone: Words.NotWritten),
        VideoMessageName = new(Android: Words.NotWritten, Web: Words.Of("Video message"), IPhone: Words.NotWritten),
        DocumentName = new(Android: Words.NotWritten, Web: Words.Of("Document"), IPhone: Words.NotWritten),
        StickerName = new(Android: Words.NotWritten, Web: Words.Of("Sticker"), IPhone: Words.NotWritten),
    };
}
