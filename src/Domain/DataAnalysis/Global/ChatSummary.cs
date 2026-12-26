using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record ChatSummary
{
    // Bump whenever a persisted figure is computed differently: older summaries are then recomputed.
    public const int CurrentSchemaVersion = 2;

    public string DialogId { get; init; } = string.Empty;
    public DialogKind DialogKind { get; init; }
    public string Name { get; init; } = string.Empty;
    public string LastMessageId { get; init; } = string.Empty;

    /// <summary>The provider's name for the content the summary was built from, where it gives one; another name on the
    /// chat now means its older messages changed.</summary>
    public string? ContentStamp { get; init; }

    /// <summary>The newest message the summary covered as the conversation list dated it: with <see cref="LastMessageId"/>
    /// what a later list is compared against, never a statistic — a list may end in a service line the analysis leaves
    /// out, and a recompute over newer cached messages keeps it, so a later run still downloads.</summary>
    public DateTime? CoveredLastMessageDate { get; init; }

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>What the chat's messages carried when it was summarized, kept for a chat that lists its own; null for
    /// one that lists nothing, which carries what its provider gives such a chat.</summary>
    public SourceData? KnownData { get; init; }

    public string SettingsHash { get; init; } = string.Empty;

    /// <summary>Names every zone its messages were shown in: <see cref="SummaryBasis.ZonesKey"/> of the run that built it.</summary>
    public string? ZonesKey { get; init; }

    /// <summary>Calls are one-to-one: a group's call figures would always read zero.</summary>
    public static bool CountsCalls(DialogKind kind) => kind == DialogKind.Private;

    public bool IsBuiltUnder(SummaryBasis basis) =>
        string.Equals(SettingsHash, basis.SettingsHash, StringComparison.Ordinal)
        && string.Equals(ZonesKey, basis.ZonesKey, StringComparison.Ordinal);

    public ChatSummarySide Owner { get; init; } = new();
    public ChatSummarySide Others { get; init; } = new();

    /// <summary>The whole chat, as its pages count it: its people's messages, those of both sides. Stored rather than
    /// summed from them: its languages are detected on the whole text.</summary>
    public ChatSummarySide All { get; init; } = new();

    public DateTime FirstMessageDate { get; init; }

    /// <summary>Of the messages summarized, as the chat's page dates them, so its day is the last of
    /// <see cref="ChatSummarySide.MessagesPerDay"/>.</summary>
    public DateTime LastMessageDate { get; init; }
    public int ActiveDaysCount { get; init; }

    /// <summary>Ascending; a day without the owner's message is absent.</summary>
    public IReadOnlyList<ChatSummaryOwnerDay> OwnerDays { get; init; } = [];

    public int LongestStreakDays { get; init; }
    public DateTime? LongestStreakStart { get; init; }
    public DateTime? LongestStreakEnd { get; init; }

    /// <summary>0..1.</summary>
    public double BalanceScore { get; init; }

    public double? OwnerInitiativeSharePercentage { get; init; }

    /// <summary>Null below the per-user turns floor.</summary>
    public TimeSpan? OwnerTurnGapMedian { get; init; }

    /// <summary>For a group a median of the members' medians, not a pooled recomputation.</summary>
    public TimeSpan? OthersTurnGapMedian { get; init; }

    /// <summary>Of the text messages; null without any.</summary>
    public double? QuestionRatePercentage { get; init; }

    /// <summary>0..1; null for groups and when either side wrote too few text messages.</summary>
    public double? OwnerPeerStyleSimilarity { get; init; }

    /// <summary>MATTR of the owner's words in this chat; null below its window of words.</summary>
    public double? OwnerVocabularyRichness { get; init; }

    /// <summary>The partner's, in a private chat; null for a group.</summary>
    public double? OthersVocabularyRichness { get; init; }

    /// <summary>Of the pauses inside one statistics day, −1..1, so the night does not inflate it; null below the pauses it needs.</summary>
    public double? BurstinessWithinDay { get; init; }

    /// <summary>A group's busiest authors of all time, the busiest first; empty for a private chat.</summary>
    public IReadOnlyList<ChatSummaryAuthor> Authors { get; init; } = [];

    /// <summary>The most frequent first, at most <see cref="SharedContent.MaxOwnerForwardSources"/>.</summary>
    public IReadOnlyList<ChatSummaryForwardSource> OwnerForwardSources { get; init; } = [];

    /// <summary>Every link and forward of the chat, in the order they were written.</summary>
    public IReadOnlyList<ChatSummarySharedItem> SharedItems { get; init; } = [];

    /// <summary>The most sent first, at most <see cref="Global.OwnerStickerPacks.MaxPacksPerChat"/>; empty where the
    /// source does not tell a sticker's pack.</summary>
    public IReadOnlyList<ChatSummaryStickerPack> OwnerStickerPacks { get; init; } = [];

    public DateTime? BiggestDayDate { get; init; }
    public int? BiggestDayMessagesCount { get; init; }
    public int? LongestMessageChars { get; init; }
    public string? LongestMessagePreview { get; init; }
    public bool? LongestMessageIsOwner { get; init; }
    public int? LongestCallSeconds { get; init; }
    public int? MostReactedMessageReactions { get; init; }
    public string? MostReactedMessagePreview { get; init; }

    /// <summary>All-time message authors, not the current roster: the population <see cref="OwnerMessagesRank"/>
    /// ranks over.</summary>
    public int? ParticipantsCount { get; init; }

    /// <summary>1-based.</summary>
    public int? OwnerMessagesRank { get; init; }

    /// <summary>An owner who never wrote reads 0; null only without a message.</summary>
    public double? OwnerShareOfMessages => All.MessagesCount > 0 ? 100.0 * Owner.MessagesCount / All.MessagesCount : null;

    public double? OwnerShareOfChars => All.CharsCount > 0 ? 100.0 * Owner.CharsCount / All.CharsCount : null;

    public double? GroupGini { get; init; }
}
