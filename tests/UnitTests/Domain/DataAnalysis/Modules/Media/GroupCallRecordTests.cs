using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public class GroupCallRecordTests
{
    private static readonly DateTime Start = new(2022, 4, 30, 21, 7, 0);

    [Fact]
    public void Of_AStartAndItsEnd_AreOneCall_OfTheStarter_AsLongAsTheEndSays()
    {
        // Act
        var calls = GroupCallRecord.Of(
        [
            Started("1", "starter", Start),
            Ended("2", "ender", Start.AddMinutes(10), seconds: 600),
        ]);

        // Assert
        calls.Select(Shown).Should().Equal(("1", "starter", 600));
        calls[0].IsTimed.Should().BeTrue();
    }

    [Fact]
    public void Of_AStartWithoutAnEnd_IsStillOpen()
    {
        // Act
        var calls = GroupCallRecord.Of([Started("1", "starter", Start)]);

        // Assert
        calls.Should().ContainSingle().Which.IsStillOpen.Should().BeTrue();
        calls[0].IsTimed.Should().BeFalse();
        calls[0].IsLeftOpen.Should().BeFalse();
    }

    [Fact]
    public void Of_AnEndWithoutAStart_IsACallOfWhoeverEndedIt()
    {
        // Act
        var calls = GroupCallRecord.Of([Ended("2", "ender", Start, seconds: 300)]);

        // Assert
        calls.Select(Shown).Should().Equal(("2", "ender", 300));
    }

    [Fact]
    public void Of_AVoiceChatClosedMonthsLater_AndANewOneAMinuteAfter_AreTwoCalls_TheFirstLeftOpen_TheSecondStillOpen()
    {
        // Arrange
        var end = Start.AddSeconds(10_961_099);

        // Act
        var calls = GroupCallRecord.Of(
        [
            Started("370628", "u1", Start),
            Ended("377472", "u1", end, seconds: 10_961_099),
            Started("377473", "u2", end.AddMinutes(1)),
        ]);

        // Assert
        calls.Should().HaveCount(2);
        calls[0].IsLeftOpen.Should().BeTrue();
        calls[0].IsTimed.Should().BeFalse();
        calls[1].StarterId.Should().Be("u2");
        calls[1].IsStillOpen.Should().BeTrue();
    }

    [Fact]
    public void Of_AnEndClosesTheLatestStart_AndAStartItPassedStaysOpen()
    {
        // Act
        var calls = GroupCallRecord.Of(
        [
            Started("1", "a", Start),
            Started("2", "b", Start.AddHours(1)),
            Ended("3", "b", Start.AddHours(2), seconds: 3600),
        ]);

        // Assert
        calls.Select(Shown).Should().Equal(("1", "a", null), ("2", "b", 3600));
    }

    [Fact]
    public void IsLeftOpen_OnlyOverADay()
    {
        // Act
        var aDay = new GroupCallRecord(Started("1", "a", Start), 86_400);
        var overADay = aDay with { DurationSeconds = 86_401 };

        // Assert
        aDay.IsLeftOpen.Should().BeFalse();
        aDay.IsTimed.Should().BeTrue();
        overADay.IsLeftOpen.Should().BeTrue();
    }

    private static (string MessageId, string StarterId, int? DurationSeconds) Shown(GroupCallRecord call) =>
        (call.Opening.MessageId, call.StarterId, call.DurationSeconds);

    private static Message Started(string id, string starterId, DateTime date) =>
        new() { MessageId = id, FromId = starterId, Date = date, Call = new Call { Type = CallType.GroupCallStart } };

    private static Message Ended(string id, string enderId, DateTime date, int seconds) =>
        new() { MessageId = id, FromId = enderId, Date = date, Call = new Call { Type = CallType.GroupCall, Duration = seconds } };
}
