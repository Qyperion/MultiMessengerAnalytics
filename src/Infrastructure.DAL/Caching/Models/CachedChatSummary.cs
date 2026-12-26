using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

/// <summary>Versioned by <see cref="ChatSummary.SchemaVersion"/> alone, so a bump invalidates only summaries, never
/// cached chunks.</summary>
[ProtoContract(SkipConstructor = true)]
public record CachedChatSummary
{
    [ProtoMember(1)] public int SchemaVersion { get; set; }
    [ProtoMember(2)] public string DialogId { get; set; } = string.Empty;
    [ProtoMember(3)] public DialogKind DialogKind { get; set; }
    [ProtoMember(4)] public string Name { get; set; } = string.Empty;
    [ProtoMember(5)] public string LastMessageId { get; set; } = string.Empty;
    [ProtoMember(6)] public string SettingsHash { get; set; } = string.Empty;
    [ProtoMember(7)] public DateTime SummarizedAtUtc { get; set; }
    [ProtoMember(8)] public string? ZonesKey { get; set; }

    // Protobuf omits an unset side; a deserialized envelope may carry null, restored in ToStored.
    [ProtoMember(9)] public CachedChatSummarySide? Owner { get; set; }
    [ProtoMember(10)] public CachedChatSummarySide? Others { get; set; }
    [ProtoMember(11)] public CachedChatSummarySide? All { get; set; }

    [ProtoMember(12)] public DateTime FirstMessageDate { get; set; }
    [ProtoMember(13)] public DateTime LastMessageDate { get; set; }
    [ProtoMember(14)] public int ActiveDaysCount { get; set; }
    [ProtoMember(15)] public int LongestStreakDays { get; set; }
    [ProtoMember(16)] public DateTime? LongestStreakStart { get; set; }
    [ProtoMember(17)] public DateTime? LongestStreakEnd { get; set; }

    [ProtoMember(18)] public double BalanceScore { get; set; }
    [ProtoMember(19)] public double? OwnerInitiativeSharePercentage { get; set; }
    [ProtoMember(20)] public TimeSpan? OwnerTurnGapMedian { get; set; }
    [ProtoMember(21)] public TimeSpan? OthersTurnGapMedian { get; set; }
    [ProtoMember(22)] public double? QuestionRatePercentage { get; set; }
    [ProtoMember(23)] public double? OwnerPeerStyleSimilarity { get; set; }

    [ProtoMember(24)] public DateTime? BiggestDayDate { get; set; }
    [ProtoMember(25)] public int? BiggestDayMessagesCount { get; set; }
    [ProtoMember(26)] public int? LongestMessageChars { get; set; }
    [ProtoMember(27)] public string? LongestMessagePreview { get; set; }
    [ProtoMember(28)] public bool? LongestMessageIsOwner { get; set; }
    [ProtoMember(29)] public int? LongestCallSeconds { get; set; }
    [ProtoMember(30)] public int? MostReactedMessageReactions { get; set; }
    [ProtoMember(31)] public string? MostReactedMessagePreview { get; set; }

    [ProtoMember(32)] public int? ParticipantsCount { get; set; }
    [ProtoMember(33)] public int? OwnerMessagesRank { get; set; }
    // Member 34 held the owner's share of a group's messages, now read off the sides; its number stays taken.
    [ProtoMember(35)] public double? GroupGini { get; set; }

    [ProtoMember(36)] public string? ContentStamp { get; set; }
    [ProtoMember(37)] public SourceData? KnownData { get; set; }

    // Protobuf omits an empty array, so this one and those below deserialize as null; ToStored restores them.
    [ProtoMember(38)] public CachedChatSummaryOwnerDay[]? OwnerDays { get; set; }

    [ProtoMember(39)] public double? OwnerVocabularyRichness { get; set; }
    [ProtoMember(40)] public double? OthersVocabularyRichness { get; set; }
    [ProtoMember(41)] public double? BurstinessWithinDay { get; set; }

    [ProtoMember(42)] public CachedChatSummaryAuthor[]? Authors { get; set; }
    [ProtoMember(43)] public CachedChatSummaryForwardSource[]? OwnerForwardSources { get; set; }
    [ProtoMember(44)] public CachedChatSummarySharedItem[]? SharedItems { get; set; }
    [ProtoMember(45)] public CachedChatSummaryStickerPack[]? OwnerStickerPacks { get; set; }

    [ProtoMember(46)] public DateTime? CoveredLastMessageDate { get; set; }

