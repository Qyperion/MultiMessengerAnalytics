using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>How the account's own author was told.</summary>
internal enum WhatsAppOwnerClue
{
    /// <summary>Web calls the owner by a word for "you".</summary>
    YouWord,

    /// <summary>An author is called by the profile's name an earlier phone's file called the owner by.</summary>
    ProfileName,

    /// <summary>A phone's chat with one person: the one author whose name is not the chat's.</summary>
    OnlyOtherAuthor,

    /// <summary>The chat with oneself has one author, whatever its name.</summary>
    OnlyAuthorOfChatWithSelf,
}

/// <summary>
/// Who is who in a chat, told only by the whole of it: a group's line may come last, and a group writes
/// as a chat of two until a third member speaks. Only the authors of messages count — a line of the service, a call
/// or a deleted message makes no one a member, so iPhone's "author" named as the chat, who writes only WhatsApp's own
/// lines, is the chat itself; the people a group's events name only join its members once the kind is told. The
/// partner of a chat with one person is the person the chat is named after and takes
/// the chat's id, written or silent. The owner's messages go under the session's id, whatever name the file calls the
/// owner by; a phone's owner of another profile name keeps an id of its own, which the corpus turns down as another
/// account.
/// </summary>
internal sealed class WhatsAppChatCast
{
    private readonly Dictionary<string, DtoUser> _usersByAuthor;
    private readonly Dictionary<string, DtoUser> _usersByKey;
    private readonly bool _areCallsMessages;

    private WhatsAppChatCast(Dictionary<string, DtoUser> usersByAuthor, Dictionary<string, DtoUser> usersByKey, bool areCallsMessages)
    {
        _usersByAuthor = usersByAuthor;
        _usersByKey = usersByKey;
        _areCallsMessages = areCallsMessages;
    }

    public required ExportChatShape Shape { get; init; }

    /// <summary>A group of more authors than the app analyzes, passed over.</summary>
    public required bool IsLargeGroup { get; init; }

    public ConversationKind ConversationKind => Shape == ExportChatShape.Group ? ConversationKind.Group : ConversationKind.Private;

    public required string ConversationId { get; init; }

    /// <summary>The id the chat's name gives: <see cref="ConversationId"/> but for the chat with oneself.</summary>
    public required string NameId { get; init; }

    /// <summary>As shown: without the marks of direction.</summary>
    public required string Title { get; init; }

    /// <summary>The account's own user, to whom the owner's messages are credited; null when no author is told to be
    /// the owner.</summary>
    public required DtoUser? Owner { get; init; }

    /// <summary>Null when no author is the owner's.</summary>
    public required WhatsAppOwnerClue? OwnerClue { get; init; }

    /// <summary>Whose the file is: <see cref="Owner"/>, or Web's account of a chat with one person the owner wrote
    /// nothing in; null when the file does not tell.</summary>
    public required DtoUser? AccountOwner { get; init; }

    /// <summary>Whom a group's events call "you": <see cref="Owner"/>, else the session's account, which a group the
    /// owner wrote nothing in still has as a member; while nothing has told the owner, the stand-in the import puts the
    /// owner in place of. Null when the session has no owner.</summary>
    public required DtoUser? EventOwner { get; init; }

    /// <summary>A phone's file called the owner by the profile's name, which names the account; Web's word for "you"
    /// does not.</summary>
    public bool IsOwnerNamed => OwnerClue is WhatsAppOwnerClue.ProfileName or WhatsAppOwnerClue.OnlyOtherAuthor or WhatsAppOwnerClue.OnlyAuthorOfChatWithSelf;

    /// <summary>Of a chat with one person, the person; of the chat with oneself, the owner.</summary>
    public required DtoUser? Partner { get; init; }

    /// <summary>The authors in the order they first write, then a silent partner, then the people only a group's events
    /// name, where the chat tells its events.</summary>
    public required IReadOnlyList<DtoUser> Participants { get; init; }

    /// <param name="author">As the file writes it, of an entry that <see cref="IsMessage"/>.</param>
    public DtoUser UserOf(string author) => _usersByAuthor[author];

