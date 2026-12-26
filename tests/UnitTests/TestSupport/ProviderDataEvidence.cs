using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>By what a provider returns each kind of data shows: a provider that lists a kind returns it somewhere, and
/// one that does not never returns it.</summary>
internal static class ProviderDataEvidence
{
    public static IReadOnlyDictionary<ProviderData, Func<DtoMessage, bool>> InMessage { get; } =
        new Dictionary<ProviderData, Func<DtoMessage, bool>>
        {
            [ProviderData.PostCounters] = message =>
                message.Views is not null || message.ForwardsCount is not null || message.CommentsCount is not null,
            [ProviderData.CallKinds] = message => message.Call?.Type == DtoCallType.VideoCall,
            [ProviderData.Edits] = message => message.EditDate is not null,
            [ProviderData.EditDates] = message => message.EditDate is { } edited && edited != message.Date,
            [ProviderData.Albums] = message => !string.IsNullOrEmpty(message.GroupedId),
            [ProviderData.Forwards] = message => message.ForwardInfo is not null,
            [ProviderData.ForwardDates] = message => message.ForwardInfo is { } forward && forward.OriginalDate != default,
            [ProviderData.ForwardSources] = message =>
                message.ForwardInfo is { } forward && (!string.IsNullOrEmpty(forward.SourceName) || !string.IsNullOrEmpty(forward.SourceUserId)),
            [ProviderData.ReplyLinks] = message => !string.IsNullOrEmpty(message.ReplyToMessageId),
            // Mentions alone do not show it: Signal marks them, but never a link or a hashtag.
            [ProviderData.TextEntities] = message => message.Entities is { } entities && entities.Any(entity =>
                entity.Type is DtoTextEntityType.Url or DtoTextEntityType.TextUrl or DtoTextEntityType.Hashtag or DtoTextEntityType.BotCommand),
            [ProviderData.Formatting] = message => message.Entities is { } entities && entities.Any(entity =>
                entity.Type is DtoTextEntityType.Bold or DtoTextEntityType.Italic or DtoTextEntityType.Underline or DtoTextEntityType.Strikethrough
                    or DtoTextEntityType.Spoiler or DtoTextEntityType.Code or DtoTextEntityType.Pre or DtoTextEntityType.Blockquote),
            [ProviderData.MemberEvents] = message =>
                message.ServiceAction is { Type: DtoMembershipEventType.Joined or DtoMembershipEventType.Left },
            [ProviderData.MediaDetails] = message => message.Media.Size > 0 || message.Media.DurationSeconds > 0,
            [ProviderData.DeclinedCalls] = message => message.Call?.DiscardReason == DtoCallDiscardReason.Busy,
            [ProviderData.CallDurations] = message =>
                message.Call is { Type: DtoCallType.AudioCall or DtoCallType.VideoCall, Duration: > 0 },
            [ProviderData.Reactions] = message => message.Reactions is { Count: > 0 },
            [ProviderData.Calls] = message => message.Call is { Type: not DtoCallType.None },
            [ProviderData.StickerPacks] = message => message.Media.StickerId is not null,
            [ProviderData.InlineBots] = message => !string.IsNullOrEmpty(message.ViaBotId),
            [ProviderData.Polls] = message => message.Media.Poll is not null,
        };

    /// <summary>A provider that lists one of these returns it somewhere; one that does not may still return it in some
    /// chats, when its chats come from sources that differ in it.</summary>
    public static IReadOnlyDictionary<ProviderData, Func<DtoMessage, bool>> InSomeMessages { get; } =
        new Dictionary<ProviderData, Func<DtoMessage, bool>>
        {
            [ProviderData.Seconds] = message => message.Date.Second != 0,
        };

    /// <summary>An edit date reads the same whether or not a reaction moved it, so nothing returned shows this kind.</summary>
    public static IReadOnlySet<ProviderData> ShownByNothing { get; } = new HashSet<ProviderData> { ProviderData.ExactEdits };

    public static bool InRoster(IEnumerable<DtoChatParticipant> participants) =>
        participants.Any(participant => participant.Rank != DtoChatParticipantRank.Member);

    /// <summary>A member list may also date the joins its history shows (Signal), so this is checked only where the list
    /// comes apart from the history.</summary>
    public static bool InRosterJoins(IEnumerable<DtoChatParticipant> participants) =>
        participants.Any(participant => participant.JoinedDate is not null || participant.InviterUserId is not null);

    /// <summary>The account's own card does not count: every source knows its owner.</summary>
    public static bool InContacts(IEnumerable<DtoDialog> dialogs, string ownerId) => dialogs
        .Select(dialog => dialog.Recipient)
        .OfType<DtoUser>()
        .Any(person => person.Id?.Id != ownerId
                       && (!string.IsNullOrEmpty(person.UserName) || !string.IsNullOrEmpty(person.Phone)));

    /// <summary>A sample need not hold every type, so a listed type it lacks proves nothing here.</summary>
    public static void ShouldListTheMediaOf(ProviderProfile profile, IEnumerable<DtoMessage> messages) =>
        messages.Select(message => message.Media.Type).Where(type => type != DtoMediaType.None).Distinct()
            .Should().BeSubsetOf(profile.MediaTypes, "{0} lists every media type its messages hold", profile.SourceName);

    /// <summary>A chat that lists its own kinds lists none beyond its provider, and its messages carry exactly what it
    /// lists — or, listing nothing, what its provider gives such a chat.</summary>
    public static void ShouldMatchChat(ProviderProfile profile, ProviderData? chatData, IReadOnlyCollection<DtoMessage> messages)
    {
        ((chatData ?? ProviderData.None) & ~profile.Data).Should().Be(ProviderData.None, "a chat lists nothing beyond {0}", profile.SourceName);

        var told = profile.DataOf(chatData);
        foreach (var (kind, shows) in InMessage.Concat(InSomeMessages))
            messages.Any(shows).Should().Be(told.HasFlag(kind), "a chat of {0} lists {1} exactly when its messages carry it", profile.SourceName, kind);
    }

    public static void ShouldMatch(ProviderProfile profile, IReadOnlyCollection<DtoMessage> messages)
    {
        foreach (var (kind, shows) in InMessage)
        {
            messages.Any(shows).Should().Be(
                profile.Data.HasFlag(kind),
                "{0} lists {1} exactly when its messages carry it", profile.SourceName, kind);
        }

        foreach (var (kind, shows) in InSomeMessages.Where(entry => profile.Data.HasFlag(entry.Key)))
            messages.Should().Contain(message => shows(message), "{0} lists {1}", profile.SourceName, kind);
    }
}
