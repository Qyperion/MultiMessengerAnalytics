using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Display-only; the computation-side constants live in the Domain's <c>StatisticsConstants</c>.</summary>
public static class StatisticsDisplayConstants
{
    /// <summary>Spans of AntDesign's row, which divides into 24 columns.</summary>
    public static class GridSpans
    {
        public const int FullRow = 24;
        public const int HalfRow = FullRow / 2;
    }

    public static class TopLists
    {
        /// <summary>How many entries a ranked list of a tab names: file extensions, bots, commands, a member's partners,
        /// companions, words and emoji.</summary>
        public const int Rows = 10;
    }

    public static class Words
    {
        public const int TopComparisonCount = 20;
        public const int ExclusiveWordsMinCount = StatisticsConstants.Words.ExclusiveWordsMinCount;
        public const int OverflowWordLength = 10;
        public const int TopCharsEmojisCount = 30;
        public const int TopHashtagsCount = 40;
        public const int ExclusiveWordsTopCount = 50;
        public const int DefaultDisplayedWordsCount = 300;
        public const int WordsByLengthMaxRows = 100;
        public const int SmileyTrendMembers = 5;
    }

    public static class Links
    {
        /// <summary>Links have a long flat tail of hosts linked once or twice: folded into one tile it would outweigh the top, so the host treemap leaves it to the table.</summary>
        public const int TreemapTopHosts = 15;
    }

    public static class Reactions
    {
        public const int TopReactionsChartCount = 10;

        /// <summary>How many of a member's most given reactions a table or a bar names.</summary>
        public const int MostGivenShown = 3;
    }

    public static class Highlights
    {
        /// <summary>A single reaction is no record.</summary>
        public const int MinReactionsForMostReacted = 2;

        /// <summary>Also hides Word comparison's emoji chart when its busiest emoji falls short.</summary>
        public const int MinUsesForTopEmoji = StatisticsConstants.Words.MinTopUses;

        /// <summary>Also the word of a year, on Year over year and in Year Wrapped.</summary>
        public const int MinUsesForTopWord = StatisticsConstants.Words.MinTopUses;
    }

    public static class Interactions
    {
        /// <summary>Weaker direction ÷ stronger from which a pair reads as a back-and-forth.</summary>
        public const double MutualBalanceThreshold = 0.5;

        public const string ReciprocityTitle = "Reciprocity (0–1)";

        public const int TopPairRows = 15;

        public const int GraphTopMembers = 15;

        /// <summary>Telegram added reactions in December 2021, so an older group may have only a handful.</summary>
        public const int MinAttributedReactionsForSubTab = 10;
    }

    public static class Influence
    {
        /// <summary>One lucky message can manufacture a sky-high rate: the same floor as a person's share of text
        /// messages with a habit.</summary>
        public const int MinMessagesForEngagementRate = StatisticsConstants.TextHabits.MinTextMessagesForShare;
    }

    public static class Sessions
    {
        public const int LongestSessionsCount = 100;

        /// <summary>A shorter session's pace per hour is a few seconds blown up: two messages in 15 s read as 480.</summary>
        public static readonly TimeSpan MinDurationForPace = TimeSpan.FromMinutes(1);
    }

    public static class Calls
    {
        /// <summary>Fewer calls are a list, not a pattern over the days and hours.</summary>
        public const int MapMinCalls = 5;
    }

    public static class Dates
    {
        public const int TopPeriodsCount = 5;
        public const int MoreTopPeriodsCount = 10;
    }

    public static class Activity
    {
        /// <summary>ApexCharts renders very slowly and tends to crash past ~1000 points.</summary>
        public const int MaxChartPoints = 1000;

        /// <summary>The points of every line of one chart together: the three lines of a private chat at
        /// <see cref="MaxChartPoints"/> each, so a chart with more lines takes a coarser step sooner.</summary>
        public const int MaxChartPointsAcrossLines = MaxChartPoints * 3;
    }

    public static class Messages
    {
        public const int PageSize = 25;

        /// <summary>About three lines of the Text column at 1920×1080, 140–150 characters each.</summary>
        public const int CollapsedTextLength = 450;

        /// <summary>A first match past this, beyond what three lines surely show, opens at a fragment.</summary>
        public const int CollapsedMatchReach = 360;

        public const int FragmentLeadLength = 60;
    }

    public static class Trends
    {
        /// <summary>On a handful of messages a share jumps to 0 % or 100 % and an average doubles.</summary>
        public const int LowVolumeMessagesThreshold = 50;

        /// <summary>In a busy period of a group one member may still have written only a message or two, whose 100 %
        /// would set the scale of everyone's lines.</summary>
        public const int MinMemberTextMessages = 10;

