using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedBuilderFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public class WrappedBuilderDayBoundaryTests
{
    [Fact]
    public void Build_PastTheDayBoundary_CountsNewYearsNightTowardTheOldYear()
    {
        // Act
        var result = Build(Private([.. NewYearsNights()]), 2024);

        // Assert
        result.AvailableYears.Should().Equal(2024, 2023);
        result.TotalMessages.Should().Be(3);
        result.Calendar.BiggestDay!.Day.Should().Be(new DateTime(2024, 12, 31));
        result.Calendar.BiggestDay.Messages.Should().Be(2);
        result.Calendar.DaysWithMessages.Should().Be(2);
        result.MonthlyMessages.Sum().Should().Be(2, "New Year's night is the old year's day but January of the next on the clock");
    }

    [Fact]
    public void Build_AtMidnight_KeepsTheCalendarYear()
    {
        // Arrange
        var history = new DialogAnalysisResult(
            "test", "Test", NewYearsNights(), [UserA, UserB],
            new StatisticsConfiguration { DayBoundary = DayBoundary.Midnight }, DialogKind.Private);

        // Act
        var result = Build(history, 2024, settings: StatisticsSettings.Default with { DayStartHour = 0 });

        // Assert
        result.AvailableYears.Should().Equal(2025, 2024);
        result.TotalMessages.Should().Be(3);
        result.Calendar.DaysWithMessages.Should().Be(3);
    }

    [Fact]
    public void Build_NightTalks_GatherTheMessagesFromMidnightToTheDayBoundary()
    {
        // Arrange
        var latest = TestMessages.Text("b-late", UserB.Id, new DateTime(2024, 3, 2, 2, 37, 0), "still up?");
        var history = Private(
            TestMessages.Text("a-evening", UserA.Id, new DateTime(2024, 3, 1, 23, 30, 0), "evening"),
            TestMessages.Text("a-night", UserA.Id, new DateTime(2024, 3, 2, 0, 30, 0), "night"),
            latest,
            TestMessages.Text("a-may", UserA.Id, new DateTime(2024, 5, 10, 1, 0, 0), "another night"),
            TestMessages.Text("b-noon", UserB.Id, new DateTime(2024, 5, 10, 12, 0, 0), "noon"));

        // Act
        var result = Build(history, 2024);

        // Assert
        var nights = result.NightTalks!;
        nights.Messages.Should().Be(3);
        nights.Latest.MessageId.Should().Be("b-late");
        nights.Latest.Name.Should().Be("Bob");
        result.Owner.NightMessages.Should().Be(2);
        result.Partner!.NightMessages.Should().Be(1);
        nights.BusiestNights.Select(night => night.Day).Should().Equal(new DateTime(2024, 3, 1), new DateTime(2024, 5, 9));
        nights.BusiestNights[0].Messages.Should().Equal(
            new WrappedNightMessage(new TimeSpan(0, 30, 0), UserA.Id), new WrappedNightMessage(new TimeSpan(2, 37, 0), UserB.Id));
        result.DayStart.Should().Be(TimeSpan.FromHours(4));
    }

    [Fact]
    public void Build_NightTalks_AtAMidnightBoundary_AreAbsent()
    {
        // Arrange
        var history = new DialogAnalysisResult(
            "test", "Test",
            [
                TestMessages.Text("a1", UserA.Id, new DateTime(2024, 3, 2, 0, 30, 0), "night"),
                TestMessages.Text("b1", UserB.Id, new DateTime(2024, 3, 2, 2, 0, 0), "night"),
            ],
            [UserA, UserB], new StatisticsConfiguration { DayBoundary = DayBoundary.Midnight }, DialogKind.Private);

        // Act
        var result = Build(history, 2024, settings: StatisticsSettings.Default with { DayStartHour = 0 });

        // Assert
        result.NightTalks.Should().BeNull();
        result.Owner.NightMessages.Should().Be(0);
    }

    [Fact]
    public void Build_PhotoDay_CountsAPhotoPastMidnightTowardTheDayBefore()
    {
        // Arrange
        var history = Private(
            CreatePhoto("p1", UserA.Id, new DateTime(2024, 4, 10, 12, 0, 0)),
            CreatePhoto("p2", UserA.Id, new DateTime(2024, 4, 10, 18, 0, 0)),
            CreatePhoto("p3", UserB.Id, new DateTime(2024, 4, 11, 2, 0, 0)),
            CreatePhoto("p4", UserB.Id, new DateTime(2024, 4, 11, 12, 0, 0)),
            CreatePhoto("p5", UserB.Id, new DateTime(2024, 4, 11, 13, 0, 0)));

        // Act
        var result = Build(history, 2024);

        // Assert
        var photoDay = result.PhotoDay!;
        photoDay.Day.Should().Be(new DateTime(2024, 4, 10));
        photoDay.Photos.Should().Equal(
            new WrappedPhoto(new DateTime(2024, 4, 10, 12, 0, 0), UserA.Id),
            new WrappedPhoto(new DateTime(2024, 4, 10, 18, 0, 0), UserA.Id),
            new WrappedPhoto(new DateTime(2024, 4, 11, 2, 0, 0), UserB.Id));
        photoDay.FirstMessageId.Should().Be("p1");
        result.PhotosCount.Should().Be(5);
    }

    [Fact]
    public void Build_MessagesOfTheNight_AreOfTheDaysHighlightsPrint_AndEveryDayIsOfTheYear()
    {
        // Arrange — the first message after New Year's midnight is still the old year's, and that year's longest.
        var history = Private(
            TestMessages.Text("1", UserA.Id, new DateTime(2024, 3, 2, 1, 30, 0), "hi"),
            TestMessages.Text("2", UserB.Id, new DateTime(2025, 1, 1, 1, 30, 0), "a long wish for the new year"),
            TestMessages.Text("3", UserA.Id, new DateTime(2025, 1, 1, 4, 0, 0), "thanks"),
            TestMessages.Text("4", UserB.Id, new DateTime(2025, 6, 2, 1, 30, 0), "the longest message of its year"));

        // Act
        var oldYear = Build(history, 2024);
        var newYear = Build(history, 2025);

        // Assert
        (oldYear.FirstMessage!.MessageId, oldYear.FirstMessage.Day).Should().Be(("1", new DateTime(2024, 3, 1)));
        (oldYear.LongestMessage!.MessageId, oldYear.LongestMessage.Day).Should().Be(("2", new DateTime(2024, 12, 31)));
        (newYear.FirstMessage!.MessageId, newYear.FirstMessage.Day).Should().Be(("3", new DateTime(2025, 1, 1)));
        (newYear.LongestMessage!.MessageId, newYear.LongestMessage.Day).Should().Be(("4", new DateTime(2025, 6, 1)));
        newYear.LongestMessage.Date.Should().Be(new DateTime(2025, 6, 2, 1, 30, 0));
    }

    [Fact]
    public void Build_SessionStartedBeforeTheDayBoundary_BelongsToTheDayBefore()
    {
        // Arrange
        var when = new DateTime(2024, 6, 2, 2, 0, 0);
        var history = Private(
            TestMessages.Text("s1", UserB.Id, when, "hi"),
            TestMessages.Text("s2", UserA.Id, when.AddMinutes(5), "hey"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.LongestSession.Should().BeEquivalentTo(new { Day = new DateTime(2024, 6, 1) });
    }

    private static List<Message> NewYearsNights() =>
    [
        TestMessages.Text("1", UserA.Id, new DateTime(2024, 1, 1, 2, 0, 0), "happy new year"),
        TestMessages.Text("2", UserB.Id, new DateTime(2024, 6, 1, 12, 0, 0), "hi"),
        TestMessages.Text("3", UserA.Id, new DateTime(2024, 12, 31, 23, 0, 0), "almost there"),
        TestMessages.Text("4", UserB.Id, new DateTime(2025, 1, 1, 2, 0, 0), "happy new year"),
    ];

    private static Message CreatePhoto(string id, string fromId, DateTime date)
    {
        var photo = TestMessages.Text(id, fromId, date, string.Empty);
        photo.Media = new Media { Type = MediaType.Photo };
        return photo;
    }
}
