using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

internal static class WrappedYearFixtures
{
    public const string OwnerId = "1";
    public const string PartnerId = "2";

    public static readonly WrappedPerson Me = new()
    {
        UserId = OwnerId,
        Name = "Alice",
        IsOwner = true,
        MonthlyMessages = new int[12],
        HourlyMessages = new int[24],
    };

    public static readonly WrappedPerson Bob = new()
    {
        UserId = PartnerId,
        Name = "Bob",
        MonthlyMessages = new int[12],
        HourlyMessages = new int[24],
    };

    public static string? Text(WrappedText? text) => text?.ToString();

    public static List<WrappedPhoto> PhotosAt(string userId, params string[] times) => times
        .Select(time => new WrappedPhoto(new DateTime(2025, 8, 13).Add(TimeSpan.Parse(time, CultureInfo.InvariantCulture)), userId))
        .ToList();

    public static IReadOnlyList<WrappedSlideKind> Kinds(WrappedYearData data) =>
        WrappedSlidePlanner.Plan(data).Select(slide => slide.Kind).ToList();

    public static WrappedSlideData SlideOf(WrappedYearData data, WrappedSlideKind kind) =>
        WrappedSlidePlanner.Plan(data).Single(slide => slide.Kind == kind);

    public static WrappedYearData Private(int totalMessages) => new()
    {
        Year = 2025,
        Kind = DialogKind.Private,
        RecipientName = "Bob",
        HasData = true,
        Owner = Me with { Messages = totalMessages / 2 },
        Partner = Bob with { Messages = totalMessages - totalMessages / 2 },
        People = [Me, Bob],
        TotalMessages = totalMessages,
        MonthlyMessages = new int[12],
        HourlyMessages = new int[24],
    };

    // Every fact but the links and the calls clears its floor; the longest conversation fell on the biggest day.
    public static WrappedYearData ABusyPrivateYear()
    {
        var biggestDay = new DateTime(2025, 11, 14);
        var longest = Session(biggestDay.AddHours(11).AddMinutes(24), TimeSpan.FromHours(4), messages: 56);
        return Private(581) with
        {
            Owner = Me with
            {
                Messages = 235,
                HourlyMessages = Hours(22),
                TopWords = TopWords(5, "поки"),
                ConversationsStarted = 34,
                ConversationsEnded = 38,
                DaysOpened = 15,
                DaysClosed = 29,
                ConversationalReplies = 146,
                ConversationalReplyMedian = new TimeSpan(0, 4, 42),
                ReactionsGiven = 17,
            },
            Partner = Bob with
            {
                Messages = 346,
                HourlyMessages = Hours(12),
                TopWords = TopWords(5, "окей"),
                ConversationsStarted = 48,
                ConversationsEnded = 44,
                DaysOpened = 34,
                DaysClosed = 20,
                ConversationalReplies = 142,
                ConversationalReplyMedian = new TimeSpan(0, 1, 12),
                ReactionsGiven = 6,
            },
            MonthlyMessages = [4, 17, 0, 43, 0, 0, 0, 20, 8, 84, 247, 158],
            Calendar = CalendarOf(49) with
            {
                BiggestDay = new WrappedDay(biggestDay, 61, "b"),
                LongestStreak = new TimePeriod(biggestDay, biggestDay.AddDays(6)),
                LongestSilence = new TimePeriod(new DateTime(2025, 4, 29), new DateTime(2025, 8, 9)),
            },
            LongestSession = longest,
            PreviousYear = new WrappedPreviousYear { Year = 2024, Messages = 335, ChangePercentage = 73.43 },
            FirstMessage = Message(PartnerId, "Bob", new DateTime(2025, 1, 22, 17, 50, 0)),
            PhotoDay = new WrappedPhotoDay
            {
                Day = new DateTime(2025, 8, 13),
                Photos = PhotosAt(OwnerId, "19:29", "19:29", "19:29", "19:29", "19:43", "20:24"),
                FirstMessageId = "p",
            },
            NightTalks = new WrappedNightTalks
            {
                Messages = 20,
                End = TimeSpan.FromHours(4),
                Latest = Message(OwnerId, "Alice", new DateTime(2025, 12, 21, 2, 37, 0)),
            },
            ConversationTransitionsCount = 82,
            TopReactions = [new ReactionSummary("👌", 6), new ReactionSummary("👍", 5)],
            WordOfTheYear = new WordElement("поки", 20),
            WordsOfTheYears = [new WrappedYearWord(2023, "окей"), new WrappedYearWord(2024, "окей"), new WrappedYearWord(2025, "поки")],
            LongestMessage = Message(PartnerId, "Bob", new DateTime(2025, 12, 27, 18, 5, 0), 1_193),
            TopSites = [new WrappedSite("github.com", 3)],
            Milestones = new WrappedMilestones
            {
                FirstDay = new DateTime(2017, 5, 25),
                YearNumber = 9,
                Milestone = 21_000,
                MilestoneDay = new DateTime(2025, 12, 16),
            },
        };
    }

