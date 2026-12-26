namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

/// <summary>
/// What an export writes in one language of WhatsApp's interface. Each thing is in the form its matching takes: a
/// whole text, the start of a line, a marker at a text's end, or a template where <c>{name}</c> stands for a person
/// (never holding ": "), <c>{by}</c> for the one who made a group's change, <c>{title}</c> for a group's title,
/// <c>{kind}</c> for the name of a kind of message as WhatsApp keeps it, untranslated (<c>event_creation</c>), and
/// <c>{rest}</c> for whatever ends the line. A language
/// is data only: a new one is a new instance in <see cref="WhatsAppLanguages"/>, never a change of the reader.
/// </summary>
internal sealed class WhatsAppLanguage
{
    public required string Code { get; init; }

    /// <summary>The owner as an author: Web names the owner so; iPhone names the owner so in its own lines.</summary>
    public required SourceWords You { get; init; }

    /// <summary>Web: the maker of a group's change it does not know.</summary>
    public required SourceWords Someone { get; init; }

    /// <summary>The start of the name of the chat's text file in Android's archive, before the chat's name.</summary>
    public required SourceWords ChatFilePrefix { get; init; }

    /// <summary>The start of the archive's name before the chat's name: Android and Web name the archive by the chat
    /// alone.</summary>
    public required SourceWords ArchiveNamePrefix { get; init; }

    /// <summary>Media of any kind left out of an export without media. Android: the whole text; Web: the whole marker,
    /// the caption after it.</summary>
    public required SourceWords MediaOmitted { get; init; }

    /// <summary>Web: the whole marker, the caption after it; iPhone: the whole text.</summary>
    public required SourceWords PhotoOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords VideoOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords AudioOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords VoiceOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords VideoMessageOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords GifOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords StickerOmitted { get; init; }

    /// <summary>Web: the whole marker, the caption after it; iPhone: the end of the text, after the file's name.</summary>
    public required SourceWords DocumentOmitted { get; init; }

    /// <inheritdoc cref="PhotoOmitted"/>
    public required SourceWords ContactOmitted { get; init; }

    /// <summary>A place or a place shared live, left out. Web: the whole marker, the caption after it.</summary>
    public required SourceWords LocationOmitted { get; init; }

    /// <summary>Android and Web: the words in brackets after a file's name, or after Web's word for the file's kind;
    /// iPhone: the word before the colon in <c>&lt;attached: name&gt;</c>.</summary>
    public required SourceWords FileAttached { get; init; }

    /// <summary>Web: the whole text of a GIF its archive holds, the caption after it.</summary>
    public required SourceWords GifAttached { get; init; }

    /// <summary>Android and iPhone: the whole first line, the question on the next; Web: the label before
    /// <c>: question</c>.</summary>
    public required SourceWords Poll { get; init; }

    /// <summary>Web: the label before <c>: BEGIN:VCARD</c>.</summary>
    public required SourceWords Contact { get; init; }

    /// <summary>The words after the number of contacts sent at once, which make the whole text: <c>3 contacts shared</c>.</summary>
    public required SourceWords ContactsShared { get; init; }

    /// <summary>The label before <c>: </c> and the link to the map (Web: and the coordinates, a place shared live
    /// too).</summary>
    public required SourceWords Location { get; init; }

    /// <summary>Whole text.</summary>
    public required SourceWords LiveLocation { get; init; }

    /// <summary>Whole text: deleted by its author or by someone.</summary>
    public required SourceWords Deleted { get; init; }

    /// <summary>Template.</summary>
    public required SourceWords DeletedByAdmin { get; init; }

    /// <summary>The marker at the text's end, after a space.</summary>
    public required SourceWords Edited { get; init; }

    /// <summary>The start of the text, before a space.</summary>
    public required SourceWords Forwarded { get; init; }

    /// <summary>Whole text: a message the device could not decrypt.</summary>
    public required SourceWords Waiting { get; init; }

    /// <summary>Whole text: a message WhatsApp failed to write into the export.</summary>
    public required SourceWords NotExported { get; init; }

    /// <summary>Template of the whole text: a message of a kind the export names but writes nothing of — an event, an
    /// order, an answer of Meta AI — which is media of no kind.</summary>
    public required SourceWords OtherKind { get; init; }

    /// <summary>The start of the text: an invitation into a group, worded by WhatsApp but sent by a person as their
    /// message.</summary>
    public required SourceWords Invitation { get; init; }

    /// <summary>The start of the text.</summary>
    public required SourceWords ViewOnce { get; init; }

    /// <summary>Whole text, or the start before <c>, </c> and what the call came to.</summary>
    public required SourceWords MissedVoiceCall { get; init; }