    /// <summary>An entry whose author is one of the cast.</summary>
    public bool IsMessage(WhatsAppEntry entry) => IsMessage(entry, _areCallsMessages);

    /// <param name="title">The chat's name as <see cref="WhatsAppChatName"/> tells it.</param>
    /// <param name="account">Whose the session is; null for its first file, and for a session with no owner.</param>
    /// <param name="isOwnerUntold">Nothing has told the owner yet, so the user may still be asked: not a session that
    /// has no owner.</param>
    /// <param name="knownChats">The chats the session and the files before this one hold, whose kind a file that tells
    /// none of its own takes.</param>
    public static WhatsAppChatCast Of(
        WhatsAppChat chat, string title, WhatsAppAccount? account, bool isOwnerUntold = false, IReadOnlyList<ExportKnownChat>? knownChats = null)
    {
        var shownTitle = WhatsAppNames.Shown(title);
        var chatKey = WhatsAppNames.Normalized(title);
        var chatId = ExportIds.Of(chatKey);
        var areCallsMessages = WhatsAppChatData.AreCallsToldIn(chat);
        var authors = AuthorsOf(chat, areCallsMessages, out var hasGroupEvent, out var isChatWithSelf);
        var keptShape = authors.Count <= 1 && !hasGroupEvent && !isChatWithSelf ? KeptShapeOf(chatId, knownChats ?? []) : null;
        var isGroup = hasGroupEvent || keptShape == ExportChatShape.Group;
        isChatWithSelf |= keptShape == ExportChatShape.WithSelf;
        var others = authors.Where(author => author.Key != chatKey).ToList();
        var (ownerAuthor, clue) = OwnerOf(chat.Source, authors, others, isGroup, isChatWithSelf, account?.ProfileName);

        var shape = ShapeOf(authors, others, ownerAuthor, isGroup, isChatWithSelf);
        var isLargeGroup = shape == ExportChatShape.Group && authors.Count > ProviderLimits.MaxGroupMembers;
        var owner = ownerAuthor is null ? null : OwnerUserOf(ownerAuthor, clue, account);
        var partner = PartnerOf(shape, owner, chatId, shownTitle);
        var eventOwner = owner ?? account?.Owner ?? (isOwnerUntold ? ExportOwnerPlaceholder.User : null);

        var usersByKey = UsersByKeyOf(authors, ownerAuthor, owner, partner, chatKey);
        var usersByAuthor = authors
            .SelectMany(author => author.Written.Select(written => (written, usersByKey[author.Key])))
            .ToDictionary(pair => pair.written, pair => pair.Item2, StringComparer.Ordinal);
        var participants = ParticipantsOf(chat, authors, usersByKey, partner, eventOwner, isAnalyzedGroup: shape == ExportChatShape.Group && !isLargeGroup);

        return new WhatsAppChatCast(usersByAuthor, usersByKey, areCallsMessages)
        {
            Shape = shape,
            IsLargeGroup = isLargeGroup,
            ConversationId = shape == ExportChatShape.WithSelf && partner is { } self ? self.Id.Id : chatId,
            NameId = chatId,
            Title = shownTitle,
            Owner = owner,
            OwnerClue = clue,
            AccountOwner = owner
                ?? (chat.Source == WhatsAppSource.Web && shape == ExportChatShape.WithOnePerson ? account?.Owner ?? WhatsAppAccount.WebOwner : null),
            EventOwner = eventOwner,
            Partner = partner,
            Participants = participants,
        };
    }

    /// <summary>The person a line of the service names, as it names them: a group's event, or the author of a message
    /// deleted for everyone; null for "you" of a session with no owner, and for a name no one wrote a message under.</summary>
    public DtoUser? UserOfNamed(string name) =>
        WhatsAppLanguages.IsYou(name) ? EventOwner : _usersByKey.GetValueOrDefault(WhatsAppNames.Normalized(name));

