using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Text.Json;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Persisted as a JWT claim, in UI units; defaults mirror <see cref="StatisticsConstants"/>.</summary>
public sealed record StatisticsSettings
{
    /// <summary>Below 3 a breakdown is barely a ranking; past 25 the fold stops keeping charts legible.</summary>
    public const int MinGroupTopMembers = 3;
    public const int MaxGroupTopMembers = 25;

    // Far past any use: a larger number only overflows a date or empties the statistic it sets.
    public const int MaxSessionPauseMinutes = 7 * 24 * 60;
    public const int MaxInitiativeGapHours = DaysInYear * 24;
    public const int MaxMonologueMinLength = 1_000;
    public const int MaxMicroMessageMaxLength = 10_000;
    public const int MaxLongMessageMinLength = 10_000;
    public const int MaxRapidFireMaxGapSeconds = 60 * 60;
    public const int MaxRapidFireMinBurstSize = 1_000;
    public const int MaxRapidFireMaxMedianWords = 1_000;
    public const int MaxTopPostsCount = 1_000;
    public const int MaxErrWindowPosts = 10_000;
    public const int MaxMinViewsForRateMetrics = 1_000_000;
    public const int MaxCounterRefreshWindowDays = DaysInYear;

    private const int DaysInYear = 365;

    // Loading knobs the domain never reads, so not in StatisticsConstants.
    public const int DefaultCounterRefreshWindowDays = 90;

    /// <summary>Also the default: more in one load would be refused, and the posts past it keep older counters.</summary>
    public const int MaxCounterRefreshPosts = ProviderLimits.MessageCountersPerMinute;

    public const int MinGlobalTopChats = 3;
    public const int MaxGlobalTopChats = 25;

    /// <summary>0 disables the floor; the ceiling stops a hand-edited claim from hiding every chat.</summary>
    public const int MinGlobalMinMessagesPerChat = 0;
    public const int MaxGlobalMinMessagesPerChat = 1000;

    public const int MinGlobalMinMessagesPerLeague = MinGlobalMinMessagesPerChat;
    public const int MaxGlobalMinMessagesPerLeague = MaxGlobalMinMessagesPerChat;

    public int SessionPauseMinutes { get; init; } = (int)StatisticsConstants.Sessions.DefaultPauseThreshold.TotalMinutes;
    public int InitiativeGapHours { get; init; } = (int)StatisticsConstants.Initiative.DefaultGapThreshold.TotalHours;
    public int MonologueMinLength { get; init; } = StatisticsConstants.Monologue.DefaultMinLength;
    public int MicroMessageMaxLength { get; init; } = StatisticsConstants.Count.MicroMessageMaxLength;
    public int LongMessageMinLength { get; init; } = StatisticsConstants.Count.LongMessageMinLength;
    public int RapidFireMaxGapSeconds { get; init; } = (int)StatisticsConstants.RapidFire.DefaultMaxIntraBurstGap.TotalSeconds;
    public int RapidFireMinBurstSize { get; init; } = StatisticsConstants.RapidFire.DefaultMinBurstSize;
    public int RapidFireMaxMedianWords { get; init; } = StatisticsConstants.RapidFire.DefaultMaxMedianWordsPerMessage;
    public int DayStartHour { get; init; } = StatisticsConstants.Days.DefaultStartHour;

    public DayBoundary DayBoundary => new(Math.Clamp(DayStartHour, 0, 23));

    public int TopPostsCount { get; init; } = StatisticsConstants.Channel.DefaultTopPostsCount;

    /// <summary>The most-recent N posts behind the windowed channel reach rate.</summary>
    public int ErrWindowPosts { get; init; } = StatisticsConstants.Channel.DefaultErrWindowPosts;

    public int MinViewsForRateMetrics { get; init; } = StatisticsConstants.Channel.DefaultMinViewsForRateMetrics;

    /// <summary>Posts newer than this get their counters re-fetched on every channel load. Loading-only: not mapped in
    /// <see cref="ToConfiguration"/>; read the clamped <see cref="EffectiveCounterRefreshWindowDays"/>.</summary>
    public int CounterRefreshWindowDays { get; init; } = DefaultCounterRefreshWindowDays;

    /// <summary>Newest-first within the window, bounding the refresh to ≤ cap ÷ 100 API calls.</summary>
    public int CounterRefreshMaxPosts { get; init; } = MaxCounterRefreshPosts;

