using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis;

/// <summary>
/// A threshold or top-N that two classes or a page read lives here; one that only its own class reads may stay a named
/// constant of that class. Display-only counts (UI Top-N, page sizes) go to <c>StatisticsDisplayConstants</c>.
/// </summary>
public static class StatisticsConstants
{
    public static class Count
    {
        public const int MicroMessageMaxLength = 5;
        public const int LongMessageMinLength = 200;

        // Message length (chars) that counts as full writing effort; longer saturates the score.
        public const double EffortNormalizationDivisor = 250;

        public const double EffortMeanLengthWeight = 0.5;
        public const double EffortLongShareWeight = 1 - EffortMeanLengthWeight;
    }

    public static class Vocabulary
    {
        /// <summary>The window of vocabulary richness, in words; a text with fewer words has none.</summary>
        public const int RichnessWindowWords = 500;
    }

    public static class TopMessages
    {
        /// <summary>Ascending; a cut-off above the message count is skipped.</summary>
        public static readonly int[] TopCounts = [10, 50, 250, 1000];
    }

    public static class Reactions
    {
        public const int TopReactionsCount = 50;
        public const int TopReactionsPerTypeCount = 10;
        public const int MostReactedMediaCount = 10;
        public const int MinReactionsForMostReactedMedia = 2;

        // A person's or a year's handful of reactions swings its kinds from one extreme to another.
        public const int MinReactionsForKindShares = 20;
    }

    public static class Influence
    {
        public const int TopReceivedReactionsCount = 5;
        public const int TopFansCount = 8;
    }

    public static class Days
    {
        // Messages before this hour count toward the previous day, so a talk past midnight stays with its evening.
        public const int DefaultStartHour = 4;
    }

    public static class Sessions
    {
        public static readonly TimeSpan DefaultPauseThreshold = TimeSpan.FromMinutes(60);

        /// <summary>Ascending, matched as messages count &lt;= MaxCount.</summary>
        public static readonly (string Label, int MaxCount)[] LengthBuckets =
        [
            ("1", 1),
            ("2–5", 5),
            ("6–15", 15),
            ("16–50", 50),
            ("51–200", 200),
            ("201+", int.MaxValue),
        ];

        public static readonly MinuteBuckets DurationBuckets = new(5, 15, 30, 60, 60 * 3, 60 * 6);
    }

    public static class Rhythm
    {
        public const int MinGaps = 50;

        public const int LongBreakDays = 30;

        public const double EvenBelow = 0.45;

        public const double SharpAbove = 0.65;
    }

    public static class Initiative
    {
        public static readonly TimeSpan DefaultGapThreshold = TimeSpan.FromHours(6);
    }

    public static class Monologue
    {
        public const int DefaultMinLength = 3;

        public static readonly (int Min, int Max)[] LengthBuckets =
        [
            (1, 1),
            (2, 2),
            (3, 5),
            (6, 10),
            (11, 20),
            (21, int.MaxValue),
        ];
    }

    public static class FollowUps
    {
        public static readonly TimeSpan MinGap = TimeSpan.FromHours(1);
        /// <summary>Statistics days without a message between two of one author's messages, counted as a silence is.</summary>
        public const int SilenceMinDays = 3;
        public const int TopRewritesCount = 10;
        public const int TopRunsCount = 10;
        public const int MinRunFollowUps = 2;
        public const int MinTurnsPerYear = 30;
    }

    public static class Edits
    {
        public const double QuickEditUnderMinutes = 1;
        public const double LateEditMinMinutes = 60;

        public static readonly MinuteBuckets TimeBuckets = new(1, 5, 30, 60, 60 * 12, 60 * 24);
    }

    public static class Replies
    {
        public static readonly MinuteBuckets TimeBuckets = new(1, 5, 30, 60 * 2, 60 * 12, 60 * 24);
    }

    public static class Calls
    {
        public static readonly MinuteBuckets DurationBuckets = new(1, 5, 30, 60, 60 * 3);
        public static readonly TimeSpan GroupCallLeftOpenAfter = TimeSpan.FromDays(1);
    }

    public static class Forwards
    {
        public const double SameDayUnderDays = 1;
        public const double WeekUnderDays = 7;
        public const double MonthUnderDays = 30;
    }

    public static class ResponseLatency
    {
        public const int MinTurnsForMedian = 5;

        // No hour mark: an answer past the session pause (1 h by default) re-opens the conversation, so every turn is within it.
        public static readonly TimeSpan QuickAnswer = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan QuarterHourAnswer = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan HalfHourAnswer = TimeSpan.FromMinutes(30);
        public const double TailPercentile = 0.9;
    }

    public static class RapidFire
    {
        // Minutes-scale would merge ordinary texting into bursts.
        public static readonly TimeSpan DefaultMaxIntraBurstGap = TimeSpan.FromSeconds(45);