        /// <summary>The most periods a places chart shows at once: past this its lines tangle and its dots merge at
        /// 1920×1080, so a longer history opens on the last ones with a slider to the earlier.</summary>
        public const int RankedPeriodsWindow = 80;
    }

    public static class PostTiming
    {
        /// <summary>Below this one widely read post would make its hour or weekday the tallest bar.</summary>
        public const int LowVolumePostsThreshold = 10;
    }

    public static class Writing
    {
        public const int FingerprintTopMarksCount = 10;
        public const int PunctuationTopCount = 12;
        public const int FormattingTrendMembers = 5;

        /// <summary>Below this a person's yearly share of formatting is a stray message or two, not a habit.</summary>
        public const int MinFormattedMessagesForTrend = 5;
    }

    public static class Languages
    {
        /// <summary>Below this share (0..1) a language is the detector misreading a few short messages.</summary>
        public const double MinShownShare = 0.01;

        /// <summary>Nor below this many text messages' worth of it, its share times the text messages: on live chats,
        /// December 2026, a bot's English replies read as 8 messages of French and a chat of 15 short messages as 4.</summary>
        public const int MinShownMessages = 10;
    }

    /// <summary>The verdict reads a similarity as the dimensions' average gap in typical spreads: within half a spread
    /// very similar (where a single dimension counts as close), within three quarters similar, within one noticeably
    /// different, past that very different. Bound to the spreads rather than to a sample of pairs, a re-measured spread
    /// moves a verdict only where people really differ more or less than measured before.</summary>
    public static class Stylometry
    {
        public const double SimilarWithinSpreads = 0.75;
        public const double NoticeablyDifferentWithinSpreads = 1;

        public const double VerySimilarFrom = StatisticsConstants.Stylometry.CloseDimensionScore;
        public const double SimilarFrom = 1 - SimilarWithinSpreads / StatisticsConstants.Stylometry.SpreadsToZeroScore;

        public const double NoticeablyDifferentFrom =
            1 - NoticeablyDifferentWithinSpreads / StatisticsConstants.Stylometry.SpreadsToZeroScore;
    }

    public static class YearOverYear
    {
        public const int TopWordsCount = 10;
        public const int TopEmojisCount = 10;
    }

    public static class Tables
    {
        /// <summary>Fixed so the name column takes the rest: AntDesign's auto layout halves the table.</summary>
        public const string CountColumnWidth = "140px";

        public const int LongTableShownRows = 15;

        /// <summary>The rows on a page of a table; each size after it belongs to one table.</summary>
        public const int PageSize = 10;

        public const int PeriodHighlightsPageSize = 12;
        public const int ChannelReactionsPageSize = 20;
        public const int ChatDebugPageSize = 25;
        public const int ChannelDebugPageSize = 50;
    }

    public static class Wrapped
    {
        public const int MinActiveMonths = 2;
        public const int MinSilenceDays = 30;
        public const int MinStreakDays = 2;
        public const int MinConversationAuthors = 2;
        public const int MinClockMessages = 100;
        public const int MinClockMessagesEach = 50;

        public const int MinTextMessagesForLength = Trends.MinMemberTextMessages;
        public const double LongerMessagesRatio = 1.5;

        public const int MinTopWordsEach = 3;

        public const int MinWordYearMessages = 100;
        public const int MinWordYears = 2;

        public const int MajorMilestoneStepMessages = 10_000;
        public const int MilestoneStepMessages = StatisticsConstants.Signals.MilestoneStepMessages;

        public const double TakeTurnsMarginPoints = 10;

        public const int MinConversationalRepliesEach = 20;
        public const int MinDaysForDayStarters = 30;
        public const int MinReactionsGiven = 10;
        public const int MinLongestMessageChars = 300;
        public const int MinNightMessages = 20;
        public const int MinPhotoDayPhotos = 5;
        public const int MinTopSiteLinks = 5;

        public const int MaxLittleThings = 3;
        public const int MinFavoriteReactionUses = 5;
        public const int MinRecordings = 3;
        public static readonly TimeSpan MinRecordingsTime = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan MinCallTime = TimeSpan.FromMinutes(5);

        // From this much talk the calls get a slide of their own instead of a tile.
        public static readonly TimeSpan MinCallsSlideTime = TimeSpan.FromMinutes(30);

        public const int MinPodiumAuthors = 3;

        public const int MinMessageOfTheYearReplies = 3;
        public const int MinMessageOfTheYearReactions = 2;

        public const int MinRepliesFromTopReplier = 3;

        // What makes the owner stand out in a group, tried in this order.
        public const double LongerThanTheGroupRatio = 1.5;
        public const int MinRepliesToTheOwner = 10;
        public const int MinOwnerStreakDays = 7;
        public const int PodiumPlaces = 3;
        public const double TopAuthorsShare = 0.25;
    }
}
