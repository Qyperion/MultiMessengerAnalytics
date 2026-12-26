using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class DialogResidencyEvictionTests
{
    [Fact]
    public void RegisterLoadedDialogAndEvict_KeepsTwoMostRecent_EvictsOlder()
    {
        // Arrange
        var appState = new ScopedAppState();
        SeedLoadedDialog(appState, "a");
        SeedLoadedDialog(appState, "b");
        SeedLoadedDialog(appState, "c");

        appState.Residency.RegisterLoadedDialogAndEvict("a", new LoadedCursor(150, "150"));
        appState.Residency.RegisterLoadedDialogAndEvict("b", new LoadedCursor(40, "40"));

        // Act
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);

        // Assert
        AssertEvicted(appState, "a");
        AssertResident(appState, "b");
        AssertResident(appState, "c");
        appState.Residency.GetLoadedCursor("a").Should().BeNull();
        appState.Residency.GetLoadedCursor("b").Should().Be(new LoadedCursor(40, "40"));
    }

    [Fact]
    public void RegisterLoadedDialogAndEvict_ReloadingResidentDialog_RefreshesRecency()
    {
        // Arrange
        var appState = new ScopedAppState();
        SeedLoadedDialog(appState, "a");
        SeedLoadedDialog(appState, "b");

        appState.Residency.RegisterLoadedDialogAndEvict("a", default);
        appState.Residency.RegisterLoadedDialogAndEvict("b", default);
        appState.Residency.RegisterLoadedDialogAndEvict("a", default);

        SeedLoadedDialog(appState, "c");

        // Act
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);

        // Assert
        AssertEvicted(appState, "b");
        AssertResident(appState, "a");
        AssertResident(appState, "c");
    }

    [Fact]
    public void RegisterLoadedDialogAndEvict_LeavesALoadInFlight_ThoughTheChatWasLoadedBefore()
    {
        // Arrange
        var appState = new ScopedAppState();
        foreach (var dialogId in (DialogId[])["a", "b", "c"])
            SeedLoadedDialog(appState, dialogId);
        appState.Residency.RegisterLoadedDialogAndEvict("a", default);
        appState.Residency.RegisterLoadedDialogAndEvict("b", default);
        appState.Residency.ClearDialogLoadState("a");
        appState.Residency.MarkLoadStarted("a");
        appState.Residency.MarkMessagesAssembled("a");

        // Act
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);

        // Assert
        appState.Residency.IsLoadStarted("a").Should().BeTrue();
        appState.Residency.HasAssembledMessages("a").Should().BeTrue();
        AssertResident(appState, "b");
        AssertResident(appState, "c");
    }

    [Fact]
    public void RegisterLoadedDialogAndEvict_OfALoadThatEndedWithoutAResult_ForgetsIt_AndEvictsNothing()
    {
        // Arrange
        var appState = new ScopedAppState();
        foreach (var dialogId in (DialogId[])["a", "b"])
        {
            SeedLoadedDialog(appState, dialogId);
            appState.Residency.RegisterLoadedDialogAndEvict(dialogId, default);
        }

        appState.Residency.MarkLoadStarted("c");
        appState.Residency.MarkMessagesAssembled("c");

        // Act
        appState.Residency.RegisterLoadedDialogAndEvict("c", new LoadedCursor(150, "150"));

        // Assert
        appState.Residency.IsLoadStarted("c").Should().BeFalse();
        appState.Residency.HasAssembledMessages("c").Should().BeFalse();
        appState.Residency.GetLoadedCursor("c").Should().BeNull();
        AssertResident(appState, "a");
        AssertResident(appState, "b");
    }

    [Fact]
    public void ClearCalculatedStatistics_LeavesNothingOfALoadedDialog()
    {
        // Arrange
        var appState = new ScopedAppState();
        SeedLoadedDialog(appState, "a");
        appState.Residency.RegisterLoadedDialogAndEvict("a", new LoadedCursor(150, "150"));

        // Act
        appState.Residency.ClearCalculatedStatistics();

        // Assert
        AssertEvicted(appState, "a");
        appState.Residency.GetLoadedCursor("a").Should().BeNull();
    }

    [Fact]
    public void RegisterLoadedDialogAndEvict_PassesOverTheOpenDialog()
    {
        // Arrange
        var appState = new ScopedAppState();
        SeedLoadedDialog(appState, "a");
        SeedLoadedDialog(appState, "b");
        SeedLoadedDialog(appState, "c");
        appState.Residency.RegisterLoadedDialogAndEvict("a", default);
        appState.Residency.KeepOpen(Page, "a");
        appState.Residency.RegisterLoadedDialogAndEvict("b", default);

        // Act
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);

        // Assert
        AssertResident(appState, "a");
        AssertEvicted(appState, "b");
        AssertResident(appState, "c");
    }

    [Fact]
    public void ReleaseOpen_OfThePageBefore_LeavesTheHoldOfTheOneAfterIt()
    {
        // Arrange
        var appState = new ScopedAppState();
        foreach (var dialogId in (DialogId[])["a", "b", "c", "d"])
            SeedLoadedDialog(appState, dialogId);
        appState.Residency.RegisterLoadedDialogAndEvict("a", default);
        appState.Residency.RegisterLoadedDialogAndEvict("b", default);
        appState.Residency.KeepOpen(Page, "a");

        // Act
        appState.Residency.KeepOpen(NextPage, "b");
        appState.Residency.ReleaseOpen(Page);
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);
        appState.Residency.RegisterLoadedDialogAndEvict("d", default);

        // Assert
        AssertEvicted(appState, "a");
        AssertResident(appState, "b");
        AssertEvicted(appState, "c");
    }

    [Fact]
    public void ReleaseOpen_OfThePageBefore_LeavesTheHoldOfTheOneAfterIt_OnTheSameDialogToo()
    {
        // Arrange
        var appState = new ScopedAppState();
        foreach (var dialogId in (DialogId[])["a", "b", "c"])
            SeedLoadedDialog(appState, dialogId);
        appState.Residency.RegisterLoadedDialogAndEvict("a", default);
        appState.Residency.KeepOpen(Page, "a");

        // Act
        appState.Residency.KeepOpen(NextPage, "a");
        appState.Residency.ReleaseOpen(Page);
        appState.Residency.RegisterLoadedDialogAndEvict("b", default);
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);

        // Assert
        AssertResident(appState, "a");
        AssertEvicted(appState, "b");
    }

    [Fact]
    public void RegisterLoadedDialogAndEvict_OnceTheOpenDialogIsClosed_EvictsItInItsTurn()
    {
        // Arrange
        var appState = new ScopedAppState();
        foreach (var dialogId in (DialogId[])["a", "b", "c"])
            SeedLoadedDialog(appState, dialogId);
        appState.Residency.RegisterLoadedDialogAndEvict("a", default);
        appState.Residency.RegisterLoadedDialogAndEvict("b", default);
        appState.Residency.KeepOpen(Page, "a");

        // Act
        appState.Residency.ReleaseOpen(Page);
        appState.Residency.RegisterLoadedDialogAndEvict("c", default);

        // Assert
        AssertEvicted(appState, "a");
        AssertResident(appState, "b");
    }

    private static readonly object Page = new();

    private static readonly object NextPage = new();

    private static void SeedLoadedDialog(ScopedAppState appState, DialogId dialogId)
    {
        appState.Residency.MarkLoadStarted(dialogId);
        appState.Residency.MarkMessagesAssembled(dialogId);
        appState.Residency.PublishStatistics(dialogId, BuildStatistics(dialogId), new DtoChatRoster());
    }

    private static void AssertResident(ScopedAppState appState, DialogId dialogId)
    {
        appState.Residency.HasAssembledMessages(dialogId).Should().BeTrue();
        appState.Residency.HasStatistics(dialogId).Should().BeTrue();
        appState.Residency.IsLoadStarted(dialogId).Should().BeTrue();
        appState.Residency.GetChatRoster(dialogId).Should().NotBeNull();
    }

    private static void AssertEvicted(ScopedAppState appState, DialogId dialogId)
    {
        appState.Residency.HasAssembledMessages(dialogId).Should().BeFalse();
        appState.Residency.HasStatistics(dialogId).Should().BeFalse();
        appState.Residency.IsLoadStarted(dialogId).Should().BeFalse();
        appState.Residency.GetChatRoster(dialogId).Should().BeNull();
    }

    private static DialogAnalysisResult BuildStatistics(DialogId dialogId)
    {
        var users = MessagesBuilder.Authors();
        return Analyses.PrivateChat(dialogId, dialogId, MessagesBuilder.GenerateDialog(2).Build(), users);
    }
}
