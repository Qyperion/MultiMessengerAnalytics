using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Messages;

public class CallLabelsTests
{
    [Theory]
    [InlineData(CallType.AudioCall, "Audio call")]
    [InlineData(CallType.VideoCall, "Video call")]
    [InlineData(CallType.GroupCall, "Group call")]
    public void CallName_SpellsTheTypeOut(CallType type, string expected) =>
        ConversationLabels.CallName(type).Should().Be(expected);

    [Theory]
    [InlineData(CallType.AudioCall, "Call")]
    [InlineData(CallType.VideoCall, "Call")]
    [InlineData(CallType.GroupCall, "Group call")]
    public void CallName_WithoutCallKinds_SaysOnlyCall_ButKeepsAGroupCall(CallType type, string expected) =>
        ConversationLabels.CallName(type, tellsCallKinds: false).Should().Be(expected);

    [Fact]
    public void Attachment_WithoutCallKinds_SaysCall()
    {
        // Arrange
        var message = new Message { Call = new Call { Type = CallType.AudioCall, Duration = 303 } };

        // Act & Assert
        ConversationLabels.Attachment(message, SourceData.All & ~SourceData.CallKinds).Should().StartWith("Call · ");
    }

    [Fact]
    public void Attachment_WithoutCallDurations_SaysAnAnsweredCallWasCompleted_AndAGroupCallHasNoLength()
    {
        // Arrange
        var answered = new Message { Call = new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Answered } };
        var groupCall = new Message { Call = new Call { Type = CallType.GroupCall, Duration = 600 } };
        const SourceData withoutDurations = SourceData.All & ~SourceData.CallDurations;

        // Act & Assert
        ConversationLabels.Attachment(answered, withoutDurations).Should().Be("Audio call · completed");
        ConversationLabels.Attachment(answered, SourceData.All).Should().Be("Audio call · completed", "its length was not kept, not zero");
        ConversationLabels.Attachment(groupCall, withoutDurations).Should().Be("Group call");
        ConversationLabels.Attachment(groupCall, SourceData.All).Should().StartWith("Group call · ");
    }

    [Fact]
    public void CallOutcomeName_NamesWhatHappened_AsTheOutcomesCardDoes()
    {
        // Arrange
        var completed = new Call { Type = CallType.AudioCall, Duration = 59 };
        var missed = new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Missed };
        var declined = new Call { Type = CallType.VideoCall, DiscardReason = CallDiscardReason.Busy };

        // Assert
        using var _ = new AssertionScope();
        ConversationLabels.CallOutcomeName(completed).Should().Be("Completed");
        ConversationLabels.CallOutcomeName(missed).Should().Be("Missed");
        ConversationLabels.CallOutcomeName(declined).Should().Be("Declined");
    }

    [Fact]
    public void CallOutcomeName_LeavesAGroupCallWithoutOne()
    {
        // Arrange
        var groupCall = new Call { Type = CallType.GroupCall };

        // Act & Assert
        ConversationLabels.CallOutcomeName(groupCall).Should().Be("—");
    }

    [Fact]
    public void CallDuration_ShowsNoZeroForACallThatNeverConnected()
    {
        // Arrange
        var missed = new Call { Type = CallType.AudioCall, DiscardReason = CallDiscardReason.Missed };
        var completed = new Call { Type = CallType.AudioCall, Duration = 364 };

        // Assert
        using var _ = new AssertionScope();
        ConversationLabels.CallDuration(missed).Should().Be("—");
        ConversationLabels.CallDuration(completed).Should().Be("6m 4s");
        ConversationLabels.CallDuration(missed with { Duration = 40 }).Should().Be("—", "a missed call rang, nobody talked");
    }
}
