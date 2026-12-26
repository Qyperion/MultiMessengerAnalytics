using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models.Wrapped;

/// <summary>
/// Read off the year's period slice, so every number matches the tabs. Days follow the day boundary; months and hours
/// keep to the clock, so the monthly counts leave out New Year's night past midnight.
/// </summary>
public sealed record WrappedYearData
{
    public int Year { get; init; }
    public DialogKind Kind { get; init; }
    public required string RecipientName { get; init; }
    public IReadOnlyList<int> AvailableYears { get; init; } = [];

    public bool HasData { get; init; }

    /// <summary>Set by the page, which knows today; the builder has no clock. The last day the data reaches in the year
    /// it ends in: today, or the last day of an imported export; null for an earlier year.</summary>
    public DateTime? CoveredTo { get; init; }

    /// <summary>Set by the page. False for an imported export, which gets no newer messages.</summary>
    public bool HistoryGoesOn { get; init; } = true;

    public bool IsCurrentYear => HistoryGoesOn && CoveredTo is not null;

    public TimeSpan DayStart { get; init; }

    /// <summary>False where message times are known only to the minute: answer times then read in whole minutes.</summary>
    public bool TimesToTheSecond { get; init; } = true;

    /// <summary>Present even in a year the owner wrote nothing, with zeros.</summary>
    public required WrappedPerson Owner { get; init; }

    /// <summary>Present even in a year they wrote nothing; null in a group and in a chat whose other side the history
    /// does not know: it never wrote.</summary>
    public WrappedPerson? Partner { get; init; }

    /// <summary>Judged on the whole history, as the chat's page judges it: the partner may not write in this year.</summary>
    public bool IsBotDialog { get; init; }

    /// <summary>Includes the owner and the partner even without messages; most messages first.</summary>
    public IReadOnlyList<WrappedPerson> People { get; init; } = [];

    /// <summary>Set by the page; a member folded onto the neutral is left out; empty in a private chat.</summary>
    public IReadOnlyDictionary<string, string> MemberColors { get; init; } = new Dictionary<string, string>();

    /// <summary>As the chat's own pages count them: no service message is anyone's.</summary>
    public int TotalMessages { get; init; }

    /// <summary>Twelve months, January first.</summary>
    public IReadOnlyList<int> MonthlyMessages { get; init; } = [];

    /// <summary>Twenty-four hours, midnight first.</summary>
    public IReadOnlyList<int> HourlyMessages { get; init; } = [];

    public DayOfWeek? BusiestWeekday { get; init; }

    public double SyncScorePercentage { get; init; }

    /// <summary>Words of at least <see cref="StatisticsConstants.Words.DefaultMinWordLength"/> letters; common words left
    /// out unless the user shows them.</summary>
    public IReadOnlyList<WordElement> TopWords { get; init; } = [];

    public WordElement? WordOfTheYear { get; init; }

    public EmojiElement? TopEmoji { get; init; }

    public int PhotosCount { get; init; }
    public int VideosCount { get; init; }

    /// <summary>Names the messenger on the cover of a private chat's deck.</summary>
    public string MessengerName { get; init; } = ProviderProfile.UnnamedMessenger;

    public int VoiceMessagesCount { get; init; }
    public int VideoMessagesCount { get; init; }

    /// <summary>Of the recordings whose length is known.</summary>
    public TimeSpan VoiceAndVideoDuration { get; init; }

    public TimeSpan TotalCallTime { get; init; }
    public int LongestCallSeconds { get; init; }
    public int TotalCallsCount { get; init; }

    /// <summary>Of the calls whose length is known, as the Calls tab's average: a missed call is not among them.</summary>
    public TimeSpan AverageCallTime { get; init; }
    public int TimedCallsCount { get; init; }

    /// <summary>Grouped as Links by host groups them.</summary>
    public IReadOnlyList<WrappedSite> TopSites { get; init; } = [];

    public int LinksCount { get; init; }

    public int LinkedSitesCount { get; init; }

    public WrappedPhotoDay? PhotoDay { get; init; }

    public int RepliesCount { get; init; }

    /// <summary>Custom emoji fold into one placeholder entry, as on the Reactions tab.</summary>
    public IReadOnlyList<ReactionSummary> TopReactions { get; init; } = [];

    public ReactionSummary? TopReaction => TopReactions.Count > 0 ? TopReactions[0] : null;

    public int SessionsCount { get; init; }

    public int ConversationTransitionsCount { get; init; }

    /// <summary>By messages, not duration.</summary>
    public WrappedSession? LongestSession { get; init; }

    /// <summary>Everyone's days.</summary>
    public WrappedCalendar Calendar { get; init; } = WrappedCalendar.Empty;