        public const int DefaultMinBurstSize = 3;
        public const int MinBurstSize = 2;

        // Word-based, not char-based, so it holds across languages with different word lengths.
        public const int DefaultMaxMedianWordsPerMessage = 4;
    }

    public static class Writing
    {
        public const double ShoutingUppercaseThreshold = 0.5;
        public const int ShoutingMinMessageLength = 5;

        // In chars, not words.
        public const int MinSentenceLength = 4;
    }

    public static class Words
    {
        public const int MaxTopItems = 1000;

        /// <summary>Shared by every word ranking, so one word leads everywhere it is ranked.</summary>
        public const int DefaultMinWordLength = 3;

        /// <summary>A word or emoji used once or twice is no habit, so no top one is named below this.</summary>
        public const int MinTopUses = 3;

        /// <summary>A word only one side uses counts as theirs from this many uses.</summary>
        public const int ExclusiveWordsMinCount = 5;

        // Share (0..1) of a chat's words a language's list must newly cover to hide its common words. Measured on
        // OpenSubtitles, October 2026: a foreign list covers up to 1.0 % of a text, a tenth-share language 4.9 %.
        public const double MinCommonWordsLanguageShare = 0.02;

        // The same for each list after the first, which counts only the words the lists before it do not hold: clear of
        // the foreign lists above and of English mixed into a Ukrainian group (0.66 % on a live chat, December 2026), it
        // still takes a Ukrainian speaker's words in a Russian group (1.9 %).
        public const double MinCommonWordsAddedLanguageShare = 0.015;

        // In a chat of a few dozen words a single "will", which the English list lacks, is that share for German.
        public const int MinCommonWordsAddedLanguageUses = 5;
    }

    public static class SignatureWords
    {
        // The "Fightin' Words" prior, in pseudo-words spread as the whole chat's word shares.
        public const double PriorStrength = 1_000;
        public const int MinWordLength = Words.DefaultMinWordLength;
        public const int MinWordUses = 5;
        public const double MinScore = 2;
        public const int TopWordsCount = 10;

        public const int MinPhraseWords = 2;
        public const int MinPhraseRepeats = 3;
        public const int TopPhrasesCount = 10;
    }

    public static class WordsByYear
    {
        public const int DefaultTopCount = 10;
    }

    public static class EmojiVariety
    {
        public const int TopShareCount = 5;
        public const int MinUses = 30;
    }

    /// <summary>A share of text messages that carry a habit — a text smiley, formatting — a person's or a year's.</summary>
    public static class TextHabits
    {
        /// <summary>A share of a handful of messages would outrank the people who wrote thousands.</summary>
        public const int MinTextMessagesForShare = 50;
    }

    public static class Stylometry
    {
        // Offset keeps ln(raw + offset) finite at zero. Spread is the typical gap between people: the population
        // standard deviation of ln(raw + offset) over every participant with MinTextMessagesPerSide text messages who
        // has a value for the dimension, a person once per chat. Measured 2026-11-25 over 83 participants of 24 private
        // chats and 2 groups (vocabulary richness: the 73 of them with a value); re-measure every spread by this rule
        // when a dimension's raw scale changes.
        public const double MeanMessageLengthLogOffset = 1;
        public const double MeanMessageLengthTypicalLogSpread = 1.137;
        public const double MeanSentenceLengthLogOffset = 1;
        public const double MeanSentenceLengthTypicalLogSpread = 0.500;
        public const double UppercaseLogOffset = 0.1;
        public const double UppercaseTypicalLogSpread = 0.590;
        public const double CommasLogOffset = 0.05;
        public const double CommasTypicalLogSpread = 0.621;
        public const double VocabularyRichnessLogOffset = 0.01;
        public const double VocabularyRichnessTypicalLogSpread = 0.110;
        public const double EmojiMessagesLogOffset = 0.05;
        public const double EmojiMessagesTypicalLogSpread = 1.808;
        public const double MultiPunctuationLogOffset = 0.05;
        public const double MultiPunctuationTypicalLogSpread = 1.664;
        public const double ShoutingLogOffset = 0.02;
        public const double ShoutingTypicalLogSpread = 1.579;

        // A dimension scores 1 − gap / SpreadsToZeroScore, its gap in typical spreads; within half a spread it is close.
        public const double SpreadsToZeroScore = 2;
        public const double CloseWithinSpreads = 0.5;
        public const double CloseDimensionScore = 1 - CloseWithinSpreads / SpreadsToZeroScore;
        public const int MinTextMessagesPerSide = 100;
    }

    public static class ActivitySynchrony
    {
        public const int TopActiveHoursPerUserCount = 3;
    }

    public static class Reciprocity
    {
        // A year of a few messages swings to an extreme, so it would always be "the least even year".
        public const int MinMessagesPerComparedYear = 100;
    }

