using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public class CallStatisticsTests
{
    [Fact]
    public void EmptyMessages_ReturnsZeroMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalCallsCount.Should().Be(0);
        statistics.AudioCallsCount.Should().Be(0);
        statistics.VideoCallsCount.Should().Be(0);
        statistics.TotalDurationSeconds.Should().Be(0);
        statistics.AudioCallsDurationSeconds.Should().Be(0);
        statistics.VideoCallsDurationSeconds.Should().Be(0);
        statistics.AverageCallDurationSeconds.Should().BeNull();
        statistics.LongestCallDurationSeconds.Should().BeNull();
        statistics.ShortestCallDurationSeconds.Should().BeNull();
        statistics.MissedCallsCount.Should().Be(0);
        statistics.CompletedCallsCount.Should().Be(0);
        statistics.DeclinedCallsCount.Should().Be(0);
        statistics.MissedCallRate.Should().BeNull();
        statistics.GroupCallsCount.Should().Be(0);
        statistics.GroupCallsDurationSeconds.Should().Be(0);
        statistics.AverageGroupCallDurationSeconds.Should().Be(0);
    }

    [Fact]
    public void DiscardReasons_SplitCompletedMissedDeclined()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 120, CallDiscardReason.Hangup),
            MessageWithCall(CallType.AudioCall, duration: 0, CallDiscardReason.Missed),
            MessageWithCall(CallType.VideoCall, duration: 300, CallDiscardReason.Disconnect),
            MessageWithCall(CallType.VideoCall, duration: 0, CallDiscardReason.Busy),
            MessageWithCall(CallType.AudioCall, duration: 0, CallDiscardReason.Missed),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalCallsCount.Should().Be(5);
        statistics.CompletedCallsCount.Should().Be(2);
        statistics.MissedCallsCount.Should().Be(2);
        statistics.DeclinedCallsCount.Should().Be(1);
        statistics.MissedCallRate.Should().BeApproximately(0.4, 1e-9);
        statistics.AverageCallDurationSeconds.Should().Be(210);
        statistics.LongestCallDurationSeconds.Should().Be(300);
        statistics.ShortestCallDurationSeconds.Should().Be(120);
    }

    [Fact]
    public void ReasonlessCorpus_FallsBackToTheDuration()
    {
        // Arrange — no discard reasons: duration is the only signal.
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 120),
            MessageWithCall(CallType.AudioCall, duration: 0),
            MessageWithCall(CallType.VideoCall, duration: 60),
            MessageWithCall(CallType.VideoCall, duration: 0),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert — a call of no length is missed; declined is unknowable, so zero.
        statistics.TotalCallsCount.Should().Be(4);
        statistics.MissedCallsCount.Should().Be(2);
        statistics.CompletedCallsCount.Should().Be(2);
        statistics.DeclinedCallsCount.Should().Be(0);
        (statistics.CompletedCallsCount + statistics.MissedCallsCount + statistics.DeclinedCallsCount)
            .Should().Be(statistics.TotalCallsCount);
        statistics.AverageCallDurationSeconds.Should().Be(90);
    }

    [Fact]
    public void AnsweredCallWithoutLength_IsCompleted_WhileAHangupWithoutLengthStaysMissed()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 0, CallDiscardReason.Answered),
            MessageWithCall(CallType.VideoCall, duration: 0, CallDiscardReason.Hangup),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.CompletedCallsCount.Should().Be(1);
        statistics.MissedCallsCount.Should().Be(1);
        statistics.Calls.Select(call => call.Outcome).Should().Equal(CallOutcome.Completed, CallOutcome.Missed);
    }

    [Fact]
    public void AnsweredCallWithoutLength_StaysOutOfEveryLengthFigure_ButCountsAsCompleted()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 0, CallDiscardReason.Answered),
            MessageWithCall(CallType.AudioCall, duration: 120, CallDiscardReason.Hangup),
            MessageWithCall(CallType.VideoCall, duration: 30, CallDiscardReason.Hangup),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.CompletedCallsCount.Should().Be(3);
        statistics.TimedCallsCount.Should().Be(2);
        statistics.DurationsUnknown.Should().BeFalse();
        statistics.AverageCallDurationSeconds.Should().Be(75);
        statistics.ShortestCallDurationSeconds.Should().Be(30);
        statistics.LongestCallDurationSeconds.Should().Be(120);
        statistics.DurationBuckets.Sum(bucket => bucket.Count).Should().Be(2);
    }

    [Fact]
    public void OnlyAnsweredCallsWithoutLength_LeaveTheDurationsUnknown_WhileOnlyMissedCallsDoNot()
    {
        // Arrange
        var answered = new[] { MessageWithCall(CallType.AudioCall, duration: 0, CallDiscardReason.Answered) };
        var missed = new[] { MessageWithCall(CallType.AudioCall, duration: 0, CallDiscardReason.Missed) };

        // Act
        var answeredOnly = new CallStatistics(new MessagesCache(answered));
        var missedOnly = new CallStatistics(new MessagesCache(missed));

        // Assert
        answeredOnly.CompletedCallsCount.Should().Be(1);
        answeredOnly.TimedCallsCount.Should().Be(0);
        answeredOnly.DurationsUnknown.Should().BeTrue();
        answeredOnly.DurationBuckets.Should().OnlyContain(bucket => bucket.Count == 0);
        missedOnly.DurationsUnknown.Should().BeFalse("no call was answered, so nobody talked: a zero total is known");
        missedOnly.MissedCallRate.Should().Be(1);
        missedOnly.AverageCallDurationSeconds.Should().BeNull("there is no answered call to take a length of");
        missedOnly.ShortestCallDurationSeconds.Should().BeNull();
    }

    [Fact]
    public void GroupCalls_TrackedSeparatelyFromOneToOneFigures()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 100),
            MessageWithCall(CallType.GroupCall, duration: 600),
            MessageWithCall(CallType.GroupCall, duration: 1200),
            MessageWithCall(CallType.GroupCall, duration: 0),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert — group calls stay out of every one-to-one figure.
        statistics.TotalCallsCount.Should().Be(1);
        statistics.AudioCallsCount.Should().Be(1);
        statistics.CompletedCallsCount.Should().Be(1);
        statistics.MissedCallsCount.Should().Be(0);

        statistics.GroupCallsCount.Should().Be(3);
        statistics.GroupCallsDurationSeconds.Should().Be(1800);
        statistics.AverageGroupCallDurationSeconds.Should().Be(900);
        statistics.TimedGroupCallsCount.Should().Be(2);
        statistics.GroupCallDurationsUnknown.Should().BeFalse();
    }

    [Fact]
    public void GroupCalls_LeftOpenOrStillOpen_CountAsCalls_ButStayOutOfTheTotalAndAverage()
    {
        // Arrange
        var start = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new[]
        {
            MessageWithCall(CallType.GroupCallStart, duration: 0, date: start),
            MessageWithCall(CallType.GroupCall, duration: 1200, date: start.AddMinutes(20)),
            MessageWithCall(CallType.GroupCallStart, duration: 0, date: start.AddDays(1)),
            MessageWithCall(CallType.GroupCall, duration: 2 * 86_400, date: start.AddDays(3)),
            MessageWithCall(CallType.GroupCallStart, duration: 0, date: start.AddDays(4)),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.GroupCallsCount.Should().Be(3);
        statistics.TimedGroupCallsCount.Should().Be(1);
        statistics.LeftOpenGroupCallsCount.Should().Be(1);
        statistics.StillOpenGroupCallsCount.Should().Be(1);
        statistics.GroupCallsDurationSeconds.Should().Be(1200);
        statistics.AverageGroupCallDurationSeconds.Should().Be(1200);
    }

    [Fact]
    public void AMembersGroupCalls_AreThoseTheyStarted_WhoeverEndedThem()
    {
        // Arrange
        var start = new DateTime(2024, 1, 1, 10, 0, 0);
        var users = new List<User> { new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" } };
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "a", Date = start, Text = "call?" },
            new() { MessageId = "2", FromId = "a", Date = start.AddMinutes(1), Call = new Call { Type = CallType.GroupCallStart } },
            new() { MessageId = "3", FromId = "b", Date = start.AddMinutes(31), Call = new Call { Type = CallType.GroupCall, Duration = 1800 } },
            new() { MessageId = "4", FromId = "b", Date = start.AddHours(2), Text = "thanks" },
        };

        // Act
        var analysis = new DialogAnalysisResult("g", "G", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        analysis.WholeDialogStatistics.CallStatistics.GroupCallsCount.Should().Be(1);
        analysis.WholeDialogStatistics.CallStatistics.GroupCallsDurationSeconds.Should().Be(1800);
        var byMember = analysis.ParticipantsStatistics.ToDictionary(stats => stats.MemberId, stats => stats.CallStatistics);
        byMember["a"].GroupCallsCount.Should().Be(1);
        byMember["a"].GroupCallsDurationSeconds.Should().Be(1800);
        byMember["b"].GroupCallsCount.Should().Be(0);
    }

    [Fact]
    public void GroupCallsWithoutALength_LeaveTheGroupCallDurationsUnknown()
    {
        // Arrange
        var messages = new[] { MessageWithCall(CallType.GroupCall, duration: 0) };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));
        var withoutGroupCalls = new CallStatistics(new MessagesCache(Array.Empty<Message>()));

        // Assert
        statistics.GroupCallDurationsUnknown.Should().BeTrue();
        withoutGroupCalls.GroupCallDurationsUnknown.Should().BeFalse();
    }

    [Fact]
    public void CallTypeNone_IsIgnored()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.None, duration: 120),
            TextMessage()
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalCallsCount.Should().Be(0);
        statistics.TotalDurationSeconds.Should().Be(0);
        statistics.MissedCallsCount.Should().Be(0);
    }

    [Fact]
    public void AudioAndVideoCalls_CountSeparatelyAndTotal()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 30),
            MessageWithCall(CallType.AudioCall, duration: 45),
            MessageWithCall(CallType.VideoCall, duration: 60),
            MessageWithCall(CallType.None, duration: 90)
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.AudioCallsCount.Should().Be(2);
        statistics.VideoCallsCount.Should().Be(1);
        statistics.TotalCallsCount.Should().Be(3);
    }

    [Fact]
    public void AudioAndVideoCalls_SumDurationsSeparatelyAndTotal()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 30),
            MessageWithCall(CallType.AudioCall, duration: 45),
            MessageWithCall(CallType.VideoCall, duration: 60),
            MessageWithCall(CallType.VideoCall, duration: 15)
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.AudioCallsDurationSeconds.Should().Be(75);
        statistics.VideoCallsDurationSeconds.Should().Be(75);
        statistics.TotalDurationSeconds.Should().Be(150);
    }

    [Fact]
    public void HowLongAMissedOrDeclinedCallRang_AddsNothingToTheCallTime()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 100, CallDiscardReason.Hangup),
            MessageWithCall(CallType.AudioCall, duration: 40, CallDiscardReason.Missed),
            MessageWithCall(CallType.VideoCall, duration: 15, CallDiscardReason.Busy),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.AudioCallsDurationSeconds.Should().Be(100);
        statistics.VideoCallsDurationSeconds.Should().Be(0);
        statistics.TotalDurationSeconds.Should().Be(100);
        statistics.Calls.Select(call => call.DurationSeconds).Should().Equal(100, 0, 0);
    }

    [Fact]
    public void MissedCalls_AreExcludedFromCompletedCallDurationMetrics()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 0),
            MessageWithCall(CallType.AudioCall, duration: 30),
            MessageWithCall(CallType.VideoCall, duration: 90)
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.MissedCallsCount.Should().Be(1);
        statistics.AverageCallDurationSeconds.Should().Be(60);
        statistics.ShortestCallDurationSeconds.Should().Be(30);
        statistics.LongestCallDurationSeconds.Should().Be(90);
    }

    [Fact]
    public void DurationBuckets_CountCompletedCallsByLength_WithExclusiveUpperBounds()
    {
        // Arrange — missed and group calls stay out; a call exactly on a boundary belongs to the longer bucket.
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 0),
            MessageWithCall(CallType.AudioCall, duration: 59),
            MessageWithCall(CallType.AudioCall, duration: 60),
            MessageWithCall(CallType.VideoCall, duration: 299),
            MessageWithCall(CallType.AudioCall, duration: 30 * 60),
            MessageWithCall(CallType.VideoCall, duration: 2 * 60 * 60),
            MessageWithCall(CallType.AudioCall, duration: 3 * 60 * 60),
            MessageWithCall(CallType.GroupCall, duration: 45),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.DurationBuckets.Should().Equal(
            new MinuteBucket(0, 1, 1),
            new MinuteBucket(1, 5, 2),
            new MinuteBucket(5, 30, 0),
            new MinuteBucket(30, 60, 1),
            new MinuteBucket(60, 180, 1),
            new MinuteBucket(180, null, 1));
        statistics.DurationBuckets.Sum(bucket => bucket.Count).Should().Be(statistics.TimedCallsCount);
    }

    [Fact]
    public void DurationBuckets_WithoutCompletedCalls_KeepEveryBucketAtZero()
    {
        // Arrange
        var messages = new[] { MessageWithCall(CallType.AudioCall, duration: 0), TextMessage() };

        // Act
        var withMissedCallOnly = new CallStatistics(new MessagesCache(messages));
        var withoutMessages = new CallStatistics(new MessagesCache(Array.Empty<Message>()));

        // Assert
        int[] expectedStarts = [0, .. StatisticsConstants.Calls.DurationBuckets.UpperBounds];
        foreach (var statistics in new[] { withMissedCallOnly, withoutMessages })
        {
            statistics.DurationBuckets.Select(bucket => bucket.FromMinutes).Should().Equal(expectedStarts);
            statistics.DurationBuckets.Should().OnlyContain(bucket => bucket.Count == 0);
        }
    }

    [Fact]
    public void MonthlyCalls_SplitEachMonthWithACall_IntoCompletedAudio_CompletedVideo_AndUnanswered()
    {
        // Arrange
        var january = new DateTime(2024, 1, 15, 10, 0, 0);
        var march = new DateTime(2024, 3, 2, 10, 0, 0);
        var messages = new[]
        {
            MessageWithCall(CallType.AudioCall, duration: 60, date: january),
            MessageWithCall(CallType.VideoCall, duration: 120, date: january),
            MessageWithCall(CallType.AudioCall, duration: 0, date: january),
            MessageWithCall(CallType.GroupCall, duration: 600, date: new DateTime(2024, 2, 10, 10, 0, 0)),
            MessageWithCall(CallType.VideoCall, duration: 0, CallDiscardReason.Busy, march),
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages), byMonth: true);

        // Assert
        statistics.MonthlyCalls.Should().Equal(
            new MonthlyCallCount { Year = 2024, Month = 1, CompletedAudioCount = 1, CompletedVideoCount = 1, MissedOrDeclinedCount = 1 },
            new MonthlyCallCount { Year = 2024, Month = 3, MissedOrDeclinedCount = 1 });
    }

    [Fact]
    public void MonthlyCalls_AreEmpty_UnlessAskedFor()
    {
        // Arrange
        var messages = new[] { MessageWithCall(CallType.AudioCall, duration: 60) };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.MonthlyCalls.Should().BeEmpty("a participant's scope does not draw the timeline");
    }

    [Fact]
    public void Calls_ListEveryOneToOneCall_WithItsCallerTypeOutcomeAndDuration()
    {
        // Arrange
        var lateNight = new DateTime(2024, 1, 16, 2, 30, 0);
        var answered = MessageWithCall(CallType.AudioCall, duration: 90, CallDiscardReason.Hangup, lateNight);
        answered.FromId = "caller";
        var declined = MessageWithCall(CallType.VideoCall, duration: 0, CallDiscardReason.Busy);
        var messages = new[]
        {
            answered,
            TextMessage(),
            MessageWithCall(CallType.GroupCall, duration: 600),
            declined,
        };

        // Act
        var statistics = new CallStatistics(new MessagesCache(messages));

        // Assert
        statistics.Calls.Should().Equal(
            new CallRecord(answered.MessageId, lateNight, "caller", CallType.AudioCall, CallOutcome.Completed, 90),
            new CallRecord(declined.MessageId, declined.Date, declined.FromId, CallType.VideoCall, CallOutcome.Declined, 0));
    }

    private static Message MessageWithCall(
        CallType type, int duration, CallDiscardReason reason = CallDiscardReason.None, DateTime? date = null)
    {
        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Date = date ?? new DateTime(2024, 1, 1, 10, 0, 0),
            Text = "call",
            Call = new Call { Type = type, Duration = duration, DiscardReason = reason }
        };
    }

    private static Message TextMessage()
    {
        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Date = new DateTime(2024, 1, 1, 10, 0, 0),
            Text = "plain text"
        };
    }
}
