namespace MultiMessengerAnalytics.TestData.Worlds;

/// <summary>What the app should show of <see cref="GoldenWorld"/>, counted by hand from its lines, never by the app's
/// own code: a figure here that the app shows otherwise is a wrong figure or a wrong count, to be counted again first.
/// Unless a class says otherwise, a day is a statistics day from 04:00 on the Kyiv clock.</summary>
public static class GoldenNumbers
{
    /// <summary>The chat with Leo: 28 lines and the call, which counts as Leo's message.</summary>
    public static class LeoChat
    {
        public const int Messages = 29;
        public const int ByNora = 14;
        public const int ByLeo = 15;

        /// <summary>2024: 3/4 (with 00:40 of 3/5), 3/9, 7/20; 2025: 1/17 (to 03:30 of 1/18), 1/18, 3/29 (with 02:30
        /// of 3/30, still winter time), 3/30 (04:30, summer time), 5/10, 6/14, 6/20, 6/21.</summary>
        public const int ActiveDays = 11;

        /// <summary>22:00, 22:10, 23:40, 01:50, 02:10 and 03:30.</summary>
        public const int BiggestDayMessages = 6;

        public static DateOnly BiggestDay { get; } = new(2025, 1, 17);

        /// <summary>Leo writes first on 3/4, 7/20, 3/29, 3/30, 6/14 (the call), 6/20 and 6/21; Nora on 3/9, 1/17, 1/18
        /// (04:30) and 5/10.</summary>
        public const int DaysLeoOpened = 7;
        public const int DaysNoraOpened = 4;

        /// <summary>7 of 11 days; Nora's 4 of 11 are 36.36 %.</summary>
        public const string LeoOpenedShare = "63.64%";

        /// <summary>Leo writes last on 3/9, 1/17 (03:30), 1/18, 3/30, 5/10 and 6/21; Nora on 3/4 (00:40), 7/20, 3/29,
        /// 6/14 and 6/20.</summary>
        public const int DaysLeoClosed = 6;
        public const int DaysNoraClosed = 5;

        /// <summary>From the day after 7/20/2024 to the day before 1/17/2025: 11 + 31 + 30 + 31 + 30 + 31 + 16 days.</summary>
        public const int LongestSilenceDays = 180;

        public static DateOnly LongestSilenceFirstDay { get; } = new(2024, 7, 21);

        public static DateOnly LongestSilenceLastDay { get; } = new(2025, 1, 16);

        /// <summary>Nora's first batch and the pancake tower.</summary>
        public const int Photos = 2;
        public const int Videos = 1;
        public const int Stickers = 1;
        public const int VoiceMessages = 1;
        public const int MediaFiles = 5;

        /// <summary>❤ and 😍 on Nora's photos, 👍 on Leo's "Best pancakes ever".</summary>
        public const int Reactions = 3;
        public const int ReactionsToNora = 2;

        /// <summary>To the invite, the first batch, the Sunday plan and next week's pancakes.</summary>
        public const int Replies = 4;

        /// <summary>In 7 messages; "ha", the most written word of all, is shorter than a top word may be.</summary>
        public const string TopWord = "pancakes";
        public const int TopWordUses = 7;

        public const int LongestMessageChars = 1_000;

        public static DateOnly LongestMessageDay { get; } = new(2024, 7, 20);

        /// <summary>The 2024 lines: 3/4 three, 3/9 two, 7/20 four.</summary>
        public const int MessagesIn2024 = 9;
        public const int ActiveDaysIn2024 = 3;

        /// <summary>January eight, March three, May four, June five with the call.</summary>
        public const int MessagesIn2025 = 20;
        public const int ActiveDaysIn2025 = 8;
        public const int MessagesInJanuary2025 = 8;
    }

    /// <summary>The same chat when days start at midnight.</summary>
    public static class LeoChatFromMidnight
    {
        /// <summary>3/5/2024 is a day of its own; 1/17 and 1/18 still are two, so are 3/29 and 3/30.</summary>
        public const int ActiveDays = 12;