    public static class MemberDynamics
    {
        public const int NewcomerWindowDays = 30;
    }

    /// <summary>Days before the corpus end, never the wall clock.</summary>
    public static class Recency
    {
        public const int ActiveWithinDays = 30;
        public const int FadingWithinDays = 90;
    }

    public static class Roles
    {
        // Starter: a share of the initiatives this multiple above the message share; the floor guards a lone one.
        public const double StarterInitiativeShareMultiplier = 2.0;
        public const int StarterMinInitiatives = 3;

        public const double ResponderSentToReceivedMultiplier = 2.0;
        public const int ResponderMinRepliesSent = 5;

        public const double BroadcasterMinMonologuePercentage = 25.0;
        public const double BroadcasterMaxRepliesReceivedPerMessage = 0.1;

        // Connector: betweenness in the top decile and above a floor that keeps float noise near zero out.
        public const double ConnectorTopFraction = 0.1;
        public const double ConnectorMinBetweenness = 0.05;

        public const double CompanionMinSessionShare = 0.60;
        public const double CompanionMaxMessageShare = 0.10;

        // When more badges qualify, the enum's declaration order decides.
        public const int MaxBadgesPerMember = 2;
    }

    public static class GroupRecords
    {
        public const int MinRepliesForRecord = 5;
        public const int MinMessagesForTimeRecord = 30;

        // Windows from the day start to EarlyBirdBefore and from NightOwlFrom to the next day start; with no member in
        // one, that record stays empty.
        public static readonly TimeSpan EarlyBirdBefore = TimeSpan.FromHours(10);
        public static readonly TimeSpan NightOwlFrom = TimeSpan.FromHours(22);
    }

    public static class Trends
    {
        public const int MinSessionsForPeriodMedian = 3;
        public const int MinRepliesForPeriodMedian = 3;
    }

    public static class Eras
    {
        public const int MinWeeksInEra = 8;

        // A shorter stretch between two eras, such as the holidays with a few quiet weeks after them, is an episode of the
        // eras around it rather than a lasting change.
        public const int MinWeeksOfInnerEra = 13;

        // Times the BIC price of a change, one mean per measure and the place of the change: the plain price cuts a
        // chat's history at every busy month.
        public const double FewerErasPenaltyFactor = 4;
        public const double BalancedPenaltyFactor = 2;
        public const double MoreErasPenaltyFactor = 1;

        // A measure known in fewer weeks has too few differences to read its noise from.
        public const int MinKnownWeeks = 6;

        // Softens the log of a count, so a week of two messages against one of none is not a leap.
        public const double VolumeSoftening = 4;

        // A share, a median or a mean of fewer says more about chance than about the week or the era.
        public const int MinMessagesForWeekShare = 5;
        public const int MinAnswersForWeekMedian = 5;
        public const int MinRestartsForWeekShare = 3;
        public const int MinTextMessagesForWeekLength = 5;
        public const int MinMessagesForEraShare = 20;
        public const int MinAnswersForEraMedian = 10;
        public const int MinRestartsForEraShare = 5;

        // The least move between two eras worth naming: a ratio of the higher level to the lower, or a distance.
        public const double MinVolumeRatio = 1.3;
        public const double MinShareShift = 0.07;
        public const double MinReplyTimeRatio = 1.4;
        public const double MinLengthRatio = 1.2;
        public const int MinLengthShiftChars = 5;
        public const double MinActiveMembersRatio = 1.25;
        public const double MinActiveMembersShift = 0.5;
    }

    public static class Takeaways
    {
        public const int MinMessages = 200;
        public const int MinHistoryDays = 30;
        public const int MinConversations = 10;

        // With two authors "who writes the most" only names the bigger of a pair.
        public const int MinAuthorsForMemberTakeaways = 3;

        // Reactions and replies together, in percent of the group's messages.
        public const double MinResponsesPercentOfMessages = 5;

        // The leader's lead over an even 50 % split, in percentage points.
        public const double NegligibleLeadPoints = 2;
        public const double SlightLeadPoints = 5;

        public const double NegligibleRatio = 1.1;

        // Over both compared years together.
        public const int MinYearChangeMessages = 100;
    }

    public static class Wrapped
    {
        public const int MaxNightRows = 6;

        /// <summary>From this hour a message is a morning's, however late the day is set to start.</summary>
        public const int NightEndHour = 6;
    }

    public static class Global
    {
        public const int TopLanguagesPerSide = 3;

        /// <summary>Smaller chats leave the cross-chat rankings but still count toward every merged total.</summary>
        public const int DefaultMinMessagesPerChat = 10;

        public const int DefaultMinMessagesPerLeague = 100;

        /// <summary>A group's summary keeps only this many of its busiest authors.</summary>
        public const int MaxSummaryAuthors = 200;
    }

