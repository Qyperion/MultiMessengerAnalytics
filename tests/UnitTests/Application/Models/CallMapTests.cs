using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class CallMapTests
{
    private static readonly DayBoundary FourInTheMorning = new(4);

    [Fact]
    public void ACallAfterMidnight_StaysWithItsEvening_AndCountsItsHoursPastTwentyFour()
    {
        // Arrange
        var call = Call("1", new DateTime(2024, 3, 16, 2, 30, 0));

        // Act
        var point = CallMap.Of([call], FourInTheMorning, id => id).Points.Should().ContainSingle().Subject;

        // Assert
        point.Day.Should().Be(new DateTime(2024, 3, 15));
        point.HourOfDay.Should().Be(26.5);
    }

    [Fact]
    public void ACallAtTheDaysFirstHour_OpensTheNewDay()
    {
        // Arrange
        var call = Call("1", new DateTime(2024, 3, 16, 4, 0, 0));

        // Act
        var map = CallMap.Of([call], FourInTheMorning, id => id);

        // Assert
        map.DayStartHour.Should().Be(4);
        map.Points[0].Day.Should().Be(new DateTime(2024, 3, 16));
        map.Points[0].HourOfDay.Should().Be(4);
    }

    [Fact]
    public void Kinds_SplitAnsweredCallsByType_AndUnansweredOnesByOutcome()
    {
        // Arrange
        CallRecord[] calls =
        [
            Call("1", type: CallType.VideoCall, outcome: CallOutcome.Missed, seconds: 0),
            Call("2", type: CallType.VideoCall),
            Call("3", outcome: CallOutcome.Declined, seconds: 0),
            Call("4"),
        ];

        // Act
        var map = CallMap.Of(calls, FourInTheMorning, id => id);

        // Assert
        map.Points.Select(point => point.Kind).Should().Equal(
            CallMapKind.Missed, CallMapKind.Video, CallMapKind.Declined, CallMapKind.Audio);
        map.Kinds.Should().Equal(CallMapKind.Audio, CallMapKind.Video, CallMapKind.Missed, CallMapKind.Declined);
    }

    [Fact]
    public void WithoutCallDurations_AnAnsweredCallsTooltipNamesNoLength()
    {
        // Arrange
        CallRecord[] calls = [Call("1", callerId: "a", seconds: 90)];

        // Act
        var signal = CallMap.Of(calls, FourInTheMorning, id => id, tellsDurations: false);
        var live = CallMap.Of(calls, FourInTheMorning, id => id);

        // Assert
        signal.Points[0].TooltipLines.Should().HaveCount(2);
        live.Points[0].TooltipLines.Should().HaveCount(3);
    }

    [Fact]
    public void AnAnsweredCallWhoseLengthWasNotKept_NamesNoLength_EvenWhereTheSourceTellsDurations()
    {
        // Arrange
        CallRecord[] calls = [Call("1", callerId: "a", seconds: 0)];

        // Act
        var map = CallMap.Of(calls, FourInTheMorning, id => id);

        // Assert
        map.Points[0].TooltipLines.Should().HaveCount(2);
    }

    [Fact]
    public void WithoutCallKinds_AnAnsweredCallIsAPlainCall_InTheLegendAndTheTooltip()
    {
        // Arrange
        CallRecord[] calls = [Call("1", callerId: "a"), Call("2", callerId: "b", outcome: CallOutcome.Missed, seconds: 0)];

        // Act
        var map = CallMap.Of(calls, FourInTheMorning, id => id, tellsKinds: false);

        // Assert
        map.LegendName(CallMapKind.Audio).Should().Be("Call");
        map.LegendName(CallMapKind.Missed).Should().Be("Missed");
        map.Points[0].TooltipLines[1].Should().Be("Call from a");
        map.Points[1].TooltipLines[1].Should().Be("Missed call from b");
        CallMap.Of(calls, FourInTheMorning, id => id).LegendName(CallMapKind.Audio).Should().Be("Audio call");
    }

    [Fact]
    public void TooltipLines_NameTheCaller_AndGiveALengthOnlyToAnAnsweredCall()
    {
        // Arrange
        CallRecord[] calls =
        [
            Call("1", callerId: "a", seconds: 3_900),
            Call("2", callerId: "b", type: CallType.VideoCall, outcome: CallOutcome.Missed, seconds: 0),
        ];

        // Act
        var map = CallMap.Of(calls, FourInTheMorning, id => id == "a" ? "Ann" : "Bob");

        // Assert
        map.Points[0].TooltipLines.Should().HaveCount(3);
        map.Points[0].TooltipLines[1].Should().Be("Audio call from Ann");
        map.Points[0].TooltipLines[2].Should().Be("1h 5m");
        map.Points[1].TooltipLines.Should().HaveCount(2);
        map.Points[1].TooltipLines[1].Should().Be("Missed video call from Bob");
    }

    [Fact]
    public void OnlyTheSecondCaller_TakesTheSecondShape()
    {
        // Arrange
        CallRecord[] calls = [Call("1", callerId: "a"), Call("2", callerId: "b")];

        // Act
        var byShape = CallMap.Of(calls, FourInTheMorning, id => id, secondCallerId: "b");
        var alike = CallMap.Of(calls, FourInTheMorning, id => id);

        // Assert
        byShape.Points.Select(point => point.BySecondCaller).Should().Equal(false, true);
        alike.Points.Should().OnlyContain(point => !point.BySecondCaller);
    }

    [Fact]
    public void OfMessage_FindsTheCallOfAClickedMark_AndNoneForAnotherMap()
    {
        // Arrange
        CallRecord[] calls =
        [
            Call("audio-1", new DateTime(2024, 1, 1, 10, 0, 0)),
            Call("missed", new DateTime(2024, 1, 2, 10, 0, 0), outcome: CallOutcome.Missed, seconds: 0),
            Call("audio-2", new DateTime(2024, 1, 3, 10, 0, 0)),
        ];
        var map = CallMap.Of(calls, FourInTheMorning, id => id);

        // Act & Assert
        map.OfMessage("audio-2")!.Day.Should().Be(new DateTime(2024, 1, 3));
        map.OfMessage("missed")!.Kind.Should().Be(CallMapKind.Missed);
        map.OfMessage("video-1").Should().BeNull("the chart no longer shows this map");
        map.OfMessage(null).Should().BeNull();
    }

    private static CallRecord Call(
        string messageId,
        DateTime? date = null,
        string callerId = "a",
        CallType type = CallType.AudioCall,
        CallOutcome outcome = CallOutcome.Completed,
        int seconds = 60) =>
        new(messageId, date ?? new DateTime(2024, 1, 1, 12, 0, 0), callerId, type, outcome, seconds);
}
