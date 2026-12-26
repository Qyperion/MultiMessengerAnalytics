using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.Application.Models.Wrapped.WrappedSlideKind;
using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedYearFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public sealed class WrappedSlidePlannerPrivateYearTests : IDisposable
{
    [Fact]
    public void Cover_NamesTheMessengerOfTheSession()
    {
        // Arrange
        var data = WrappedYearFixtures.Private(120) with { MessengerName = "Instagram" };

        // Act
        var cover = WrappedYearFixtures.SlideOf(data, WrappedSlideKind.Cover);

        // Assert
        cover.Eyebrow.Should().Be("Your year in Instagram");
    }

    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Fact]
    public void Plan_ABusyPrivateYear_HoldsEighteenSlidesInTheirSections()
    {
        // Arrange
        var year = ABusyPrivateYear();

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Select(slide => slide.Kind).Should().Equal(
            Cover,
            BetweenYou, Shape, YearVsLast, FirstMessage, BiggestDay, PhotoDay, LateNight, WhenYouTalk,
            WhoLeads, RepliesFaster, GoodMorning, Reactions,
            Words, WordsOfTheYears, LongestMessage,
            Milestones, Poster);
        slides.Select(slide => slide.Section?.Title).Should().Equal(
            null,
            "Your year", "Your year", "Your year", "Your year", "Your year", "Your year", "Your year", "Your year",
            "You two", "You two", "You two", "You two",
            "Words", "Words", "Words",
            "Finale", "Finale");
    }

    [Fact]
    public void Plan_ABusyPrivateYear_WritesTheHeadlinesOfItsFacts()
    {
        // Arrange
        var year = ABusyPrivateYear();

        // Act
        var headlines = WrappedSlidePlanner.Plan(year).ToDictionary(slide => slide.Kind, slide => slide.Headline.ToString());

        // Assert
        headlines[Cover].Should().Be("You & Bob");
        headlines[Shape].Should().Be("November was the busiest month");
        headlines[YearVsLast].Should().Be("+73% vs 2024");
        headlines[FirstMessage].Should().Be("22 January — Bob wrote first");
        headlines[BiggestDay].Should().Be("14 November");
        headlines[PhotoDay].Should().Be("13 August · 6 photos");
        headlines[LateNight].Should().Be("20 messages after midnight");
        headlines[WhenYouTalk].Should().Be("Noon for Bob, late evening for you");
        headlines[WhoLeads].Should().Be("Bob usually starts it");
        headlines[RepliesFaster].Should().Be("Bob answers in about a minute");
        headlines[GoodMorning].Should().Be("Bob opens the day, you close it");
        headlines[Reactions].Should().Be("You reacted 17 times, Bob — 6");
        headlines[Words].Should().Be("Your word was “поки”, Bob’s — “окей”");
        headlines[WordsOfTheYears].Should().Be("2025 was the year of “поки”");
        headlines[LongestMessage].Should().Be("1,193 characters from Bob");
        headlines[Milestones].Should().Be("Your 9th year together");
        headlines[Poster].Should().Be("2025");
    }

    [Fact]
    public void Plan_AQuietYear_KeepsOnlyTheSlidesItsFewMessagesCanCarry()
    {
        // Arrange
        var day = new DateTime(2025, 3, 8);
        var year = Private(12) with
        {
            MonthlyMessages = Months((3, 12)),
            Calendar = new WrappedCalendar { Days = [new WrappedDay(day, 12, "d")], BiggestDay = new WrappedDay(day, 12, "d") },
            Milestones = new WrappedMilestones { FirstDay = day, YearNumber = 1 },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Select(slide => slide.Kind).Should().Equal(Cover, BetweenYou, BiggestDay, Poster);
        slides.Select(slide => slide.Section).Distinct().Should().Equal(null, WrappedSection.YourYear, WrappedSection.Finale);
    }

    [Fact]
    public void Cover_CountsTheYearsMessagesDaysAndConversations_AndMarksTheBusiestMonth()
    {
        // Arrange
        var year = ABusyPrivateYear() with { SessionsCount = 83 };

        // Act
        var cover = SlideOf(year, Cover);

        // Assert
        Text(cover.Lead).Should().Be("581 messages · 49 days in touch · 83 conversations");
        cover.PeakMonth.Should().Be(10);
    }

    [Theory]
    [InlineData(235, 346, 115.0, 61.0, "messages this year — Bob wrote more often, you wrote 1.9× longer.")]
    [InlineData(346, 235, 40.0, 80.0, "messages this year — you wrote more often, Bob wrote 2× longer.")]
    [InlineData(300, 290, 60.0, 61.0, "messages this year.")]
    [InlineData(300, 120, 60.0, null, "messages this year — you wrote more often.")]
    public void BetweenYou_SaysWhoWritesMoreOften_AndWhoseMessagesRunLonger(
        int ownerMessages, int partnerMessages, double? ownerLength, double? partnerLength, string lead)
    {
        // Arrange
        var year = Private(ownerMessages + partnerMessages) with
        {
            Owner = Me with { Messages = ownerMessages, MeanMessageLength = ownerLength },
            Partner = Bob with { Messages = partnerMessages, MeanMessageLength = partnerLength },
        };

        // Act
        var slide = SlideOf(year, BetweenYou);

        // Assert
        Text(slide.Headline).Should().Be(NumberFormatOf(ownerMessages + partnerMessages));
        Text(slide.Lead).Should().Be(lead);
    }

    [Fact]
    public void BetweenYou_InTheYearStillRunning_CountsSoFar()
    {
        // Arrange
        var year = Private(100) with { CoveredTo = new DateTime(2025, 8, 15) };

        // Act & Assert
        Text(SlideOf(year, BetweenYou).Lead).Should().Be("messages so far this year.");
    }

    [Fact]
    public void TheDeckOfAnExport_NamesItsYear_WhetherTheDataEndsInItOrLater()
    {
        // Arrange
        var last = ABusyPrivateYear() with { HistoryGoesOn = false, CoveredTo = new DateTime(2025, 8, 15), PhotosCount = 27 };
        var earlier = last with { CoveredTo = null };

        // Act & Assert
        foreach (var year in new[] { last, earlier })
        {
            Text(SlideOf(year, BetweenYou).Lead).Should().StartWith("messages in 2025");
            Text(SlideOf(year, PhotoDay).Lead).Should().Be("27 photos in 2025.");
        }
    }

    [Fact]
    public void BetweenYou_ChipsTheYearBefore_ThePhotosAndVideos_AndTheReplies()
    {
        // Arrange
        var year = ABusyPrivateYear() with { PhotosCount = 27, VideosCount = 5, RepliesCount = 94 };

        // Act
        var chips = SlideOf(year, BetweenYou).Chips.Select(chip => chip.ToString());

        // Assert
        chips.Should().Equal("vs 2024 +73%", "32 photos & videos", "94 replies");
    }

    [Theory]
    [InlineData(null, null, 73.43, true)]
    [InlineData("2024-11-20", null, 73.43, false)]
    [InlineData(null, "2025-03-15", 73.43, false)]
    [InlineData(null, null, 0.4, false)]
    public void BetweenYou_AndThePoster_TellTheChange_OnlyBetweenTwoWholeYears(string? coveredFrom, string? coveredTo, double change, bool shown)
    {
        // Arrange
        var year = Private(150) with
        {
            CoveredTo = coveredTo is null ? null : DateTime.Parse(coveredTo, CultureInfo.InvariantCulture),
            PreviousYear = new WrappedPreviousYear
            {
                Year = 2024,
                Messages = 100,
                ChangePercentage = change,
                CoveredFrom = coveredFrom is null ? null : DateTime.Parse(coveredFrom, CultureInfo.InvariantCulture),
            },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Select(slide => slide.Kind).Should().Contain(YearVsLast);
        slides.Single(slide => slide.Kind == BetweenYou).Chips.Select(chip => chip.ToString())
            .Should().Equal(shown ? ["vs 2024 +73%"] : []);
        slides.Single(slide => slide.Kind == Poster).Tiles[0].Caption
            .Should().Be(shown ? "+73% vs 2024" : "between the two of you");
    }

    [Fact]
    public void BetweenYou_OfAQuietYear_HasNoChips()
    {
        // Act & Assert
        SlideOf(Private(12), BetweenYou).Chips.Should().BeEmpty();
    }

    [Fact]
    public void Shape_AndBiggestDay_MarkTheBusiestMonth_AndChipTheLongestStreak()
    {
        // Arrange
        var year = ABusyPrivateYear();

        // Act
        var shape = SlideOf(year, Shape);
        var biggestDay = SlideOf(year, BiggestDay);

        // Assert
        shape.PeakMonth.Should().Be(10);
        biggestDay.Chips.Select(chip => chip.ToString()).Should().Equal("longest streak · 7 days in a row");
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Shape_NeedsTwoMonthsWithMessages(int activeMonths, bool shown)
    {
        // Arrange
        var months = Enumerable.Range(1, activeMonths).Select(month => (month, 10 * month)).ToArray();
        var year = Private(100) with { MonthlyMessages = Months(months) };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(Shape).Should().Be(shown);
    }

    [Theory]
    [InlineData(new[] { 4, 17, 0, 43, 0, 0, 0, 20, 8, 84, 247, 158 }, "247 messages — more than the first ten months together")]
    [InlineData(new[] { 40, 17, 0, 43, 0, 0, 0, 20, 8, 84, 147, 158 }, "158 messages")]
    [InlineData(new[] { 4, 17, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, "17 messages")]
    [InlineData(new[] { 0, 0, 40, 4, 0, 0, 0, 0, 0, 0, 0, 0 }, "40 messages")]
    public void Shape_ClaimsToOutshineTheMonthsBefore_OnlyWhenItDoes(int[] months, string lead)
    {
        // Arrange
        var year = Private(months.Sum()) with { MonthlyMessages = months };

        // Act
        var slide = SlideOf(year, Shape);

        // Assert
        Text(slide.Lead).Should().Be(lead);
    }

    [Theory]
    [InlineData(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 5, 40, 0 }, "40 messages")]
    [InlineData(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 5, 6, 40 }, "40 messages — more than the first two months together")]
    public void Shape_InTheYearTheChatBegan_CountsOnlyTheChatsMonths(int[] months, string lead)
    {
        // Arrange
        var year = Private(months.Sum()) with
        {
            MonthlyMessages = months,
            Milestones = new WrappedMilestones { FirstDay = new DateTime(2025, 10, 10), YearNumber = 1 },
        };

        // Act
        var slide = SlideOf(year, Shape);

        // Assert
        Text(slide.Lead).Should().Be(lead);
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void Shape_FramesTheLongestSilence_FromAMonth(int silenceDays, bool framed)
    {
        // Arrange
        var start = new DateTime(2025, 4, 29);
        var year = Private(100) with
        {
            MonthlyMessages = Months((4, 50), (8, 50)),
            Calendar = new WrappedCalendar { LongestSilence = new TimePeriod(start, start.AddDays(silenceDays - 1)) },
        };

        // Act
        var slide = SlideOf(year, Shape);

        // Assert
        (slide.Silence is not null).Should().Be(framed);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Streak_NeedsTwoDaysInARow_OnTheBiggestDayAndThePoster(int streakDays, bool shown)
    {
        // Arrange
        var day = new DateTime(2024, 6, 1);
        var year = Private(20) with
        {
            Year = 2024,
            Calendar = new WrappedCalendar
            {
                Days = [new WrappedDay(day, 10, "a"), new WrappedDay(day.AddDays(1), 10, "b")],
                BiggestDay = new WrappedDay(day, 10, "a"),
                LongestStreak = new TimePeriod(day, day.AddDays(streakDays - 1)),
            },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        (slides.Single(slide => slide.Kind == BiggestDay).Streak is not null).Should().Be(shown);
        slides.Single(slide => slide.Kind == Poster).Tiles.Single(fact => fact.Label == "Days in touch").Caption
            .Should().Be(shown ? "streak · 2 days" : "with messages");
    }

    [Fact]
    public void LongestConversation_OnTheBiggestDay_IsALineOfThatDay_NotASlide()
    {
        // Arrange
        var day = new DateTime(2025, 11, 14);
        var longest = Session(day.AddHours(11), TimeSpan.FromHours(4), messages: 56);
        var year = Private(100) with
        {
            Calendar = new WrappedCalendar { Days = [new WrappedDay(day, 61, "b")], BiggestDay = new WrappedDay(day, 61, "b") },
            LongestSession = longest,
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Select(slide => slide.Kind).Should().NotContain(LongestConversation);
        var biggestDay = slides.Single(slide => slide.Kind == BiggestDay);
        Text(biggestDay.Lead).Should().Be("61 messages and the year’s longest conversation — 4 hours, 56 messages");
    }

    [Fact]
    public void LongestConversation_OnAnotherDay_GetsASlideOfItsOwn()
    {
        // Arrange
        var day = new DateTime(2025, 11, 14);
        var longest = Session(new DateTime(2025, 10, 17, 20, 0, 0), new TimeSpan(3, 25, 0), messages: 48);
        var year = Private(100) with
        {
            Calendar = new WrappedCalendar { Days = [new WrappedDay(day, 61, "b")], BiggestDay = new WrappedDay(day, 61, "b") },
            LongestSession = longest,
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        var conversation = slides.Single(slide => slide.Kind == LongestConversation);
        conversation.Headline.ToString().Should().Be("3 hours 25 minutes, 48 messages");
        Text(conversation.Lead).Should().Be("17 October. Bob started it and had the last word.");
        Text(slides.Single(slide => slide.Kind == BiggestDay).Lead).Should().Be("61 messages");
    }

    [Fact]
    public void PhotoDay_AndLateNight_LeadWithTheYearsPhotos_AndWhoseNightsTheyWere()
    {
        // Arrange
        var year = ABusyPrivateYear();
        year = year with
        {
            PhotosCount = 27,
            VideosCount = 5,
            Owner = year.Owner with { NightMessages = 10 },
            Partner = year.Partner! with { NightMessages = 10 },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        Text(slides.Single(slide => slide.Kind == PhotoDay).Lead).Should().Be("27 photos and 5 videos this year.");
        Text(slides.Single(slide => slide.Kind == LateNight).Lead)
            .Should().Be("Half of them yours, half Bob’s. Still up at 02:37 on 21 December.");
    }

    [Theory]
    [InlineData(99, 100, false)]
    [InlineData(100, 99, false)]
    [InlineData(100, 100, true)]
    public void YearVsLast_NeedsBothYearsAtTheFloor(int previousMessages, int messages, bool shown)
    {
        // Arrange
        var year = Private(messages) with
        {
            PreviousYear = new WrappedPreviousYear { Year = 2024, Messages = previousMessages, ChangePercentage = 1 },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(YearVsLast).Should().Be(shown);
    }

    [Theory]
    [InlineData(10_000, 17_343, 73.43, "+73% vs 2024")]
    [InlineData(10_000, 5_980, -40.2, "−40% vs 2024")]
    [InlineData(10_000, 10_040, 0.4, "About as many messages as in 2024")]
    [InlineData(10_000, 9_960, -0.4, "About as many messages as in 2024")]
    [InlineData(10_000, 10_000, 0, "As many messages as in 2024")]
    public void YearVsLast_HeadlinesTheWholePercentChange(int previousMessages, int messages, double change, string headline)
    {
        // Arrange
        var year = Private(messages) with
        {
            PreviousYear = new WrappedPreviousYear { Year = 2024, Messages = previousMessages, ChangePercentage = change },
        };

        // Act
        var slide = SlideOf(year, YearVsLast);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData("2026-08-15", true, "150 messages against 200. Compared with the whole of 2025 — 2026 is not over yet.")]
    [InlineData("2026-08-15", false, "150 messages against 200. Compared with the whole of 2025 — the data ends on 15 August 2026.")]
    [InlineData("2026-12-31", false, "150 messages against 200.")]
    [InlineData(null, true, "150 messages against 200.")]
    [InlineData(null, false, "150 messages against 200.")]
    public void YearVsLast_InTheYearTheDataEndsIn_SaysWhyItIsNotWhole(string? coveredTo, bool historyGoesOn, string lead)
    {
        // Arrange
        var year = Private(150) with
        {
            Year = 2026,
            CoveredTo = coveredTo is null ? null : DateTime.Parse(coveredTo, CultureInfo.InvariantCulture),
            HistoryGoesOn = historyGoesOn,
            PreviousYear = new WrappedPreviousYear { Year = 2025, Messages = 200, ChangePercentage = -25 },
        };

        // Act
        var slide = SlideOf(year, YearVsLast);

        // Assert
        Text(slide.Lead).Should().Be(lead);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void FirstMessage_IsLeftOutOfTheChatsFirstYear(int yearNumber, bool shown)
    {
        // Arrange
        var year = Private(50) with
        {
            FirstMessage = Message(PartnerId, "Bob", new DateTime(2025, 1, 22, 17, 50, 0)),
            Milestones = new WrappedMilestones { FirstDay = new DateTime(2025 - yearNumber + 1, 1, 1), YearNumber = yearNumber },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(FirstMessage).Should().Be(shown);
    }

    [Fact]
    public void FirstMessage_ByTheOwner_SaysYouWroteFirst()
    {
        // Arrange
        var year = Private(50) with
        {
            FirstMessage = Message(OwnerId, "Alice", new DateTime(2025, 1, 3, 9, 0, 0)),
            Milestones = new WrappedMilestones { FirstDay = new DateTime(2020, 1, 1), YearNumber = 6 },
        };

        // Act
        var slide = SlideOf(year, FirstMessage);

        // Assert
        slide.Headline.ToString().Should().Be("3 January — you wrote first");
    }

    [Fact]
    public void FirstMessage_SentAtNight_IsOfTheStatisticsDay()
    {
        // Arrange
        var year = Private(50) with
        {
            FirstMessage = Message(PartnerId, "Bob", new DateTime(2025, 1, 23, 1, 30, 0)),
            Milestones = new WrappedMilestones { FirstDay = new DateTime(2020, 1, 1), YearNumber = 6 },
        };

        // Act
        var slide = SlideOf(year, FirstMessage);

        // Assert
        slide.Headline.ToString().Should().Be("22 January — Bob wrote first");
    }

    [Fact]
    public void LateNight_PrintsTheClocksDate_BesideTheTime()
    {
        // Act
        var slide = SlideOf(ABusyPrivateYear(), LateNight);

        // Assert
        Text(slide.Lead).Should().EndWith("Still up at 02:37 on 21 December.");
    }

    [Fact]
    public void PhotoDay_ChipsTheFirstAndTheLastPhotosTime()
    {
        // Act
        var slide = SlideOf(ABusyPrivateYear(), PhotoDay);

        // Assert
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("first at 19:29 · last at 20:24");
    }

    [Fact]
    public void PhotoDay_AllPhotosInOneMinute_ChipsThatMinuteOnce()
    {
        // Arrange
        var year = ABusyPrivateYear();
        year = year with { PhotoDay = year.PhotoDay! with { Photos = PhotosAt(OwnerId, "19:29", "19:29", "19:29", "19:29", "19:29") } };

        // Act
        var slide = SlideOf(year, PhotoDay);

        // Assert
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("all at 19:29");
    }

    [Fact]
    public void PhotoDay_ColorsItsPhotosAsTheirOnlySenders_AndThoseOfBothInThePeaks()
    {
        // Arrange
        var mine = ABusyPrivateYear();
        var ours = mine with { PhotoDay = mine.PhotoDay! with { Photos = [.. mine.PhotoDay.Photos, .. PhotosAt(PartnerId, "20:30")] } };

        // Act & Assert
        SlideOf(mine, PhotoDay).Headline.Parts[^1].Should().Be(new WrappedTextPart("6 photos", WrappedTone.Owner));
        SlideOf(ours, PhotoDay).Headline.Parts[^1].Should().Be(new WrappedTextPart("7 photos", WrappedTone.Peak));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void PhotoDay_NeedsFivePhotosInADay(int photos, bool shown)
    {
        // Arrange
        var year = Private(50) with
        {
            PhotoDay = new WrappedPhotoDay
            {
                Day = new DateTime(2025, 8, 13),
                Photos = Enumerable.Repeat(new WrappedPhoto(new DateTime(2025, 8, 13, 19, 29, 0), OwnerId), photos).ToList(),
                FirstMessageId = "p",
            },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(PhotoDay).Should().Be(shown);
    }

    [Theory]
    [InlineData(19, false)]
    [InlineData(20, true)]
    public void LateNight_NeedsTwentyMessagesAfterMidnight(int messages, bool shown)
    {
        // Arrange
        var year = Private(50) with
        {
            NightTalks = new WrappedNightTalks
            {
                Messages = messages,
                End = TimeSpan.FromHours(4),
                Latest = Message(OwnerId, "Alice", new DateTime(2025, 12, 21, 2, 37, 0)),
            },
        };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(LateNight).Should().Be(shown);
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public void WhenYouTalk_NeedsAHundredMessages(int messages, bool shown)
    {
        // Arrange
        var year = Private(messages) with { Owner = Me with { HourlyMessages = Hours(22) } };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(WhenYouTalk).Should().Be(shown);
    }

    [Theory]
    [InlineData(22, 12, "Noon for Bob, late evening for you")]
    [InlineData(9, 2, "Night for Bob, morning for you")]
    [InlineData(12, 12, "You both write most at 12:00")]
    [InlineData(12, 13, "Noon for both of you")]
    public void WhenYouTalk_NamesEachSidesPartOfTheDay(int ownerPeak, int partnerPeak, string headline)
    {
        // Arrange
        var year = Private(200) with
        {
            Owner = Me with { Messages = 100, HourlyMessages = Hours(ownerPeak) },
            Partner = Bob with { Messages = 100, HourlyMessages = Hours(partnerPeak) },
        };

        // Act
        var slide = SlideOf(year, WhenYouTalk);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData(50, 50, "Noon for Bob, late evening for you", true, "Bob noon · you late evening")]
    [InlineData(97, 49, "You write most at 22:00", false, "late evening")]
    [InlineData(49, 97, "Bob writes most at 12:00", false, "late evening")]
    public void WhenYouTalk_AndThePoster_TellTheHoursOfASide_FromFiftyMessages(
        int ownerMessages, int partnerMessages, string headline, bool chipped, string caption)
    {
        // Arrange
        var year = Private(ownerMessages + partnerMessages) with
        {
            Owner = Me with { Messages = ownerMessages, HourlyMessages = Hours(22) },
            Partner = Bob with { Messages = partnerMessages, HourlyMessages = Hours(12) },
            HourlyMessages = Hours(22),
            SyncScorePercentage = 4,
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        var talk = slides.Single(slide => slide.Kind == WhenYouTalk);
        talk.Headline.ToString().Should().Be(headline);
        (talk.Chips.Count > 0).Should().Be(chipped);
        slides.Single(slide => slide.Kind == Poster).Tiles.Single(fact => fact.Label == "Busiest hour").Caption.Should().Be(caption);
    }

    [Theory]
    [InlineData(22, 12, "Bob writes most at 12:00, you — at 22:00. Your busiest weekday is Friday.")]
    [InlineData(12, 12, "Your busiest weekday is Friday.")]
    public void WhenYouTalk_LeadsWithEachSidesHour_AndTheBusiestWeekday(int ownerPeak, int partnerPeak, string lead)
    {
        // Arrange
        var year = Private(200) with
        {
            Owner = Me with { Messages = 100, HourlyMessages = Hours(ownerPeak) },
            Partner = Bob with { Messages = 100, HourlyMessages = Hours(partnerPeak) },
            BusiestWeekday = DayOfWeek.Friday,
            SyncScorePercentage = 86.7,
        };

        // Act
        var slide = SlideOf(year, WhenYouTalk);

        // Assert
        Text(slide.Lead).Should().Be(lead);
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("active at the same hours · 87%");
    }

    private static string NumberFormatOf(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
