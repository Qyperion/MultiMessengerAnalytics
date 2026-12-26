using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models.Global;

public enum GlobalSummaryState
{
    None,

    /// <summary>Current for the scouted state and the active settings: a run skips it.</summary>
    Fresh,

    Stale,

    /// <summary>No summary: a run found no message of a person, and the list shows nothing newer, so a run skips it.</summary>
    Empty,
}

public sealed record GlobalChatPickerRow
{
    public ConversationKind Kind { get; init; }
    public required DialogId Id { get; init; }
    public string DialogId => Id?.Id ?? string.Empty;
    public required string Name { get; init; }
    public string? PhotoSrc { get; init; }

    /// <summary>Every row the chat holds, what a run reads; null until the background scout fills it.</summary>
    public int? ScoutedMessagesCount { get; init; }

    /// <summary>What the picker shows (shown as "calculating" while null).</summary>
    public int? PeopleMessagesCount { get; init; }

    /// <summary>UTC instant.</summary>
    public DateTime? LastMessageDate { get; init; }

    public int? ParticipantsCount { get; init; }

    public bool IsBot { get; init; }

    public bool IsServiceDialog { get; init; }

    public bool IsSavedMessages { get; init; }

    /// <summary>The current <c>GlobalExcludeBots</c> setting, so untouched bots re-default when it flips.</summary>
    public bool ExcludeBots { get; init; } = true;

    public GlobalSummaryState SummaryState { get; init; }

    public int CachedMessagesCount { get; init; }

    /// <summary>Must agree with <see cref="NonHumanChats.IsNonHuman"/>, which reads a list entry's flags.</summary>
    public bool IsConversationWithPerson => !IsBot && IsConversationWithPersonOrBot;

    public bool IsConversationWithPersonOrBot => !IsServiceDialogOrSavedMessages;

    public bool DefaultIncluded => ExcludeBots ? IsConversationWithPerson : IsConversationWithPersonOrBot;

    private bool IsServiceDialogOrSavedMessages => IsServiceDialog || IsSavedMessages;

    /// <summary>Every row a run reads, what its time is weighed by.</summary>
    public int MessagesToDownload => IsSkipped
        ? 0
        : GlobalDownloadVolume.MessagesToDownload(ScoutedMessagesCount, CachedMessagesCount);

    /// <summary>What the picker says a run reads, in the column's people's messages. Taking the cached rows off them holds:
    /// a list that tells the people's messages apart (an import) keeps none in the cache, and a live messenger's list
    /// counts its service lines among them.</summary>
    public int PeopleMessagesToRead => IsSkipped
        ? 0
        : GlobalDownloadVolume.MessagesToDownload(PeopleMessagesCount, CachedMessagesCount);

    /// <summary>A run reads the chat, and no one knows how much.</summary>
    public bool IsReadUncounted => !IsSkipped && ScoutedMessagesCount is null;

    private bool IsSkipped => SummaryState is GlobalSummaryState.Fresh or GlobalSummaryState.Empty;

    /// <param name="serviceAccountIds">The messenger's own accounts, as its profile lists them.</param>
    public static GlobalChatPickerRow Of(
        DtoDialog dialog, string? ownerUserId, IReadOnlySet<string> serviceAccountIds, bool excludeBots,
        GlobalSummaryState summaryState, int cachedMessagesCount, string ownChatName = ProviderProfile.DefaultOwnChatName)
    {
        bool isSavedMessages = SavedMessages.Is(dialog, ownerUserId);
        return new()
        {
            Kind = ConversationKind.Private,
            Id = dialog.Id,
            Name = isSavedMessages
                ? ownChatName
                : GlobalPresentationContext.ResolveChatName(dialog.Recipient?.FullName, dialog.Id?.Id ?? string.Empty),
            PhotoSrc = isSavedMessages ? null : dialog.Recipient?.Photo?.PhotoSrc,
            ScoutedMessagesCount = dialog.MessagesCount,
            PeopleMessagesCount = dialog.PeopleMessagesCount,
            LastMessageDate = dialog.LastMessageDate,
            IsBot = dialog.Recipient?.IsBot ?? false,
            IsServiceDialog = NonHumanChats.IsWithServiceAccount(dialog, serviceAccountIds),
            IsSavedMessages = isSavedMessages,
            ExcludeBots = excludeBots,
            SummaryState = summaryState,
            CachedMessagesCount = cachedMessagesCount,
        };
    }

    public static GlobalChatPickerRow Of(DtoChat chat, bool excludeBots, GlobalSummaryState summaryState, int cachedMessagesCount) => new()
    {
        Kind = ConversationKind.Group,
        Id = chat.Id,
        Name = GlobalPresentationContext.ResolveChatName(chat.Title, chat.Id ?? string.Empty),
        PhotoSrc = chat.Photo?.PhotoSrc,
        ScoutedMessagesCount = chat.MessagesCount,
        PeopleMessagesCount = chat.PeopleMessagesCount,
        LastMessageDate = chat.LastMessageDate,
        ParticipantsCount = chat.MembersCount > 0 ? chat.MembersCount : null,
        IsBot = false,
        IsServiceDialog = false,
        ExcludeBots = excludeBots,
        SummaryState = summaryState,
        CachedMessagesCount = cachedMessagesCount,
    };
}