    private static ExportChatShape ShapeOf(List<Author> authors, List<Author> others, Author? ownerAuthor, bool isGroup, bool isChatWithSelf) =>
        isChatWithSelf ? ExportChatShape.WithSelf
        : isGroup || authors.Count >= 3 || others.Exists(author => author != ownerAuthor) ? ExportChatShape.Group
        : ExportChatShape.WithOnePerson;

    // A file that holds only the latest messages may have lost what told its kind: a group's events and the other
    // members' messages, or the first line of the chat with oneself. One author and nothing else reads as a chat with
    // one person, so a group or the chat with oneself kept under the same name is taken for this one — unless a chat
    // with one person of that name is kept too.
    private static ExportChatShape? KeptShapeOf(string chatId, IReadOnlyList<ExportKnownChat> knownChats)
    {
        ExportChatShape[] kept =
        [
            .. knownChats
                .Where(known => known.IdOfName == chatId)
                .Select(known => known.Kind switch
                {
                    ConversationKind.Group => ExportChatShape.Group,
                    ConversationKind.Private when known.Id != chatId => ExportChatShape.WithSelf,
                    ConversationKind.Private => ExportChatShape.WithOnePerson,
                    _ => (ExportChatShape?)null,
                })
                .OfType<ExportChatShape>()
                .Distinct(),
        ];

        return kept is [var only and not ExportChatShape.WithOnePerson] ? only : null;
    }

    private static DtoUser? PartnerOf(ExportChatShape shape, DtoUser? owner, string chatId, string shownTitle) => shape switch
    {
        ExportChatShape.WithOnePerson => ExportUsers.OfDisplayName(chatId, shownTitle),
        ExportChatShape.WithSelf => owner ?? ExportUsers.OfDisplayName(chatId, shownTitle),
        _ => null,
    };

    private static Dictionary<string, DtoUser> UsersByKeyOf(List<Author> authors, Author? ownerAuthor, DtoUser? owner, DtoUser? partner, string chatKey)
    {
        var usersByKey = new Dictionary<string, DtoUser>(StringComparer.Ordinal);
        foreach (var author in authors)
        {
            usersByKey[author.Key] = owner is { } ownerUser && author == ownerAuthor ? ownerUser
                : partner is not null && author.Key == chatKey ? partner
                : ExportUsers.OfDisplayName(ExportIds.Of(author.Key), author.Shown);
        }

        return usersByKey;
    }

    // The people only a group's events name join usersByKey as well, so that the events find them.
    private static List<DtoUser> ParticipantsOf(
        WhatsAppChat chat, List<Author> authors, Dictionary<string, DtoUser> usersByKey, DtoUser? partner, DtoUser? eventOwner, bool isAnalyzedGroup)
    {
        List<DtoUser> participants = [.. authors.Select(author => usersByKey[author.Key])];
        if (partner is not null && !participants.Contains(partner))
            participants.Add(partner);

        if (!isAnalyzedGroup || !WhatsAppChatData.AreMemberEventsToldIn(chat))
            return participants;

        participants.AddRange(MembersOnlyNamedIn(chat, usersByKey));
        if (eventOwner is not null && !participants.Exists(user => user.Id.Id == eventOwner.Id.Id) && IsOwnerNamedIn(chat))
            participants.Add(eventOwner);

        return participants;
    }

    private static bool IsOwnerNamedIn(WhatsAppChat chat) =>
        chat.Entries.Select(entry => entry.Membership).OfType<WhatsAppMembership>().Any(membership =>
            membership.IsOfTheOwner || membership.Members.Prepend(membership.By).OfType<string>().Any(WhatsAppLanguages.IsYou));

    // A group's events name people who never wrote: they were members too, and its events show them by name.
    private static List<DtoUser> MembersOnlyNamedIn(WhatsAppChat chat, Dictionary<string, DtoUser> usersByKey)
    {
        var members = new List<DtoUser>();
        foreach (var membership in chat.Entries.Select(entry => entry.Membership).OfType<WhatsAppMembership>())
        {
            foreach (var name in membership.Members.Prepend(membership.By).OfType<string>())
            {
                var key = WhatsAppNames.Normalized(name);
                if (WhatsAppLanguages.IsYou(name) || WhatsAppLanguages.IsSomeone(name) || key.Length == 0 || usersByKey.ContainsKey(key))
                    continue;

                var user = ExportUsers.OfDisplayName(ExportIds.Of(key), WhatsAppNames.Shown(name));
                usersByKey[key] = user;
                members.Add(user);
            }
        }

        return members;
    }

