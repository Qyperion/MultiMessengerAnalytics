using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.Application.Models.Wrapped.WrappedSlideKind;
using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedYearFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public sealed class WrappedSlidePlannerPrivateTalkTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(12, 1, false)]
    [InlineData(2, 2, true)]
    public void LongestConversation_NeedsTwoPeople(int messages, int authors, bool shown)
    {
        // Arrange
        var day = new DateTime(2025, 11, 14);
        var longest = Session(new DateTime(2025, 10, 17, 20, 0, 0), TimeSpan.FromMinutes(messages - 1), messages) with { AuthorsCount = authors };
        var onAnotherDay = Private(100) with
        {
            Calendar = new WrappedCalendar { Days = [new WrappedDay(day, 61, "b")], BiggestDay = new WrappedDay(day, 61, "b") },
            LongestSession = longest,
        };
        var onTheBiggestDay = onAnotherDay with { LongestSession = longest with { Day = day } };

        // Act & Assert
        Kinds(onAnotherDay).Contains(LongestConversation).Should().Be(shown);
        Text(SlideOf(onTheBiggestDay, BiggestDay).Lead)!.Contains("longest conversation", StringComparison.Ordinal).Should().Be(shown);
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void WhoLeads_NeedsTenConversations(int conversations, bool shown)
    {
        // Arrange
        var year = Private(100) with { ConversationTransitionsCount = conversations };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(WhoLeads).Should().Be(shown);
    }

    [Theory]
    [InlineData(10, 30, 12, 28, "Bob starts it and has the last word")]
    [InlineData(30, 10, 28, 12, "You start it and have the last word")]
    [InlineData(10, 30, 28, 12, "Bob starts it, you have the last word")]
    [InlineData(30, 10, 12, 28, "You start it, Bob has the last word")]
    [InlineData(17, 23, 20, 20, "Bob usually starts it")]
    [InlineData(23, 17, 20, 20, "You usually start it")]
    [InlineData(20, 20, 17, 23, "Bob usually has the last word")]
    [InlineData(20, 20, 23, 17, "You usually have the last word")]
    [InlineData(19, 21, 21, 19, "You take turns")]
    public void WhoLeads_SaysWhoStartsTheConversationsAndWhoHasTheLastWord(
        int ownerStarted, int partnerStarted, int ownerEnded, int partnerEnded, string headline)
    {
        // Arrange
        var year = Private(100) with
        {
            ConversationTransitionsCount = 40,
            Owner = Me with { ConversationsStarted = ownerStarted, ConversationsEnded = ownerEnded },
            Partner = Bob with { ConversationsStarted = partnerStarted, ConversationsEnded = partnerEnded },
        };

        // Act
        var slide = SlideOf(year, WhoLeads);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData(20, 20, true)]
    [InlineData(19, 20, false)]
    [InlineData(20, 19, false)]
    public void RepliesFaster_NeedsTwentyAnswersFromEachSide(int ownerReplies, int partnerReplies, bool shown)
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { ConversationalReplies = ownerReplies, ConversationalReplyMedian = TimeSpan.FromMinutes(4) },
            Partner = Bob with { ConversationalReplies = partnerReplies, ConversationalReplyMedian = TimeSpan.FromMinutes(1) },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(RepliesFaster).Should().Be(shown);
    }

    [Theory]
    [InlineData(282, 72, "Bob answers in about a minute")]
    [InlineData(1500, 600, "Bob answers in about 10 minutes")]
    [InlineData(30, 30, "You both answer in about 30 seconds")]
    [InlineData(60, 90, "You answer faster")]
    public void RepliesFaster_NamesTheFasterSide(int ownerSeconds, int partnerSeconds, string headline)
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { ConversationalReplies = 40, ConversationalReplyMedian = TimeSpan.FromSeconds(ownerSeconds) },
            Partner = Bob with { ConversationalReplies = 40, ConversationalReplyMedian = TimeSpan.FromSeconds(partnerSeconds) },
        };

        // Act
        var slide = SlideOf(year, RepliesFaster);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void GoodMorning_NeedsThirtyDaysWithMessages(int days, bool shown)
    {
        // Arrange
        var year = Private(100) with { Calendar = CalendarOf(days) };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(GoodMorning).Should().Be(shown);
    }

    [Theory]
    [InlineData(15, 34, 29, 20, "Bob opens the day, you close it")]
    [InlineData(34, 15, 20, 29, "You open the day, Bob closes it")]
    [InlineData(10, 30, 10, 30, "Bob opens and closes the day")]
    [InlineData(25, 24, 30, 10, "You close the day")]
    [InlineData(25, 24, 20, 21, "You take turns")]
    public void GoodMorning_SaysWhoOpensAndWhoClosesTheDay(int ownerOpened, int partnerOpened, int ownerClosed, int partnerClosed, string headline)
    {
        // Arrange
        var year = Private(100) with
        {
            Calendar = CalendarOf(49),
            Owner = Me with { DaysOpened = ownerOpened, DaysClosed = ownerClosed },
            Partner = Bob with { DaysOpened = partnerOpened, DaysClosed = partnerClosed },
        };

        // Act
        var slide = SlideOf(year, GoodMorning);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Fact]
    public void ABotChat_LeavesOutWhoLeadsAndGoodMorning_ButKeepsTheAnswersAndTheReactions()
    {
        // Arrange
        var person = ABusyPrivateYear();
        var bot = person with { IsBotDialog = true };

        // Act
        var personKinds = Kinds(person);
        var botKinds = Kinds(bot);

        // Assert
        personKinds.Should().Contain([WhoLeads, RepliesFaster, GoodMorning, Reactions]);
        botKinds.Should().Contain([RepliesFaster, Reactions]).And.NotContain([WhoLeads, GoodMorning]);
    }

    [Fact]
    public void Words_LeadFromTheFirstYearsWord_TheLongestMessageInItsAuthorsUsualOnes_AndTheLinksOfTheYear()
    {
        // Arrange
        var year = ABusyPrivateYear();
        year = year with
        {
            People = [year.Owner, year.Partner! with { MeanMessageLength = 61 }],
            TopSites = [new WrappedSite("youtube.com", 7), new WrappedSite("github.com", 5)],
            LinksCount = 53,
            LinkedSitesCount = 32,
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        Text(slides.Single(slide => slide.Kind == WordsOfTheYears).Lead).Should().Be("From “окей” in 2023 to “поки” in 2025.");
        Text(slides.Single(slide => slide.Kind == LongestMessage).Lead).Should().Be("27 December — as long as 20 of Bob’s usual messages.");
        Text(slides.Single(slide => slide.Kind == CornerOfTheInternet).Lead).Should().Be("53 links to 32 sites this year.");
    }

    [Fact]
    public void YouTwo_TellEachSidesAnswerTime_AverageHours_AndFavoriteReaction()
    {
        // Arrange
        var year = ABusyPrivateYear();
        year = year with
        {
            Owner = year.Owner with
            {
                AverageLastMessageTime = new TimeSpan(19, 41, 0),
                FavoriteReaction = new ReactionSummary("👌", 6),
            },
            Partner = year.Partner! with
            {
                AverageFirstMessageTime = new TimeSpan(14, 50, 0),
                FavoriteReaction = new ReactionSummary("👍", 5),
            },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        Text(slides.Single(slide => slide.Kind == RepliesFaster).Lead)
            .Should().Be("Typical answer inside a conversation: 1m 12s for Bob, 4m 42s for you.");
        slides.Single(slide => slide.Kind == GoodMorning).Chips.Select(chip => chip.ToString())
            .Should().Equal("Bob opens the day · on average at 14:50", "you close the day · on average at 19:41");
        slides.Single(slide => slide.Kind == Reactions).Chips.Select(chip => chip.ToString())
            .Should().Equal("your favorite · 👌 6", "Bob’s favorite · 👍 5");
    }

    [Theory]
    [InlineData(5, 4, false)]
    [InlineData(5, 5, true)]
    public void Reactions_NeedTenBetweenTheTwo(int ownerReactions, int partnerReactions, bool shown)
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { ReactionsGiven = ownerReactions },
            Partner = Bob with { ReactionsGiven = partnerReactions },
            TopReactions = [new ReactionSummary("👍", ownerReactions + partnerReactions)],
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(Reactions).Should().Be(shown);
    }

    [Fact]
    public void Reactions_NameAFavorite_FromFiveUses()
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { ReactionsGiven = 14, FavoriteReaction = new ReactionSummary("👌", 5) },
            Partner = Bob with { ReactionsGiven = 4, FavoriteReaction = new ReactionSummary("👍", 4) },
            TopReactions = [new ReactionSummary("👌", 5)],
        };

        // Act
        var slide = SlideOf(year, Reactions);

        // Assert
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("your favorite · 👌 5");
    }

    [Theory]
    [InlineData(3, 3, true)]
    [InlineData(3, 2, false)]
    [InlineData(2, 3, false)]
    public void Words_NeedThreeWordsFromEachSide(int ownerWords, int partnerWords, bool shown)
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { TopWords = TopWords(ownerWords, "поки") },
            Partner = Bob with { TopWords = TopWords(partnerWords, "окей") },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(Words).Should().Be(shown);
    }

    [Theory]
    [InlineData(3, 3, true)]
    [InlineData(3, 2, false)]
    [InlineData(2, 3, false)]
    public void Words_NeedEachSidesWord_SaidThreeTimes(int ownerUses, int partnerUses, bool shown)
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { TopWords = WordsSaid(ownerUses, "поки") },
            Partner = Bob with { TopWords = WordsSaid(partnerUses, "окей") },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(Words).Should().Be(shown);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void YourWords_AndThePostersYourWord_NeedTheOwnersWord_SaidThreeTimes(int uses, bool shown)
    {
        // Arrange
        var group = Group(ownerMessages: 32);
        group = group with { Owner = group.Owner with { TopWords = WordsSaid(uses, "пары") } };
        var year = Private(100) with { Owner = Me with { TopWords = WordsSaid(uses, "mybots") } };

        // Act
        var groupKinds = Kinds(group);
        var poster = SlideOf(year, Poster).Tiles;

        // Assert
        groupKinds.Contains(YourWords).Should().Be(shown);
        poster.Any(fact => fact.Label == "Your word").Should().Be(shown);
    }

    [Fact]
    public void Words_OfTheSameTopWord_SayYouBothSaidIt()
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { TopWords = TopWords(3, "окей") },
            Partner = Bob with { TopWords = TopWords(3, "окей") },
        };

        // Act
        var slide = SlideOf(year, Words);

        // Assert
        slide.Headline.ToString().Should().Be("You both said “окей” the most");
    }

    [Fact]
    public void Headline_GivesEachSideItsTone()
    {
        // Arrange
        var year = Private(100) with
        {
            Owner = Me with { TopWords = TopWords(3, "поки") },
            Partner = Bob with { TopWords = TopWords(3, "окей") },
        };

        // Act
        var parts = SlideOf(year, Words).Headline.Parts;

        // Assert
        parts.Should().ContainEquivalentOf(new WrappedTextPart("поки", WrappedTone.Owner));
        parts.Should().ContainEquivalentOf(new WrappedTextPart("окей", WrappedTone.Partner));
    }

    [Theory]
    [InlineData(99, 9, false)]
    [InlineData(100, 1, false)]
    [InlineData(100, 2, true)]
    public void WordsOfTheYears_NeedAHundredMessagesAndMoreThanOneYear(int messages, int years, bool shown)
    {
        // Arrange
        var year = Private(messages) with
        {
            WordsOfTheYears = Enumerable.Range(2026 - years, years).Select(wordYear => new WrappedYearWord(wordYear, "поки")).ToList(),
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(WordsOfTheYears).Should().Be(shown);
    }

    [Fact]
    public void WordsOfTheYears_ReturningToTheFirstWord_SaysItIsTheSame()
    {
        // Arrange
        var year = Private(100) with
        {
            WordsOfTheYears = [new WrappedYearWord(2023, "поки"), new WrappedYearWord(2024, "окей"), new WrappedYearWord(2025, "поки")],
        };

        // Act
        var slide = WrappedSlidePlanner.Plan(year).Single(slide => slide.Kind == WordsOfTheYears);

        // Assert
        Text(slide.Lead).Should().Be("The same word as in 2023.");
    }

    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public void LongestMessage_NeedsThreeHundredCharacters(int chars, bool shown)
    {
        // Arrange
        var year = Private(50) with { LongestMessage = Message(PartnerId, "Bob", new DateTime(2025, 12, 27), chars) };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(LongestMessage).Should().Be(shown);
    }

    [Fact]
    public void LongestMessage_ByTheOwner_ComesFromYou()
    {
        // Arrange
        var year = Private(50) with { LongestMessage = Message(OwnerId, "Alice", new DateTime(2025, 12, 27), 512) };

        // Act
        var slide = SlideOf(year, LongestMessage);

        // Assert
        slide.Headline.ToString().Should().Be("512 characters from you");
    }

    [Fact]
    public void LongestMessage_SentAtNight_IsOfTheStatisticsDay()
    {
        // Arrange
        var year = Private(50) with { LongestMessage = Message(PartnerId, "Bob", new DateTime(2025, 12, 28, 1, 30, 0), 512) };

        // Act
        var slide = SlideOf(year, LongestMessage);

        // Assert
        Text(slide.Lead).Should().Be("27 December.");
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void CornerOfTheInternet_NeedsFiveLinksToTheTopSite(int links, bool shown)
    {
        // Arrange
        var year = Private(50) with { TopSites = [new WrappedSite("github.com", links), new WrappedSite("dev.ua", 2)] };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        var corner = slides.SingleOrDefault(slide => slide.Kind == CornerOfTheInternet);
        Text(corner?.Headline).Should().Be(shown ? $"github.com — {links} links" : null);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void LittleThings_TakeTheFavoriteReaction_FromFiveUses(int uses, bool shown)
    {
        // Arrange
        var year = Private(50) with { TopReactions = [new ReactionSummary("👌", uses)] };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(LittleThings).Should().Be(shown);
    }

    [Fact]
    public void LittleThings_LeaveTheFavoriteReactionToTheReactionsSlide()
    {
        // Arrange
        var year = Private(50) with
        {
            Owner = Me with { ReactionsGiven = 17 },
            Partner = Bob with { ReactionsGiven = 6 },
            TopReactions = [new ReactionSummary("👌", 6)],
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Should().Contain(Reactions).And.NotContain(LittleThings);
    }

    [Theory]
    [InlineData(2, 10, false)]
    [InlineData(3, 4, false)]
    [InlineData(3, 5, true)]
    public void LittleThings_TakeVoiceAndVideo_FromThreeRecordingsAndFiveMinutes(int recordings, int minutes, bool shown)
    {
        // Arrange
        var year = Private(50) with
        {
            VoiceMessagesCount = recordings,
            VoiceAndVideoDuration = TimeSpan.FromMinutes(minutes),
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(LittleThings).Should().Be(shown);
    }

    [Theory]
    [InlineData(4, false, false)]
    [InlineData(5, true, false)]
    [InlineData(29, true, false)]
    [InlineData(30, false, true)]
    public void Calls_AreATileFromFiveMinutes_AndASlideFromHalfAnHour(int minutes, bool tile, bool slide)
    {
        // Arrange
        var year = Private(50) with { TotalCallTime = TimeSpan.FromMinutes(minutes), TotalCallsCount = 3 };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        (slides.SingleOrDefault(planned => planned.Kind == LittleThings)?.Tiles.Any(planned => planned.Label == "Calls") ?? false)
            .Should().Be(tile);
        slides.Select(planned => planned.Kind).Contains(Calls).Should().Be(slide);
    }

    [Fact]
    public void Calls_TileTheLongestAndTheAverageCall()
    {
        // Arrange
        var year = Private(50) with
        {
            TotalCallTime = TimeSpan.FromMinutes(90),
            TotalCallsCount = 3,
            LongestCallSeconds = 3_000,
            AverageCallTime = TimeSpan.FromMinutes(30),
            TimedCallsCount = 3,
        };

        // Act
        var tiles = SlideOf(year, Calls).Tiles;

        // Assert
        tiles.Should().Equal(
            new WrappedTile("Longest call", "50m", "in one go"),
            new WrappedTile("Average call", "30m", "of 3 calls with a known length"));
    }

    [Fact]
    public void Calls_AverageCall_IsOfTheCallsWithAKnownLength_SoMissedCallsDoNotLowerIt()
    {
        // Arrange
        var year = Private(50) with
        {
            TotalCallTime = TimeSpan.FromMinutes(60),
            TotalCallsCount = 6,
            AverageCallTime = TimeSpan.FromMinutes(20),
            TimedCallsCount = 3,
        };

        // Act
        var slide = SlideOf(year, Calls);

        // Assert
        slide.Tiles.Should().Equal(new WrappedTile("Average call", "20m", "of 3 calls with a known length"));
        Text(slide.Lead).Should().Be("across 6 calls");
    }

    [Fact]
    public void Calls_WithFewerThanTwoCallsOfAKnownLength_HaveNoAverageTile()
    {
        // Arrange
        var year = Private(50) with
        {
            TotalCallTime = TimeSpan.FromMinutes(40),
            TotalCallsCount = 5,
            LongestCallSeconds = 2_400,
            AverageCallTime = TimeSpan.FromMinutes(40),
            TimedCallsCount = 1,
        };

        // Act
        var tiles = SlideOf(year, Calls).Tiles;

        // Assert
        tiles.Should().Equal(new WrappedTile("Longest call", "40m", "in one go"));
    }

    [Fact]
    public void Poster_SumsUpTheYear_InSixFacts()
    {
        // Arrange
        var year = ABusyPrivateYear() with { HourlyMessages = Hours(22), SessionsCount = 83 };

        // Act
        var facts = SlideOf(year, Poster).Tiles;

        // Assert
        facts.Should().Equal(
            new WrappedTile("Messages", "581", "+73% vs 2024"),
            new WrappedTile("Days in touch", "49", "streak · 7 days"),
            new WrappedTile("Busiest month", "Nov", "247 messages", WrappedTone.Peak),
            new WrappedTile("Biggest day", "14 Nov", "61 messages"),
            new WrappedTile("Your word", "поки", "20 times", WrappedTone.Owner),
            new WrappedTile("Busiest hour", "22:00", "Bob noon · you late evening"));
    }

    [Fact]
    public void Poster_BusiestHour_OfTheSamePartOfTheDay_IsBoth()
    {
        // Arrange
        var year = ABusyPrivateYear();
        year = year with
        {
            HourlyMessages = Hours(12),
            Owner = year.Owner with { HourlyMessages = Hours(13) },
        };

        // Act
        var busiestHour = SlideOf(year, Poster).Tiles.Single(fact => fact.Label == "Busiest hour");

        // Assert
        busiestHour.Should().Be(new WrappedTile("Busiest hour", "12:00", "noon for both of you"));
    }

    [Fact]
    public void Poster_OfAQuietYear_LeavesOutTheFactsBelowTheirFloors()
    {
        // Arrange
        var day = new DateTime(2025, 3, 8);
        var year = Private(12) with
        {
            Calendar = new WrappedCalendar { Days = [new WrappedDay(day, 12, "d")], BiggestDay = new WrappedDay(day, 12, "d") },
        };

        // Act
        var facts = SlideOf(year, Poster).Tiles;

        // Assert
        facts.Select(fact => fact.Label).Should().Equal("Messages", "Days in touch", "Biggest day");
        facts[0].Caption.Should().Be("between the two of you");
        facts[1].Caption.Should().Be("with messages");
    }

    [Fact]
    public void LittleThings_LineUpTheirTiles_ReactionFirst()
    {
        // Arrange
        var year = Private(50) with
        {
            TopReactions = [new ReactionSummary("👌", 6)],
            VoiceMessagesCount = 4,
            VideoMessagesCount = 2,
            VoiceAndVideoDuration = TimeSpan.FromMinutes(12),
            TotalCallTime = TimeSpan.FromMinutes(14),
            TotalCallsCount = 3,
        };

        // Act
        var slide = SlideOf(year, LittleThings);

        // Assert
        slide.Tiles.Should().Equal(
            new WrappedTile("Favorite reaction", "👌", "6 times"),
            new WrappedTile("Voice & video", "12m", "6 recordings"),
            new WrappedTile("Calls", "14m", "3 calls"));
    }

    [Theory]
    [InlineData("2024-12-31", false)]
    [InlineData("2024-12-30", true)]
    public void Milestones_NeedTheChatToBeAYearOld_ByTheYearsLastDay(string firstDay, bool shown)
    {
        // Arrange
        var year = Private(50) with
        {
            Calendar = new WrappedCalendar { Days = [new WrappedDay(new DateTime(2025, 12, 30), 5, "d")] },
            Milestones = new WrappedMilestones { FirstDay = DateTime.Parse(firstDay, CultureInfo.InvariantCulture), YearNumber = 2 },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(Milestones).Should().Be(shown);
    }

    [Theory]
    [InlineData(21_000, "Since 25 May 2017. On 16 December you passed message № 21,000.")]
    [InlineData(null, "Since 25 May 2017.")]
    public void Milestones_TellTheMilestone_OnlyWhenTheYearCrossedOne(int? milestone, string lead)
    {
        // Arrange
        var year = ABusyPrivateYear() with
        {
            Milestones = new WrappedMilestones
            {
                FirstDay = new DateTime(2017, 5, 25),
                YearNumber = 9,
                Milestone = milestone,
                MilestoneDay = milestone is null ? null : new DateTime(2025, 12, 16),
            },
        };

        // Act
        var slide = SlideOf(year, Milestones);

        // Assert
        Text(slide.Lead).Should().Be(lead);
    }
}
