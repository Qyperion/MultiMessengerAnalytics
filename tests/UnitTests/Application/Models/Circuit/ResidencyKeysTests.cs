using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class ResidencyKeysTests
{
    [Fact]
    public void ResidencyKey_ForDialogAndGroup_IsTheRawId()
    {
        // Deliberately the raw id, so the pre-channel residency key space stays byte-identical.

        // Arrange & Act
        var dialog = ConversationDescriptor.FromDialog(WorkflowTestFactory.Dialog("42"));
        var group = ConversationDescriptor.FromChat(WorkflowTestFactory.Chat("42"));

        // Assert
        dialog.ResidencyKey.Should().Be((DialogId)"42");
        group.ResidencyKey.Should().Be((DialogId)"42");
    }

    [Fact]
    public void ResidencyKey_ForChannel_NeverCollidesWithAnEqualRawIdGroup()
    {
        // Telegram chat and channel ids are separate namespaces, so an equal raw id is legal.

        // Arrange & Act
        var group = ConversationDescriptor.FromChat(WorkflowTestFactory.Chat("42"));
        var channel = ConversationDescriptor.FromChannel(WorkflowTestFactory.Channel("42"));

        // Assert
        channel.ResidencyKey.Should().NotBe(group.ResidencyKey);
        channel.ResidencyKey.Should().Be(ResidencyKeys.ForChannel("42"));
    }

    [Fact]
    public void Residency_EqualRawIdGroupAndChannel_KeepIndependentLoads()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var group = ConversationDescriptor.FromChat(WorkflowTestFactory.Chat("42"));
        var channel = ConversationDescriptor.FromChannel(WorkflowTestFactory.Channel("42"));
        appState.Residency.MarkMessagesAssembled(group.ResidencyKey);

        // Act
        appState.Residency.MarkMessagesAssembled(channel.ResidencyKey);
        appState.Residency.ClearDialogLoadState(group.ResidencyKey);

        // Assert
        appState.Residency.HasAssembledMessages(group.ResidencyKey).Should().BeFalse();
        appState.Residency.HasAssembledMessages(channel.ResidencyKey).Should().BeTrue();
    }
}