    // A call is a message where the chat tells calls; elsewhere it is a line of the service, as is any line of WhatsApp's.
    private static bool IsMessage(WhatsAppEntry entry, bool areCallsMessages) =>
        entry.Kind == WhatsAppEntryKind.Message || (entry.Kind == WhatsAppEntryKind.Call && areCallsMessages);

    private static List<Author> AuthorsOf(WhatsAppChat chat, bool areCallsMessages, out bool hasGroupEvent, out bool isChatWithSelf)
    {
        hasGroupEvent = false;
        isChatWithSelf = false;
        var authors = new List<Author>();
        var byKey = new Dictionary<string, Author>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in chat.Entries)
        {
            if (entry.Kind == WhatsAppEntryKind.Service)
            {
                hasGroupEvent |= entry.Service == WhatsAppServiceKind.GroupEvent;
                isChatWithSelf |= entry.Service == WhatsAppServiceKind.ChatWithSelf;
                continue;
            }

            if (!IsMessage(entry, areCallsMessages) || entry.Author is not { } written || !seen.Add(written))
                continue;

            var key = WhatsAppNames.Normalized(written);
            if (!byKey.TryGetValue(key, out var author))
            {
                author = new Author(key, WhatsAppNames.Shown(written));
                byKey.Add(key, author);
                authors.Add(author);
            }

            author.Written.Add(written);
        }

        return authors;
    }

    // Web names the owner by a word for "you"; a phone, by the profile's name, which an earlier phone's file told,
    // or which a chat with one person tells apart — it is the author who is not the partner. A group's owner is told
    // by nothing else.
    private static (Author? Owner, WhatsAppOwnerClue? Clue) OwnerOf(
        WhatsAppSource source, List<Author> authors, List<Author> others, bool isGroup, bool isChatWithSelf, string? profileName)
    {
        if (source == WhatsAppSource.Web)
            return authors.Find(author => WhatsAppLanguages.IsYou(author.Shown)) is { } you ? (you, WhatsAppOwnerClue.YouWord) : (null, null);

        if (profileName is not null && WhatsAppNames.Normalized(profileName) is var profileKey && others.Find(author => author.Key == profileKey) is { } named)
            return (named, WhatsAppOwnerClue.ProfileName);

        if (others is [var onlyOther] && !isGroup)
            return (onlyOther, WhatsAppOwnerClue.OnlyOtherAuthor);

        return isChatWithSelf && authors is [var only] ? (only, WhatsAppOwnerClue.OnlyAuthorOfChatWithSelf) : (null, null);
    }

    // The first profile's name to come to a session of Web's files alone names its account.
    private static DtoUser OwnerUserOf(Author author, WhatsAppOwnerClue? clue, WhatsAppAccount? account)
    {
        if (clue == WhatsAppOwnerClue.YouWord)
            return account is { } known ? known.Owner with { } : WhatsAppAccount.WebOwner;

        if (account is null)
            return ExportUsers.OfDisplayName(WhatsAppAccount.IdOfProfile(author.Key), author.Shown);

        if (account.ProfileName is not { } profileName)
            return ExportUsers.OfDisplayName(account.Owner.Id.Id, author.Shown);

        return WhatsAppNames.Normalized(profileName) == author.Key
            ? account.Owner with { }
            : ExportUsers.OfDisplayName(WhatsAppAccount.IdOfProfile(author.Key), author.Shown);
    }

    /// <param name="key">The name in its one form, which the id is made from.</param>
    /// <param name="shown">The name as the file first writes it.</param>
    private sealed class Author(string key, string shown)
    {
        public string Key { get; } = key;

        public string Shown { get; } = shown;

        /// <summary>Every way the file writes the name.</summary>
        public List<string> Written { get; } = [];
    }
}