    public int EffectiveCounterRefreshWindowDays => Math.Clamp(CounterRefreshWindowDays, 1, MaxCounterRefreshWindowDays);

    public int EffectiveCounterRefreshMaxPosts => Math.Clamp(CounterRefreshMaxPosts, 1, MaxCounterRefreshPosts);

    /// <summary>Presentation-only: not in <see cref="ToConfiguration"/>, so it never triggers a recompute.</summary>
    public int GroupTopMembers { get; init; } = GroupPresentationContext.DefaultTopK;

    public int EffectiveGroupTopMembers => Math.Clamp(GroupTopMembers, MinGroupTopMembers, MaxGroupTopMembers);

    public int GlobalTopChats { get; init; } = GlobalPresentationContext.DefaultTopChats;

    public int EffectiveGlobalTopChats => Math.Clamp(GlobalTopChats, MinGlobalTopChats, MaxGlobalTopChats);

    /// <summary>A picker default: never overrides an explicit selection, so it changes no computed statistic.</summary>
    public bool GlobalExcludeBots { get; init; } = true;

    /// <summary>Below it a chat drops out of rankings but still counts toward every "All" total. Applied at merge
    /// time: a change re-merges the persisted summaries, never re-summarizes them.</summary>
    public int GlobalMinMessagesPerChat { get; init; } = StatisticsConstants.Global.DefaultMinMessagesPerChat;

    public int EffectiveGlobalMinMessagesPerChat => Math.Clamp(GlobalMinMessagesPerChat, MinGlobalMinMessagesPerChat, MaxGlobalMinMessagesPerChat);

    /// <summary>The leagues' own floor on top of <see cref="GlobalMinMessagesPerChat"/>, merge-time too.</summary>
    public int GlobalMinMessagesPerLeague { get; init; } = StatisticsConstants.Global.DefaultMinMessagesPerLeague;

    public int EffectiveGlobalMinMessagesPerLeague => Math.Clamp(GlobalMinMessagesPerLeague, MinGlobalMinMessagesPerLeague, MaxGlobalMinMessagesPerLeague);

    public static StatisticsSettings Default { get; } = new();

    // What is derived from the settings has no setter, and is not stored with them.
    private static readonly JsonSerializerOptions StoredSettings = new() { IgnoreReadOnlyProperties = true };

    public string Serialize() => JsonSerializer.Serialize(this, StoredSettings);

    public static StatisticsSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Default;

        try
        {
            return JsonSerializer.Deserialize<StatisticsSettings>(json) ?? Default;
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    public StatisticsConfiguration ToConfiguration() => new()
    {
        SessionPauseThreshold = TimeSpan.FromMinutes(Math.Clamp(SessionPauseMinutes, 1, MaxSessionPauseMinutes)),
        InitiativeGapThreshold = TimeSpan.FromHours(Math.Clamp(InitiativeGapHours, 1, MaxInitiativeGapHours)),
        MonologueMinLength = Math.Clamp(MonologueMinLength, 1, MaxMonologueMinLength),
        MicroMessageMaxLength = Math.Clamp(MicroMessageMaxLength, 1, MaxMicroMessageMaxLength),
        LongMessageMinLength = Math.Clamp(LongMessageMinLength, 1, MaxLongMessageMinLength),
        RapidFireMaxIntraBurstGap = TimeSpan.FromSeconds(Math.Clamp(RapidFireMaxGapSeconds, 1, MaxRapidFireMaxGapSeconds)),
        RapidFireMinBurstSize = Math.Clamp(RapidFireMinBurstSize, StatisticsConstants.RapidFire.MinBurstSize, MaxRapidFireMinBurstSize),
        RapidFireMaxMedianWordsPerMessage = Math.Clamp(RapidFireMaxMedianWords, 1, MaxRapidFireMaxMedianWords),
        DayBoundary = DayBoundary,
        TopPostsCount = Math.Clamp(TopPostsCount, 1, MaxTopPostsCount),
        ErrWindowPosts = Math.Clamp(ErrWindowPosts, 1, MaxErrWindowPosts),
        MinViewsForRateMetrics = Math.Clamp(MinViewsForRateMetrics, 1, MaxMinViewsForRateMetrics),
    };
}