    public static WrappedYearData Group(int ownerMessages)
    {
        var owner = Me with { Messages = ownerMessages, Share = ownerMessages / 5_354.0, TopWords = TopWords(3, "пары") };
        var day = new DateTime(2018, 6, 6);
        return new WrappedYearData
        {
            Year = 2018,
            Kind = DialogKind.Group,
            RecipientName = "Hikers",
            HasData = true,
            Owner = owner,
            People =
            [
                Bob with { UserId = "3", Name = "m", Messages = 1_346, Share = 0.2514 },
                Bob with { UserId = "4", Name = "Dana", Messages = 575, Share = 0.1074 },
                Bob with { UserId = "5", Name = "Erin", Messages = 403, Share = 0.0753 },
                owner,
            ],
            TotalMessages = 5_354,
            MonthlyMessages = [131, 165, 620, 903, 1_354, 1_807, 231, 152, 8, 3, 2, 4],
            HourlyMessages = Hours(21),
            BusiestWeekday = DayOfWeek.Tuesday,
            TopWords = TopWords(5, "спасибо"),
            WordOfTheYear = new WordElement("спасибо", 136),
            TopEmoji = new EmojiElement("😂", 24),
            Calendar = new WrappedCalendar { Days = [new WrappedDay(day, 247, "g")], BiggestDay = new WrappedDay(day, 247, "g") },
            StyleComparison = new StyleComparisonData(111, 37),
            SessionsCount = 120,
            InGroup = InGroup2018,
        };
    }

    public static readonly WrappedGroupYear InGroup2018 = new()
    {
        OwnerRank = 27,
        AuthorsCount = 33,
        RepliesReceived = 2,
        RepliesSent = 10,
        Repliers = [new WrappedMemberCount("5", "Iryna", 2)],
        SessionsWithOwner = 19,
        MostRepliedMessage = Message(OwnerId, "Alice", new DateTime(2018, 5, 22, 18, 5, 0), 2),
    };

    public static int[] Months(params (int Month, int Messages)[] months)
    {
        var counts = new int[12];
        foreach (var (month, messages) in months)
            counts[month - 1] = messages;
        return counts;
    }

    public static int[] Hours(int peak)
    {
        var counts = new int[24];
        counts[peak] = 30;
        counts[(peak + 6) % 24] = 10;
        return counts;
    }

    public static List<WordElement> TopWords(int count, string first) =>
        Enumerable.Range(0, count).Select(rank => new WordElement(rank == 0 ? first : $"word{rank}", 20 - rank)).ToList();

    public static List<WordElement> WordsSaid(int uses, string first) =>
        [new WordElement(first, uses), new WordElement("word1", 1), new WordElement("word2", 1)];

    public static WrappedCalendar CalendarOf(int days)
    {
        var first = new DateTime(2025, 11, 12);
        return new WrappedCalendar
        {
            Days = Enumerable.Range(0, days).Select(day => new WrappedDay(first.AddDays(day), 2, $"d{day}")).ToList(),
        };
    }

    public static WrappedSession Session(DateTime start, TimeSpan duration, int messages) => new()
    {
        Day = start.Date,
        Start = start,
        End = start + duration,
        Messages = messages,
        AuthorsCount = 2,
        FirstMessageId = "s",
        StarterUserId = PartnerId,
        StarterName = "Bob",
        CloserUserId = PartnerId,
        CloserName = "Bob",
    };

    public static WrappedMessage Message(string userId, string name, DateTime date, int count = 0) => new()
    {
        MessageId = $"m{date.Ticks}",
        UserId = userId,
        Name = name,
        Day = DayBoundary.Default.DayOf(date),
        Date = date,
        Preview = "text",
        Count = count,
    };
}
