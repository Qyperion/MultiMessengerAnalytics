using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

using static MultiMessengerAnalytics.Application.Models.Wrapped.WrappedSlideKind;
using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedYearFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public sealed class WrappedSlidePlannerGroupTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Fact]
    public void Cover_OfAGroup_CountsTheGroupsMessagesAndSpeakers_AndTheConversationsTheOwnerJoined()
    {
        // Arrange
        var year = Group(32) with { InGroup = InGroup2018 with { SessionsWithOwner = 19 } };

        // Act
        var cover = SlideOf(year, Cover);

        // Assert
        Text(cover.Lead).Should().Be("The group wrote 5,354 messages · 4 members spoke · you joined 19 conversations");
    }

    [Fact]
    public void Plan_AGroupYearLike2018_HoldsTheGroupsSlidesAndTheOwners()
    {
        // Arrange
        var year = Group(ownerMessages: 32);

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Select(slide => slide.Kind).Should().Equal(
            Cover, GroupYear, Podium, GroupBiggestDay, WhenGroupTalks, GroupWord, YourPlace, YourWords, Poster);
        slides.Select(slide => slide.Section?.Title).Should().Equal(
            null, "The group", "The group", "The group", "The group", "The group", "You", "You", "Finale");
        slides.Select(slide => slide.Headline.ToString()).Should().Equal(
            "Hikers",
            "June was the busiest month",
            "m wrote a quarter of the messages",
            "6 June",
            "The group writes most at 21:00",
            "“спасибо”",
            "Your messages were 3× longer than the group’s",
            "Your word was “пары”, the group’s — “спасибо”",
            "2018");
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void Group_TellsAboutTheOwner_FromTenMessages(int ownerMessages, bool shown)
    {
        // Arrange
        var year = Group(ownerMessages);

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Any(slide => slide.Section == WrappedSection.You).Should().Be(shown);
        slides.Select(slide => slide.Kind).Should().Contain([Cover, GroupYear, Podium, GroupBiggestDay, Poster]);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Podium_NeedsThreeAuthors(int authors, bool shown)
    {
        // Arrange
        var year = Group(32) with { People = [.. Group(32).People.Where(person => !person.IsOwner).Take(authors)] };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(Podium).Should().Be(shown);
    }

    [Theory]
    [InlineData(0.2514, "m wrote a quarter of the messages")]
    [InlineData(0.36, "m wrote a third of the messages")]
    [InlineData(0.45, "m wrote over a third of the messages")]
    [InlineData(0.52, "m wrote half of the messages")]
    [InlineData(0.62, "m wrote over half of the messages")]
    [InlineData(0.2, "m led the group")]
    public void Podium_PutsTheLeadersShareInWords(double share, string headline)
    {
        // Arrange
        var people = Group(32).People;
        var year = Group(32) with { People = [people[0] with { Share = share }, .. people.Skip(1)] };

        // Act
        var slide = SlideOf(year, Podium);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Fact]
    public void Podium_LedByTheOwner_SaysYou()
    {
        // Arrange
        var year = Group(32) with { People = [Me with { Messages = 2_000, Share = 0.5 }, .. Group(32).People.Where(person => !person.IsOwner)] };

        // Act
        var slide = SlideOf(year, Podium);

        // Assert
        slide.Headline.ToString().Should().Be("You wrote half of the messages");
    }

    [Theory]
    [InlineData(new[] { "Ann", "Bob" }, 0.2, "Ann and Bob led the group")]
    [InlineData(new[] { "Alice", "Bob" }, 0.2, "You and Bob led the group")]
    [InlineData(new[] { "Bob", "Alice" }, 0.2, "Bob and you led the group")]
    [InlineData(new[] { "Ann", "Bob", "Cleo" }, 0.2, "Three members led the group")]
    [InlineData(new[] { "Alice", "Bob", "Cleo" }, 0.2, "Three members led the group")]
    [InlineData(new[] { "Ann", "Bob" }, 0.36, "Ann wrote a third of the messages")]
    public void Podium_WithSeveralOnTheFirstPlace_NamesTwo_AndCountsMore(string[] leaders, double share, string headline)
    {
        // Arrange
        var year = Group(32) with
        {
            People =
            [
                .. leaders.Select(name => (name == Me.Name ? Me : Bob with { UserId = name, Name = name }) with { Messages = 1_000, Share = share }),
                Bob with { UserId = "last", Name = "Zoe", Messages = 10, Share = 0.01 },
                Bob with { UserId = "least", Name = "Yan", Messages = 5, Share = 0.005 },
            ],
        };

        // Act
        var slide = SlideOf(year, Podium);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData(2, 1, null)]
    [InlineData(3, 1, "Your message got the most replies")]
    [InlineData(2, 2, "Iryna’s message got the most reactions")]
    public void MessageOfTheYear_NeedsThreeRepliesOrTwoReactions(int replies, int reactions, string? headline)
    {
        // Arrange
        var year = Group(32) with
        {
            InGroup = InGroup2018 with
            {
                MostRepliedMessage = Message(OwnerId, "Alice", new DateTime(2018, 5, 22), replies),
                MostReactedMessage = Message("5", "Iryna", new DateTime(2018, 6, 1), reactions),
            },
        };

        // Act
        var slide = WrappedSlidePlanner.Plan(year).SingleOrDefault(planned => planned.Kind == MessageOfTheYear);

        // Assert
        Text(slide?.Headline).Should().Be(headline);
    }

    [Theory]
    [InlineData(49, "The group writes most at 21:00")]
    [InlineData(50, "Evening for the group, late evening for you")]
    public void WhenGroupTalks_SetsTheOwnersHours_AgainstTheGroupsFromFiftyMessages(int ownerMessages, string headline)
    {
        // Arrange
        var year = Group(ownerMessages) with { Owner = Group(ownerMessages).Owner with { HourlyMessages = Hours(23) } };

        // Act
        var slide = SlideOf(year, WhenGroupTalks);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public void GroupWordAndClock_NeedAHundredMessagesOfTheGroup(int messages, bool shown)
    {
        // Arrange
        var year = Group(32) with { TotalMessages = messages };

        // Act
        var kinds = Kinds(year);

        // Assert
        kinds.Contains(GroupWord).Should().Be(shown);
        kinds.Contains(WhenGroupTalks).Should().Be(shown);
    }

    [Theory]
    [InlineData(1.4, 12, 3, 27, "The group answered you 12 times")]
    [InlineData(1.4, 9, 7, 27, "You wrote 7 days in a row")]
    [InlineData(1.4, 9, 6, 1, "You were the group’s most active member")]
    [InlineData(1.4, 9, 6, 3, "You were the group’s 3rd most active member")]
    [InlineData(1.4, 9, 6, 9, "You were in the group’s top quarter")]
    [InlineData(1.4, 9, 6, 10, "32 messages from you")]
    public void YourPlace_HeadlinesWhatTheOwnerStandsOutBy(double longer, int repliesReceived, int streakDays, int rank, string headline)
    {
        // Arrange
        var day = new DateTime(2018, 4, 2);
        var year = Group(32) with
        {
            StyleComparison = new StyleComparisonData(37 * longer, 37),
            OwnerCalendar = new WrappedCalendar { LongestStreak = new TimePeriod(day, day.AddDays(streakDays - 1)) },
            InGroup = InGroup2018 with { RepliesReceived = repliesReceived, OwnerRank = rank, AuthorsCount = 33 },
        };

        // Act
        var slide = SlideOf(year, YourPlace);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
    }

    [Theory]
    [InlineData(1, "You were in the group’s top quarter")]
    [InlineData(2, "32 messages from you")]
    public void YourPlace_OfAnOwnerWhoWroteAsManyAsAnother_IsNotTheMostActive(int rank, string headline)
    {
        // Arrange
        var year = Group(32) with
        {
            StyleComparison = null,
            InGroup = InGroup2018 with { RepliesReceived = 0, OwnerRank = rank, OwnerIsTied = true, AuthorsCount = 4 },
        };

        // Act
        var slide = SlideOf(year, YourPlace);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
        slide.Chips[0].ToString().Should().Be($"{NumberFormat.Ordinal(rank)} of 4 by messages");
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void WhoYouTalkedWith_NeedsThreeRepliesFromItsMember(int replies, bool shown)
    {
        // Arrange
        var year = Group(32) with
        {
            InGroup = InGroup2018 with { Repliers = [new WrappedMemberCount("5", "Iryna", replies)] },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        var slide = slides.SingleOrDefault(planned => planned.Kind == WhoYouTalkedWith);
        Text(slide?.Headline).Should().Be(shown ? "Iryna replied to you most — 3 times" : null);
    }

    [Fact]
    public void Plan_AGroupYearWithAnAnswerer_LikeThe42Of2019_TellsWhoYouTalkedWith_BetweenYourPlaceAndYourWords()
    {
        // Arrange
        var year = Group(ownerMessages: 120) with
        {
            InGroup = InGroup2018 with
            {
                RepliesReceived = 14,
                RepliesSent = 9,
                Repliers = [new WrappedMemberCount("5", "Iryna", 8), new WrappedMemberCount("3", "m", 6)],
                RepliedTo = [new WrappedMemberCount("3", "m", 9)],
            },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Where(slide => slide.Section == WrappedSection.You).Select(slide => slide.Kind).Should().Equal(YourPlace, WhoYouTalkedWith, YourWords);
        Text(slides.Single(slide => slide.Kind == WhoYouTalkedWith).Lead).Should().Be("14 replies to you from 2 members, and you replied 9 times.");
    }

    [Fact]
    public void Plan_AGroupYearOfAnOwnerUnderTenMessages_IsAboutTheGroupAlone()
    {
        // Arrange
        var year = Group(ownerMessages: 9);

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Select(slide => slide.Kind).Should().Equal(Cover, GroupYear, Podium, GroupBiggestDay, WhenGroupTalks, GroupWord, Poster);
        slides.Select(slide => slide.Section?.Title).Distinct().Should().Equal(null, "The group", "Finale");
    }

    [Fact]
    public void GroupSlides_LeadWithTheirNumbers()
    {
        // Arrange
        var year = Group(32);

        // Act
        var leads = WrappedSlidePlanner.Plan(year).ToDictionary(slide => slide.Kind, slide => Text(slide.Lead));

        // Assert
        leads[GroupYear].Should().Be("1,807 messages");
        leads[GroupBiggestDay].Should().Be("247 messages");
        leads[WhenGroupTalks].Should().Be("The group’s busiest weekday is Tuesday.");
        leads[GroupWord].Should().Be("136 times — the group’s most used word. And 😂 — 24 times.");
    }

    [Fact]
    public void GroupYear_MarksTheBusiestMonth_AndClaimsToOutshineTheMonthsBefore_WhenItDoes()
    {
        // Arrange
        var year = Group(32) with { MonthlyMessages = Months((1, 10), (2, 20), (3, 40)) };

        // Act
        var slide = SlideOf(year, GroupYear);

        // Assert
        slide.PeakMonth.Should().Be(2);
        Text(slide.Lead).Should().Be("40 messages — more than the first two months together");
    }

    [Fact]
    public void Podium_OfAnOwnerOffIt_ChipsTheOwnersPlace()
    {
        // Arrange
        var year = Group(32);

        // Act
        var slide = SlideOf(year, Podium);

        // Assert
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("you · 27th of 33 · 32 messages");
    }

    [Fact]
    public void Podium_WithTheOwnerOnIt_HasNoChip()
    {
        // Arrange
        var people = Group(32).People.Where(person => !person.IsOwner).ToList();
        var year = Group(32) with { People = [people[0], Me with { Messages = 600, Share = 0.11 }, .. people.Skip(1)] };

        // Act
        var slide = SlideOf(year, Podium);

        // Assert
        slide.Chips.Should().BeEmpty();
    }

    [Fact]
    public void GroupBiggestDay_ChipsTheOwnersMessagesThatDay_AndTellsTheLongestConversationOnIt()
    {
        // Arrange
        var day = new DateTime(2018, 6, 6);
        var longest = Session(day.AddHours(14), TimeSpan.FromHours(7), messages: 120);
        var year = Group(32) with
        {
            OwnerCalendar = new WrappedCalendar { Days = [new WrappedDay(day, 12, "o")] },
            LongestSession = longest,
        };

        // Act
        var slide = SlideOf(year, GroupBiggestDay);

        // Assert
        Text(slide.Lead).Should().Be("247 messages and the year’s longest conversation — 7 hours, 120 messages");
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("you · 12 messages that day");
    }

    [Theory]
    [InlineData(22, 18)]
    [InlineData(23, 1)]
    public void MessageOfTheYear_LeadsWithItsCountAndStatisticsDay(int day, int hour)
    {
        // Arrange
        var sent = new DateTime(2018, 5, day, hour, 30, 0);
        var year = Group(32) with { InGroup = InGroup2018 with { MostRepliedMessage = Message("5", "Iryna", sent, 3) } };

        // Act
        var slide = SlideOf(year, MessageOfTheYear);

        // Assert
        Text(slide.Lead).Should().Be("3 replies on 22 May.");
    }

    [Fact]
    public void YourPlace_ChipsTheRankAndTheShare_AndTilesTheHeadlinesNumbers()
    {
        // Arrange
        var year = Group(32) with { Owner = Group(32).Owner with { Words = 611 } };

        // Act
        var slide = SlideOf(year, YourPlace);

        // Assert
        slide.Chips.Select(chip => chip.ToString()).Should().Equal("27th of 33 by messages", "0.60% of the group’s messages");
        slide.Tiles.Should().Equal(
            new WrappedTile("Your messages", "32", "611 words", WrappedTone.Owner),
            new WrappedTile("Characters a message", "111", "the group: 37", WrappedTone.Owner),
            new WrappedTile("Conversations", "19", "of 120 the group had"));
    }

    [Fact]
    public void YourPlace_HeadlinedByAStreak_TilesTheStreak()
    {
        // Arrange
        var day = new DateTime(2018, 4, 2);
        var year = Group(32) with
        {
            StyleComparison = null,
            OwnerCalendar = new WrappedCalendar { LongestStreak = new TimePeriod(day, day.AddDays(7)) },
        };

        // Act
        var slide = SlideOf(year, YourPlace);

        // Assert
        slide.Headline.ToString().Should().Be("You wrote 8 days in a row");
        slide.Tiles.Select(tile => tile.Label).Should().Equal("Your messages", "Days in a row", "Conversations");
    }

    [Fact]
    public void GroupMembers_AreNamedInTheirOwnColors_TheFoldedOnesInThePeaks()
    {
        // Arrange
        var year = Group(32) with
        {
            MemberColors = new Dictionary<string, string> { ["3"] = "#52c41a", [OwnerId] = "#1890ff" },
            InGroup = InGroup2018 with { Repliers = [new WrappedMemberCount("5", "Iryna", 4)] },
        };

        // Act
        var slides = WrappedSlidePlanner.Plan(year);

        // Assert
        slides.Single(slide => slide.Kind == Podium).Headline.Parts[0].Should().Be(new WrappedTextPart("m", WrappedTone.Member, "#52c41a"));
        slides.Single(slide => slide.Kind == WhoYouTalkedWith).Headline.Parts[0].Should().Be(new WrappedTextPart("Iryna", WrappedTone.Peak));
    }
}