    /// <summary>Group only: everyone's days would credit the owner with days only others wrote on.</summary>
    public WrappedCalendar? OwnerCalendar { get; init; }

    public WrappedCalendar PersonalCalendar => Kind == DialogKind.Group ? OwnerCalendar ?? WrappedCalendar.Empty : Calendar;

    public WrappedMessage? FirstMessage { get; init; }

    /// <summary><see cref="WrappedMessage.Count"/> holds its characters.</summary>
    public WrappedMessage? LongestMessage { get; init; }

    /// <summary>Null with a day boundary at midnight, which leaves no night to the old day.</summary>
    public WrappedNightTalks? NightTalks { get; init; }

    public WrappedPreviousYear? PreviousYear { get; init; }

    public WrappedMilestones? Milestones { get; init; }

    /// <summary>Calendar years, as the Year over year tab counts them; oldest first.</summary>
    public IReadOnlyList<WrappedYearWord> WordsOfTheYears { get; init; } = [];

    public WrappedGroupYear? InGroup { get; init; }

    public StyleComparisonData? StyleComparison { get; init; }

    public static WrappedYearData Empty(int year, string recipientName, IReadOnlyList<int> availableYears, WrappedPerson owner) =>
        new()
        {
            Year = year,
            RecipientName = recipientName,
            AvailableYears = availableYears,
            HasData = false,
            Owner = owner,
        };
}

/// <summary>Rates and medians are null below the floors the tabs report them from.</summary>
public sealed record WrappedPerson
{
    /// <summary>Stands for the owner's name; mid-sentence the owner is "you".</summary>
    public const string OwnerLabel = "You";

    public required string UserId { get; init; }
    public required string Name { get; init; }
    public bool IsOwner { get; init; }

    public int Messages { get; init; }

    /// <summary>A fraction of <see cref="WrappedYearData.TotalMessages"/>.</summary>
    public double Share { get; init; }

    public int Words { get; init; }

    /// <summary>Null below <see cref="StatisticsDisplayConstants.Wrapped.MinTextMessagesForLength"/> text messages.</summary>
    public double? MeanMessageLength { get; init; }

    /// <inheritdoc cref="WrappedYearData.MonthlyMessages"/>
    public IReadOnlyList<int> MonthlyMessages { get; init; } = [];

    /// <inheritdoc cref="WrappedYearData.HourlyMessages"/>
    public IReadOnlyList<int> HourlyMessages { get; init; } = [];

    /// <inheritdoc cref="WrappedYearData.TopWords"/>
    public IReadOnlyList<WordElement> TopWords { get; init; } = [];

    /// <summary>Used at least <see cref="StatisticsConstants.Words.ExclusiveWordsMinCount"/> times by this side and never
    /// by the other; private chats only.</summary>
    public IReadOnlyList<WordElement> ExclusiveWords { get; init; } = [];

    /// <summary>The year's first conversation follows no pause and counts for nobody.</summary>
    public int ConversationsStarted { get; init; }

    public int ConversationsEnded { get; init; }

    public int DaysOpened { get; init; }
    public int DaysClosed { get; init; }

    /// <summary>A time of day, over the days this person opened; zero without one.</summary>
    public TimeSpan AverageFirstMessageTime { get; init; }

    /// <summary>A time of day, over the days this person closed; zero without one.</summary>
    public TimeSpan AverageLastMessageTime { get; init; }

    /// <summary>Turns answered inside a conversation, as Conversational response time counts them.</summary>
    public int ConversationalReplies { get; init; }

    public TimeSpan? ConversationalReplyMedian { get; init; }

    /// <inheritdoc cref="WrappedNightTalks"/>
    public int NightMessages { get; init; }

    /// <summary>The reactions on the other side's messages, not on its own; private chats only.</summary>
    public int ReactionsGiven { get; init; }

    /// <summary>Private chats only.</summary>
    public ReactionSummary? FavoriteReaction { get; init; }
}

public sealed record WrappedCalendar
{
    public static WrappedCalendar Empty { get; } = new();

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<WrappedDay> Days { get; init; } = [];

    public int DaysWithMessages => Days.Count;

    public WrappedDay? BiggestDay { get; init; }
    public TimePeriod? LongestStreak { get; init; }
    public TimePeriod? LongestSilence { get; init; }
}

public sealed record WrappedDay(DateTime Day, int Messages, string FirstMessageId);

public sealed record WrappedSession
{
    /// <summary>The statistics day it started on.</summary>
    public DateTime Day { get; init; }

    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public TimeSpan Duration => End - Start;
    public int Messages { get; init; }
    public int AuthorsCount { get; init; }
    public required string FirstMessageId { get; init; }
    public required string StarterUserId { get; init; }
    public required string StarterName { get; init; }
    public required string CloserUserId { get; init; }
    public required string CloserName { get; init; }
}

