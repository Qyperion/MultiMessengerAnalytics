using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Middlewares;

public class WorkflowParameterSummarizerTests
{
    [Fact]
    public void Summarize_NullOrUnknownData_ReturnsNull()
    {
        // Act & Assert
        WorkflowParameterSummarizer.Summarize(null!).Should().BeNull();
        WorkflowParameterSummarizer.Summarize("not a state").Should().BeNull();
    }

    [Fact]
    public void Summarize_MasksSessionId()
    {
        // Arrange
        var state = new ScopedAppState { SessionId = "abcdef1234567890" };

        // Act
        var summary = WorkflowParameterSummarizer.Summarize(state);

        // Assert
        summary.Should().Contain("session=");
        summary.Should().NotContain("abcdef1234567890");
        summary.Should().Contain("7890");
    }

    [Fact]
    public void Summarize_ListWorkflow_CountsTheDialogs_WithoutNamingAChat()
    {
        // Arrange
        var state = new ScopedAppState
        {
            Dialogs = [new DtoDialog { Id = "dlg-1", Recipient = new DtoUser { FirstName = "Pat" }, MessagesCount = 1499 }],
        };

        // Act
        var summary = WorkflowParameterSummarizer.Summarize(state);

        // Assert
        summary.Should().Be("dialogs=1");
    }

    [Fact]
    public void Summarize_DialogLoading_NamesItsChatAndMessages()
    {
        // Arrange
        var dialog = new DtoDialog { Id = "dlg-1", Recipient = new DtoUser { FirstName = "Pat" }, MessagesCount = 1499 };
        var state = new ScopedAppState { Dialogs = [dialog] };
        var run = new DialogLoadingRun { AppState = state, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        var summary = WorkflowParameterSummarizer.Summarize(run);

        // Assert
        summary.Should().Be("dialog=Pat (dlg-1), dialogs=1, messages=1499");
    }

    [Fact]
    public void Summarize_GlobalLoading_CountsTheChatsOfTheRun_NotTheListed()
    {
        // Arrange
        var state = new ScopedAppState { Dialogs = [new DtoDialog { Id = "dlg-1" }] };

        // Act
        var summary = WorkflowParameterSummarizer.Summarize(new GlobalLoadingRun { AppState = state, RecomputeOnly = true });

        // Assert
        summary.Should().Be("chats=0, recompute-only");
    }
}