    public static class PeriodChanges
    {
        public static IReadOnlyList<int> WindowDays { get; } = [30, 90, 365];

        public const int TopMoversCount = 5;
        public const int TopChatsCount = 10;

        /// <summary>The fewest messages before a chat that falls to none reads as gone silent.</summary>
        public const int SilentFloor = 20;

        /// <summary>The fewest messages a chat needs in one of the two windows to rank as grown or fallen: below it a swing of a
        /// few messages would read as a change.</summary>
        public const int MoverFloor = 20;
    }

    /// <summary>The owner's private chats over the last statistics days, cut into layers as in Dunbar's circles.</summary>
    public static class Circles
    {
        public const int WindowDays = 365;

        public static IReadOnlyList<int> LayerBounds { get; } = [5, 15, 50, 150];

        public static IReadOnlyList<int> TrustThresholds { get; } = [25, 100, 250, 1_000];
    }

    /// <summary>People besides the owner who wrote in several of the owner's groups.</summary>
    public static class SharedPeople
    {
        public const int MinGroups = 2;
        public const int MinSharedPeople = 3;
        public const int MaxPairs = 10;
    }

    public static class Signals
    {
        // A twelfth of a year, so every month block weighs the same.
        public const double DaysPerMonth = 365.0 / 12;

        // Longer is the Relationships "gone quiet" list's ground, which from a year on filled with long-faded chats.
        public const int QuietMinDays = 14;
        public const int QuietMaxDays = 120;

        // The silence against history days per active day.
        public const double QuietTypicalGapMultiplier = 4;
        public const int QuietMinActiveDays = 30;

        // Expected messages: the pace of this window before the last active day, times the days of silence.
        public const int QuietPaceWindowDays = 90;
        public const int QuietMinExpectedMessages = 30;

        // Either quiet rule needs a steady year before the silence, so a long-thinned or one-burst chat never reads as
        // a fresh break; a younger chat is judged on its own months, from three of them. A third is what three even months
        // hold each, so under half a year a month may hold up to half.
        public const int SteadyYearDays = 365;
        public const int SteadyMinActiveMonthsOfTwelve = 9;
        public const int SteadyMaxMonthShareDivisor = 3;
        public const int SteadyMinMonths = 3;
        public const int SteadyHalfYearMonths = 6;
        public const int SteadyMaxMonthShareDivisorUnderHalfYear = 2;

        // The window against the median month of the year before, so an old burst never makes a long-thinned chat look
        // cooling; a younger chat's baseline shrinks to its own history, down to the minimum.
        public const int CoolingWindowDays = 90;
        public const int CoolingBaselineDays = 365;
        public const int CoolingMinBaselineDays = 90;
        public const double CoolingMaxShareOfUsual = 0.4;
        public const int CoolingMinUsualMessagesPerMonth = 30;

        // The last full calendar month against this many months before it, and the chat must be at least that old.
        public const int BusierMinMonths = 6;
        public const int BusierMinMessages = 50;

        public const int ReturnedWithinDays = 14;
        public const int ReturnedMinPauseDays = 60;
        public const double ReturnedMedianGapMultiplier = 4;
        public const int ReturnedMinMessages = 3;

        public const int NewcomerMaxAgeDays = 180;
        public const int NewcomerWindowDays = 90;
        public const int NewcomerTopCount = 10;

        // Any run this long is a signal; a shorter one only as the chat's record, which ranks as if it were
        // StreakRecordRatio times the threshold.
        public const int StreakMinDays = 14;
        public const int StreakMinRecordDays = 7;
        public const double StreakRecordRatio = 1.5;

        // A bigger milestone ranks stronger: 1,000 messages give a strength of 0.09, 10,000 give 0.5.
        public const int MilestoneStepMessages = 1000;
        public const int MilestoneWindowDays = 30;
        public const double MilestoneStrengthScaleMessages = 10_000;
    }

    public static class Channel
    {
        public const int DefaultTopPostsCount = 10;

        /// <summary>Latest posts whose mean views over subscribers give the ERR, reflecting current reach.</summary>
        public const int DefaultErrWindowPosts = 30;

        public const int DefaultMinViewsForRateMetrics = 100;

        /// <summary>Percent of text posts a line must repeat in word for word to be the signature.</summary>
        public const int SignatureMinPostsPercent = 30;

        /// <summary>Of the posts with the signature's line, not of all posts. Well below <see cref="SignatureMinPostsPercent"/>:
        /// a footer whose address changed keeps the old one in ever fewer of its posts.</summary>
        public const int SignatureLinkMinPostsPercent = 10;

        public const int SignatureLinkMinPosts = 3;

        public const int SignatureMinTextPosts = 20;

        public static readonly MinuteBuckets PostGapBuckets = new(60, 60 * 6, 60 * 24, 60 * 24 * 7);
    }
}