public sealed record WrappedMessage
{
    public required string MessageId { get; init; }
    public required string UserId { get; init; }
    public required string Name { get; init; }

    /// <summary>The statistics day it was sent on: what a slide prints without the time.</summary>
    public required DateTime Day { get; init; }

    public DateTime Date { get; init; }

    /// <summary>Empty for a message without text.</summary>
    public required string Preview { get; init; }

    /// <summary>Characters, replies or reactions, whichever the message stands out by; 0 when none.</summary>
    public int Count { get; init; }
}

/// <summary>Messages written from midnight up to <see cref="End"/>, which still belong to the day before.</summary>
public sealed record WrappedNightTalks
{
    public int Messages { get; init; }

    /// <summary>The day boundary, or the morning before a later one.</summary>
    public required TimeSpan End { get; init; }

    /// <summary>The message nearest the end of the night.</summary>
    public required WrappedMessage Latest { get; init; }

    /// <summary>The busiest nights, oldest first.</summary>
    public IReadOnlyList<WrappedLateNight> BusiestNights { get; init; } = [];
}

/// <param name="Day">The statistics day the night belongs to: the evening before it.</param>
public sealed record WrappedLateNight(DateTime Day, IReadOnlyList<WrappedNightMessage> Messages);

/// <param name="Time">After midnight.</param>
public sealed record WrappedNightMessage(TimeSpan Time, string UserId);

public sealed record WrappedPhotoDay
{
    /// <summary>The statistics day, from one day boundary to the next.</summary>
    public DateTime Day { get; init; }

    public IReadOnlyList<WrappedPhoto> Photos { get; init; } = [];

    /// <summary>The day's first photo.</summary>
    public required string FirstMessageId { get; init; }
}

/// <param name="UserId">Empty for a photo without a sender.</param>
public sealed record WrappedPhoto(DateTime Date, string UserId);

public sealed record WrappedMemberCount(string UserId, string Name, int Count);

public sealed record WrappedSite(string Host, int Links);

public sealed record WrappedYearWord(int Year, string Word);

public sealed record WrappedPreviousYear
{
    public int Year { get; init; }
    public int Messages { get; init; }

    /// <inheritdoc cref="WrappedYearData.MonthlyMessages"/>
    public IReadOnlyList<int> MonthlyMessages { get; init; } = [];

    public double ChangePercentage { get; init; }

    /// <summary>Set when the chat began partway through the previous year.</summary>
    public DateTime? CoveredFrom { get; init; }
}

public sealed record WrappedMilestones
{
    public DateTime FirstDay { get; init; }

    /// <summary>1 for the year the chat began in.</summary>
    public int YearNumber { get; init; }

    /// <summary>The largest multiple of <see cref="StatisticsDisplayConstants.Wrapped.MajorMilestoneStepMessages"/>
    /// crossed in the year, else of <see cref="StatisticsDisplayConstants.Wrapped.MilestoneStepMessages"/>; null when
    /// none.</summary>
    public int? Milestone { get; init; }

    public DateTime? MilestoneDay { get; init; }

    /// <summary>Empty years as zeros.</summary>
    public IReadOnlyList<WrappedYearTotal> Years { get; init; } = [];
}

public sealed record WrappedYearTotal(int Year, int Messages);

public sealed record StyleComparisonData(double OwnerMeanMessageLength, double RestOfTheGroupMeanMessageLength);

public sealed record ReactionSummary(string Emoji, int Count);

/// <summary>Replies pair messages of the year only; equal counts go to whoever replied first.</summary>
public sealed record WrappedGroupYear
{
    /// <summary>The owner's place in the member leaderboard of the year.</summary>
    public int OwnerRank { get; init; }

    /// <summary>Another member wrote exactly as many, so the places of the two say nothing.</summary>
    public bool OwnerIsTied { get; init; }

    public int AuthorsCount { get; init; }

    public int RepliesReceived { get; init; }
    public int RepliesSent { get; init; }

    public IReadOnlyList<WrappedMemberCount> Repliers { get; init; } = [];

    public IReadOnlyList<WrappedMemberCount> RepliedTo { get; init; } = [];

    public WrappedMemberCount? TopReplier =>
        Repliers is [var top, ..] && top.Count >= StatisticsDisplayConstants.Wrapped.MinRepliesFromTopReplier ? top : null;

    public int SessionsWithOwner { get; init; }

    /// <summary><see cref="WrappedMessage.Count"/> holds its replies.</summary>
    public WrappedMessage? MostRepliedMessage { get; init; }

    /// <summary><see cref="WrappedMessage.Count"/> holds its reactions.</summary>
    public WrappedMessage? MostReactedMessage { get; init; }
}