        /// <summary>01:50, 02:10, 03:30, 04:30 and 11:00 of 1/18; 1/17 keeps three.</summary>
        public const int BiggestDayMessages = 5;

        public static DateOnly BiggestDay { get; } = new(2025, 1, 18);
    }

    /// <summary>The same chat on the UTC clock, two hours behind Kyiv in winter and three in summer, days still from
    /// 04:00.</summary>
    public static class LeoChatInUtc
    {
        /// <summary>3/30/2025 is gone: 02:30 and 04:30 in Kyiv are 00:30 and 01:30 in UTC, before 04:00.</summary>
        public const int ActiveDays = 10;

        /// <summary>The six of 1/17 and 04:30 of 1/18, which is 02:30 in UTC.</summary>
        public const int BiggestDayMessages = 7;

        public static DateOnly BiggestDay { get; } = new(2025, 1, 17);
    }

    public static class IvyChat
    {
        public const int Messages = 10;
        public const int ByNora = 4;
        public const int ActiveDays = 2;
    }

    public static class Group
    {
        public const int Messages = 19;

        /// <summary>Most messages first.</summary>
        public static IReadOnlyList<(string Member, int Messages)> Leaderboard { get; } =
        [
            (GoldenWorld.Ivy.FullName, 8),
            (GoldenWorld.Leo.FullName, 6),
            (GoldenWorld.Owner.FullName, 3),
            (GoldenWorld.Theo.FullName, 2),
        ];

        /// <summary>Leo and Ivy added when Nora made the group, Theo added by Ivy: two events, three joins.</summary>
        public const int MemberEvents = 2;
        public const int Joins = 3;
        public const int Leaves = 0;

        public const int Replies = 7;

        /// <summary>Leo answers Ivy four times; no one else answers anyone more than once.</summary>
        public const int LeoRepliesToIvy = 4;

        public const int ActiveDays = 5;

        /// <summary>Nora's of the welcome, then Ivy's of the question about the planting day.</summary>
        public const int Pins = 2;

        public static DateOnly LatestPinDay { get; } = new(2025, 2, 15);

        public const string LatestPinned = "Planting day on Sunday?";

        /// <summary>Ivy changed the group's photo on 2/1 and 2/8; no other event but pins and members added.</summary>
        public const int PhotoChanges = 2;
    }

    public static class Channel
    {
        public const int Posts = 5;

        /// <summary>12,345 views, the most of the five.</summary>
        public const string MostViewedPost = "Ferry times change in March.";

        /// <summary>12,345 in thousands to one decimal, as views are written.</summary>
        public const string MostViews = "12.3K";

        /// <summary>(1,250 + 12,345 + 2,100 + 980 + 3,400) / 5 = 4,015.</summary>
        public const string AverageViews = "4K";

        /// <summary>The middle of 980, 1,250, 2,100, 3,400 and 12,345.</summary>
        public const string MedianViews = "2.1K";
    }

    /// <summary>The scope of private chats: Leo's and Ivy's.</summary>
    public static class PrivateScope
    {
        public const int Chats = 2;
        public const int Messages = LeoChat.Messages + IvyChat.Messages;
        public const int ByNora = LeoChat.ByNora + IvyChat.ByNora;

        /// <summary>18 of 39.</summary>
        public const string NorasShare = "46.15%";

        /// <summary>The two chats share no day.</summary>
        public const int ActiveDays = LeoChat.ActiveDays + IvyChat.ActiveDays;

        public const int MediaFiles = LeoChat.MediaFiles;

        /// <summary>29 to 10.</summary>
        public const string MessagesRatio = "2.90×";

        /// <summary>11 to 2.</summary>
        public const string ActiveDaysRatio = "5.50×";

        /// <summary>29 / 11 = 2.636… to 10 / 2 = 5.</summary>
        public const string LeoMessagesPerActiveDay = "2.64";
        public const string IvyMessagesPerActiveDay = "5.00";
        public const string MessagesPerActiveDayRatio = "0.53×";
    }
}