    public static CachedChatSummary FromSummary(ChatSummary summary, DateTime summarizedAtUtc) => new()
    {
        SchemaVersion = summary.SchemaVersion,
        DialogId = summary.DialogId,
        DialogKind = summary.DialogKind,
        Name = summary.Name,
        LastMessageId = summary.LastMessageId,
        CoveredLastMessageDate = summary.CoveredLastMessageDate,
        ContentStamp = summary.ContentStamp,
        KnownData = summary.KnownData,
        SettingsHash = summary.SettingsHash,
        ZonesKey = summary.ZonesKey,
        SummarizedAtUtc = summarizedAtUtc,

        Owner = CachedChatSummarySide.FromSide(summary.Owner),
        Others = CachedChatSummarySide.FromSide(summary.Others),
        All = CachedChatSummarySide.FromSide(summary.All),

        FirstMessageDate = summary.FirstMessageDate,
        LastMessageDate = summary.LastMessageDate,
        ActiveDaysCount = summary.ActiveDaysCount,
        OwnerDays = [.. summary.OwnerDays.Select(day => new CachedChatSummaryOwnerDay
        {
            Day = day.Day,
            FirstMinute = day.FirstMinute,
            LastMinute = day.LastMinute,
        })],
        LongestStreakDays = summary.LongestStreakDays,
        LongestStreakStart = summary.LongestStreakStart,
        LongestStreakEnd = summary.LongestStreakEnd,

        BalanceScore = summary.BalanceScore,
        OwnerInitiativeSharePercentage = summary.OwnerInitiativeSharePercentage,
        OwnerTurnGapMedian = summary.OwnerTurnGapMedian,
        OthersTurnGapMedian = summary.OthersTurnGapMedian,
        QuestionRatePercentage = summary.QuestionRatePercentage,
        OwnerPeerStyleSimilarity = summary.OwnerPeerStyleSimilarity,
        OwnerVocabularyRichness = summary.OwnerVocabularyRichness,
        OthersVocabularyRichness = summary.OthersVocabularyRichness,
        BurstinessWithinDay = summary.BurstinessWithinDay,
        Authors = [.. summary.Authors.Select(CachedChatSummaryAuthor.FromAuthor)],
        OwnerForwardSources = [.. summary.OwnerForwardSources.Select(CachedChatSummaryForwardSource.FromSource)],
        SharedItems = [.. summary.SharedItems.Select(CachedChatSummarySharedItem.FromItem)],
        OwnerStickerPacks = [.. summary.OwnerStickerPacks.Select(CachedChatSummaryStickerPack.FromPack)],

        BiggestDayDate = summary.BiggestDayDate,
        BiggestDayMessagesCount = summary.BiggestDayMessagesCount,
        LongestMessageChars = summary.LongestMessageChars,
        LongestMessagePreview = summary.LongestMessagePreview,
        LongestMessageIsOwner = summary.LongestMessageIsOwner,
        LongestCallSeconds = summary.LongestCallSeconds,
        MostReactedMessageReactions = summary.MostReactedMessageReactions,
        MostReactedMessagePreview = summary.MostReactedMessagePreview,

        ParticipantsCount = summary.ParticipantsCount,
        OwnerMessagesRank = summary.OwnerMessagesRank,
        GroupGini = summary.GroupGini,
    };

    public StoredChatSummary ToStored() => new()
    {
        SummarizedAtUtc = SummarizedAtUtc,
        Summary = new ChatSummary
        {
            SchemaVersion = SchemaVersion,
            DialogId = DialogId,
            DialogKind = DialogKind,
            Name = Name,
            LastMessageId = LastMessageId,
            CoveredLastMessageDate = CoveredLastMessageDate,
            ContentStamp = ContentStamp,
            KnownData = KnownData,
            SettingsHash = SettingsHash,
            ZonesKey = ZonesKey,

            Owner = Owner?.ToSide() ?? new ChatSummarySide(),
            Others = Others?.ToSide() ?? new ChatSummarySide(),
            All = All?.ToSide() ?? new ChatSummarySide(),

            FirstMessageDate = FirstMessageDate,
            LastMessageDate = LastMessageDate,
            ActiveDaysCount = ActiveDaysCount,
            OwnerDays = OwnerDays?.Select(OwnerDayOf).ToList() ?? [],
            LongestStreakDays = LongestStreakDays,
            LongestStreakStart = LongestStreakStart,
            LongestStreakEnd = LongestStreakEnd,

            BalanceScore = BalanceScore,
            OwnerInitiativeSharePercentage = OwnerInitiativeSharePercentage,
            OwnerTurnGapMedian = OwnerTurnGapMedian,
            OthersTurnGapMedian = OthersTurnGapMedian,
            QuestionRatePercentage = QuestionRatePercentage,
            OwnerPeerStyleSimilarity = OwnerPeerStyleSimilarity,
            OwnerVocabularyRichness = OwnerVocabularyRichness,
            OthersVocabularyRichness = OthersVocabularyRichness,
            BurstinessWithinDay = BurstinessWithinDay,
            Authors = Authors?.Select(author => author.ToAuthor()).ToList() ?? [],
            OwnerForwardSources = OwnerForwardSources?.Select(source => source.ToSource()).ToList() ?? [],
            SharedItems = SharedItems?.Select(item => item.ToItem()).ToList() ?? [],
            OwnerStickerPacks = OwnerStickerPacks?.Select(pack => pack.ToPack()).ToList() ?? [],

            BiggestDayDate = BiggestDayDate,
            BiggestDayMessagesCount = BiggestDayMessagesCount,
            LongestMessageChars = LongestMessageChars,
            LongestMessagePreview = LongestMessagePreview,
            LongestMessageIsOwner = LongestMessageIsOwner,
            LongestCallSeconds = LongestCallSeconds,
            MostReactedMessageReactions = MostReactedMessageReactions,
            MostReactedMessagePreview = MostReactedMessagePreview,

            ParticipantsCount = ParticipantsCount,
            OwnerMessagesRank = OwnerMessagesRank,
            GroupGini = GroupGini,
        },
    };

    private static ChatSummaryOwnerDay OwnerDayOf(CachedChatSummaryOwnerDay day) => new()
    {
        Day = day.Day,
        FirstMinute = day.FirstMinute,
        LastMinute = day.LastMinute,
    };
}
