using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class DialogResidencyScratchTests
{
    [Fact]
    public void TryClaimMessageChunks_WhileAnotherLoadHoldsTheScratch_KeepsTheHoldersList()
    {
        // Arrange
        var appState = new ScopedAppState();
        DialogId dialogId = "dialog-a";
        var firstClaim = appState.Residency.TryClaimMessageChunks(dialogId);
        appState.Residency.AppendMessageChunk(dialogId, new MessageChunk([]));
        var holdersList = appState.Residency.GetMessageChunks(dialogId);

        // Act
        var secondClaim = appState.Residency.TryClaimMessageChunks(dialogId);

        // Assert
        firstClaim.Should().BeTrue();
        secondClaim.Should().BeFalse();
        appState.Residency.GetMessageChunks(dialogId).Should().BeSameAs(holdersList).And.HaveCount(1);
    }

    [Fact]
    public void ReleaseChunks_FreesTheChunksAndTheirCounts_OfThatDialogAlone()
    {
        // Arrange
        var appState = new ScopedAppState();
        foreach (var dialogId in (DialogId[])["loaded", "other"])
        {
            appState.Residency.TryClaimMessageChunks(dialogId);
            appState.Residency.AppendMessageChunk(dialogId, new MessageChunk([]));
            appState.Residency.SetExpectedChunks(dialogId, 5, 2);
            appState.Residency.MarkMessagesAssembled(dialogId);
        }

        // Act
        appState.Residency.ReleaseChunks("loaded");

        // Assert
        appState.Residency.HasMessageChunks("loaded").Should().BeFalse();
        appState.Residency.GetExpectedChunkCount("loaded").Should().Be(0);
        appState.Residency.GetExpectedNetworkChunkCount("loaded").Should().Be(0);
        appState.Residency.HasAssembledMessages("loaded").Should().BeTrue("the page keeps its full bar until the statistics come");
        appState.Residency.HasMessageChunks("other").Should().BeTrue();
        appState.Residency.GetExpectedChunkCount("other").Should().Be(5);
    }

    [Fact]
    public void ClearDialogLoadState_LeavesAnInFlightLoadsScratch()
    {
        // Arrange
        var appState = new ScopedAppState();
        DialogId dialogId = "dialog-a";
        appState.Residency.TryClaimMessageChunks(dialogId);
        appState.Residency.AppendMessageChunk(dialogId, new MessageChunk([]));
        appState.Residency.SetExpectedChunks(dialogId, 3, 3);
        WorkflowTestFactory.RegisterLoadedDialog(appState, dialogId, new LoadedCursor(150, "150"));
        var holdersList = appState.Residency.GetMessageChunks(dialogId);

        // Act
        appState.Residency.ClearDialogLoadState(dialogId);

        // Assert
        appState.Residency.HasAssembledMessages(dialogId).Should().BeFalse();
        appState.Residency.GetLoadedCursor(dialogId).Should().BeNull();
        appState.Residency.IsLoadStarted(dialogId).Should().BeFalse();
        appState.Residency.GetMessageChunks(dialogId).Should().BeSameAs(holdersList).And.HaveCount(1);
        appState.Residency.GetExpectedChunkCount(dialogId).Should().Be(3);
        appState.Residency.GetExpectedNetworkChunkCount(dialogId).Should().Be(3);
    }
}
