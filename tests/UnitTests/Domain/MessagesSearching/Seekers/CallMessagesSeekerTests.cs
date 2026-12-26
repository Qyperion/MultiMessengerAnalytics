using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.MessagesSearching.Seekers;

public class CallMessagesSeekerTests
{
    private static Message CreateCallMessage(
        string id, CallType type, int durationSeconds, CallDiscardReason reason = CallDiscardReason.None)
    {
        return new Message
        {
            MessageId = id,
            FromId = "1",
            Date = DateTime.UtcNow,
            Text = string.Empty,
            Call = new Call { Type = type, Duration = durationSeconds, DiscardReason = reason },
        };
    }

    [Fact]
    public void FilterMessages_MinAndMaxDuration_ReturnsCallsInsideRange()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("a", CallType.AudioCall, 60),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions
        {
            MinCallDuration = 30,
            MaxCallDuration = 120,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("a");
    }

    [Fact]
    public void FilterMessages_MinDuration_LeavesOutAMissedCall_HoweverLongItRang()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("missed", CallType.AudioCall, 60, CallDiscardReason.Missed),
            CreateCallMessage("talked", CallType.AudioCall, 60, CallDiscardReason.Hangup),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions { MinCallDuration = 30 });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("talked");
    }

    [Fact]
    public void FilterMessages_MaxDuration_LeavesOutACallWithoutAConversation()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("missed", CallType.AudioCall, 0, CallDiscardReason.Missed),
            CreateCallMessage("talked", CallType.AudioCall, 60, CallDiscardReason.Hangup),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions { MaxCallDuration = 600 });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("talked");
    }

    [Fact]
    public void FilterMessages_MinDurationAboveActual_ExcludesCall()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("a", CallType.AudioCall, 60),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions
        {
            MinCallDuration = 120,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void FilterMessages_ByOutcome_ReturnsMatchingOutcomeOnly()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("completed", CallType.AudioCall, 120),
            CreateCallMessage("missed", CallType.AudioCall, 0, CallDiscardReason.Missed),
            CreateCallMessage("declined", CallType.VideoCall, 0, CallDiscardReason.Busy),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions
        {
            ContainOutcomes = [CallOutcome.Missed],
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("missed");
    }

    [Theory]
    [InlineData(CallOutcome.Missed)]
    [InlineData(CallOutcome.Completed)]
    public void FilterMessages_ByOutcome_LeavesOutAGroupCall_WhichHasNone(CallOutcome outcome)
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("unanswered group", CallType.GroupCall, 0),
            CreateCallMessage("group", CallType.GroupCall, 600),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions
        {
            ContainOutcomes = [outcome],
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void FilterMessages_WithoutAnOutcomeFilter_FindsAGroupCallWithoutDuration()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("missed", CallType.AudioCall, 0),
            CreateCallMessage("unanswered group", CallType.GroupCall, 0),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions());

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Select(found => found.Message.MessageId).Should().Equal("missed", "unanswered group");
    }

    [Fact]
    public void FilterMessages_GroupCallType_IsSearchable()
    {
        // Arrange
        var messages = new[]
        {
            CreateCallMessage("audio", CallType.AudioCall, 60),
            CreateCallMessage("group", CallType.GroupCall, 600),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions
        {
            ContainCallTypes = [CallType.GroupCall],
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("group");
    }

    [Fact]
    public void FilterMessages_AGroupCallOfAStartAndAnEnd_IsOneCall_OfItsStarter_AsLongAsItsEndSays()
    {
        // Arrange — Ann starts, Bob ends; Ann's next call has no end yet.
        Message[] messages =
        [
            GroupCall("1", "ann", minute: 0, CallType.GroupCallStart),
            GroupCall("2", "bob", minute: 10, CallType.GroupCall, seconds: 600),
            GroupCall("3", "ann", minute: 90, CallType.GroupCallStart),
        ];

        // Act
        var all = new CallMessagesSeeker(new CallMessagesSearchOptions()).FilterMessages(messages);
        var bobs = new CallMessagesSeeker(new CallMessagesSearchOptions { FromUsersIds = ["bob"] }).FilterMessages(messages);
        var longOnes = new CallMessagesSeeker(new CallMessagesSearchOptions { MinCallDuration = 300 }).FilterMessages(messages);

        // Assert
        all.Select(found => (found.Message.MessageId, found.Message.FromId, found.Message.Call.Type, found.Message.Call.Duration))
            .Should().Equal(("1", "ann", CallType.GroupCall, 600), ("3", "ann", CallType.GroupCall, 0));
        bobs.Should().BeEmpty("the call is of whoever started it, as on the Calls tab");
        longOnes.Should().ContainSingle().Which.Message.MessageId.Should().Be("1");
        messages[0].Call.Type.Should().Be(CallType.GroupCallStart, "the analysis keeps its message as it was");
    }

    private static Message GroupCall(string id, string from, int minute, CallType type, int seconds = 0) => new()
    {
        MessageId = id,
        FromId = from,
        Date = new DateTime(2024, 5, 1, 20, 0, 0).AddMinutes(minute),
        Call = new Call { Type = type, Duration = seconds },
    };

    [Fact]
    public void FilterMessages_TextOnlyMessage_IsExcluded()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "text",
                FromId = "1",
                Date = DateTime.UtcNow,
                Text = "hello",
            },
            CreateCallMessage("call", CallType.AudioCall, 60),
        };
        var seeker = new CallMessagesSeeker(new CallMessagesSearchOptions());

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("call");
    }
}