    /// <inheritdoc cref="MissedVoiceCall"/>
    public required SourceWords MissedVideoCall { get; init; }

    /// <summary>As <see cref="MissedVoiceCall"/>, of a group's call whose words tell not whether it was voice or video.</summary>
    public required SourceWords MissedGroupCall { get; init; }

    /// <inheritdoc cref="MissedVoiceCall"/>
    public required SourceWords VoiceCall { get; init; }

    /// <inheritdoc cref="MissedVoiceCall"/>
    public required SourceWords VideoCall { get; init; }

    /// <inheritdoc cref="MissedVoiceCall"/>
    public required SourceWords SilencedVoiceCall { get; init; }

    /// <inheritdoc cref="MissedGroupCall"/>
    public required SourceWords GroupCall { get; init; }

    /// <summary>The word after a number of seconds a call lasted: <c>43 sec</c>.</summary>
    public required SourceWords CallSeconds { get; init; }

    /// <summary>The word after a number of minutes a call lasted, from a minute up: <c>2 min</c>.</summary>
    public required SourceWords CallMinutes { get; init; }

    /// <summary>The word after a number of hours a call lasted.</summary>
    public required SourceWords CallHours { get; init; }

    /// <summary>Whole text after a call's kind: the owner took the call on another device, and its length is not kept.</summary>
    public required SourceWords CallAnsweredElsewhere { get; init; }

    /// <summary>Whole line of the service: a call of a kind the line does not tell.</summary>
    public required SourceWords Call { get; init; }

    /// <summary>The start of the line.</summary>
    public required SourceWords Encryption { get; init; }

    /// <summary>The start of the line that only a chat with oneself has.</summary>
    public required SourceWords ChatWithSelf { get; init; }

    /// <summary>Template.</summary>
    public required SourceWords GroupCreated { get; init; }

    /// <summary>Template: <c>{name}</c> is the members added, one or several; a template that names none is of the
    /// owner, added by <c>{by}</c>.</summary>
    public required SourceWords MemberAdded { get; init; }

    /// <summary>Template: <c>{name}</c> is the members who left of themselves.</summary>
    public required SourceWords MemberLeft { get; init; }

    /// <summary>Template: <c>{name}</c> is the members <c>{by}</c> removed.</summary>
    public required SourceWords MemberRemoved { get; init; }

    /// <summary>Template: <c>{name}</c> is the members who joined of themselves.</summary>
    public required SourceWords JoinedByLink { get; init; }

    /// <summary>Template: a member made an admin or no longer one.</summary>
    public required SourceWords AdminChanged { get; init; }

    /// <summary>Template: the last <c>{title}</c> is the group's new title.</summary>
    public required SourceWords GroupRenamed { get; init; }

    /// <summary>The words between the names of several people one line names, as <c>A, B, and C</c>.</summary>
    public required SourceWords NamesJoinedBy { get; init; }

    /// <summary>The word after the number of people a line names no more of: <c>A, B and 2 others left</c>.</summary>
    public required SourceWords MorePeople { get; init; }

    /// <inheritdoc cref="GroupCreated"/>
    public required SourceWords GroupIconChanged { get; init; }

    /// <inheritdoc cref="GroupCreated"/>
    public required SourceWords GroupDescriptionChanged { get; init; }

    /// <inheritdoc cref="GroupCreated"/>
    public required SourceWords Pinned { get; init; }

    /// <inheritdoc cref="GroupCreated"/>
    public required SourceWords SecurityCodeChanged { get; init; }

    /// <summary>Whole line: an event the line does not name.</summary>
    public required SourceWords SystemNotice { get; init; }

    /// <summary>Whole line before the first message: the export holds only the newest messages.</summary>
    public required SourceWords CutShort { get; init; }

    /// <summary>Web: the word for media of the kind. A reply's quote in <c>chat.md</c> puts it in place of the media, a
    /// caption after <c>: </c>; <c>chat.txt</c>, in lower case, in place of an attached file's name.</summary>
    public required SourceWords PhotoName { get; init; }

    /// <summary>As <see cref="PhotoName"/>; a quoted GIF goes by it too.</summary>
    public required SourceWords VideoName { get; init; }

    /// <inheritdoc cref="PhotoName"/>
    public required SourceWords AudioName { get; init; }

    /// <inheritdoc cref="PhotoName"/>
    public required SourceWords VoiceName { get; init; }

    /// <inheritdoc cref="PhotoName"/>
    public required SourceWords VideoMessageName { get; init; }

    /// <inheritdoc cref="PhotoName"/>
    public required SourceWords DocumentName { get; init; }

    /// <inheritdoc cref="PhotoName"/>
    public required SourceWords StickerName { get; init; }
}
