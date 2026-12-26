using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Messages;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Messages;

public class ConversationPanelTests
{
    private static readonly ConversationTarget Target = new("m1", "First message");

    [Fact]
    public void CloseOnScopeChange_KeepsThePanelOpen_WhileTheAnalysisStaysTheSame()
    {
        // Arrange
        var analysis = new object();
        var panel = new ConversationPanel();
        panel.CloseOnScopeChange(analysis);
        panel.Show(Target);

        // Act
        panel.CloseOnScopeChange(analysis);

        // Assert
        panel.Target.Should().BeSameAs(Target);
    }

    [Fact]
    public void CloseOnScopeChange_ClosesThePanel_OnAnotherAnalysis()
    {
        // Arrange
        var panel = new ConversationPanel();
        panel.CloseOnScopeChange(new object());
        panel.Show(Target);

        // Act
        panel.CloseOnScopeChange(new object());

        // Assert
        panel.Target.Should().BeNull();
    }

    [Fact]
    public void CloseIfOpen_ReportsWhetherThereWasAnythingToClose()
    {
        // Arrange
        var panel = new ConversationPanel();
        panel.Show(Target);

        // Act
        bool closedOpen = panel.CloseIfOpen();
        bool closedClosed = panel.CloseIfOpen();

        // Assert
        closedOpen.Should().BeTrue();
        closedClosed.Should().BeFalse();
        panel.Target.Should().BeNull();
    }
}
