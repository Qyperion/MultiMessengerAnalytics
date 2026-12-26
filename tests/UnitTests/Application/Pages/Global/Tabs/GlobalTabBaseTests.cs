using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalTabBaseTests
{
    [Fact]
    public void NonHumanChatKeys_OfTheSameList_AreBuiltOnce()
    {
        // Arrange
        var tab = ProbeTab.Over([Dialog("42", isBot: true), Dialog("7")]);

        // Act
        var first = tab.Keys;
        var second = tab.Keys;

        // Assert
        first.Should().BeSameAs(second);
        first.Should().BeEquivalentTo([GlobalPresentationContext.ChatKey(DialogKind.Private, "42")]);
    }

    [Fact]
    public void NonHumanChatKeys_FollowARefreshedList()
    {
        // Arrange
        var tab = ProbeTab.Over([Dialog("7")]);
        var beforeRefresh = tab.Keys;

        // Act
        tab.ReplaceList([Dialog("7"), Dialog("42", isBot: true)]);

        // Assert
        beforeRefresh.Should().BeEmpty();
        tab.Keys.Should().BeEquivalentTo([GlobalPresentationContext.ChatKey(DialogKind.Private, "42")]);
    }

    [Fact]
    public void NonHumanChatKeys_OutsideACircuit_AreEmpty()
    {
        // Act & Assert
        new ProbeTab().Keys.Should().BeEmpty();
    }

    [Theory]
    [InlineData(DialogKind.Group, GlobalScopeNames.All, true)]
    [InlineData(DialogKind.Group, GlobalScopeNames.Me, false)]
    [InlineData(DialogKind.Private, GlobalScopeNames.All, false)]
    public void StartsHidden_IsAllInTheGroupsScopeAlone(DialogKind scope, string series, bool hidden)
    {
        // Act & Assert
        new ProbeTab(scope).IsHiddenAtFirst(series).Should().Be(hidden);
    }

    private static DtoDialog Dialog(string id, bool isBot = false) =>
        new() { Id = id, Recipient = new DtoUser { Id = id, IsBot = isBot } };

    private sealed class ProbeTab : GlobalTabBase
    {
        public ProbeTab() => AppState = new ScopedAppState();

        public ProbeTab(DialogKind scope) : this() => Scope = scope;

        public static ProbeTab Over(DtoDialog[] dialogs) =>
            new() { AppState = new ScopedAppState { Dialogs = dialogs, User = new DtoUser { Id = TestPeople.OwnerId } } };

        public IReadOnlySet<string> Keys => NonHumanChatKeys;

        public bool IsHiddenAtFirst(string series) => StartsHidden(series);

        public void ReplaceList(DtoDialog[] dialogs) => AppState.Dialogs = dialogs;
    }
}
