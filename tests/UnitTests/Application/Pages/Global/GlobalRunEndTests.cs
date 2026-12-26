using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalRunEndTests
{
    private const UserSettings KeepsMessages = UserSettings.EnableCaching | UserSettings.CacheMessages;

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "1 chat is kept on this computer — it now opens without downloading again.")]
    [InlineData(153, "153 chats are kept on this computer — each now opens without downloading again.")]
    public void KeptChatsLine_NamesTheKeptChats_AndSaysNothingOfNone(int keptChats, string? expected) =>
        GlobalRunViewComponent.KeptChatsLine(keptChats).Should().Be(expected);

    [Fact]
    public void KeptChats_AreTheRunsChatsTheCacheHoldsUnderTheirKind_LeavingOutAFailedOne()
    {
        // Arrange
        var run = FinishedRun(GlobalChatResult.Summarized, GlobalChatResult.Skipped, GlobalChatResult.Failed, GlobalChatResult.Summarized);
        var cached = new Dictionary<ConversationKind, IReadOnlySet<string>>
        {
            [ConversationKind.Private] = new HashSet<string> { "0", "1", "2", "elsewhere" },
            [ConversationKind.Group] = new HashSet<string> { "3" },
        };

        // Act
        var kept = GlobalRunViewComponent.KeptChatsOf(run.SnapshotChats(), cached);

        // Assert
        kept.Should().Be(2);
    }

    [Fact]
    public void KeptChatsLine_IsToldOnlyAfterAFinishedRun_OfASessionThatDownloadsAndKeepsMessages()
    {
        // Arrange
        var finished = FinishedRun(GlobalChatResult.Summarized);
        var stopped = FinishedRun(GlobalChatResult.Summarized);
        stopped.Finish(cancelled: true);
        var withFailure = FinishedRun(GlobalChatResult.Summarized, GlobalChatResult.Failed);
        var running = GlobalRuns.Of(10);

        // Act & Assert
        new RunView(finished, KeepsMessages).TellsKept.Should().BeTrue();
        new RunView(withFailure, KeepsMessages).TellsKept.Should().BeTrue();
        new RunView(stopped, KeepsMessages).TellsKept.Should().BeFalse();
        new RunView(running, KeepsMessages).TellsKept.Should().BeFalse();
        new RunView(finished, UserSettings.EnableCaching).TellsKept.Should().BeFalse();
        new RunView(finished, KeepsMessages, ProviderCapabilities.None).TellsKept.Should().BeFalse();
    }

    [Fact]
    public void RecentlyFinished_LinksAChat_AndAGroup_ToTheirStatistics_ThroughTheDialogsRoute()
    {
        // Arrange
        var chat = Chat(ConversationKind.Private, "100000001");
        var group = Chat(ConversationKind.Group, "20000002");

        // Act & Assert
        RunView.Route(chat).Should().Be(AppRoutes.DialogLoading("100000001"));
        RunView.Route(group).Should().Be(AppRoutes.DialogLoading("20000002"));
    }

    [Fact]
    public async Task TheFailedChats_AreNamedAsTheTilesNameThem_AndTriedAgainAlone()
    {
        // Arrange
        GlobalRunChat[] chats =
        [
            Chat(ConversationKind.Private, "1") with { Name = "Saved Messages" },
            Chat(ConversationKind.Private, "77") with { Name = "No name · 77" },
            Chat(ConversationKind.Group, "3") with { Name = "Team" },
        ];
        var run = new GlobalLoadingProgress(chats);
        run.CompleteChat(0, Outcome(chats[0], GlobalChatResult.Failed));
        run.CompleteChat(1, Outcome(chats[1], GlobalChatResult.Failed));
        run.CompleteChat(2, Outcome(chats[2], GlobalChatResult.Summarized));
        run.Finish(cancelled: false);
        var view = new RunView(run, KeepsMessages);

        // Act
        var retried = await view.RetryAsync();

        // Assert
        RunView.FailedNames(run).Should().Equal("Saved Messages", "No name · 77");
        retried.Should().Equal(chats[0].Selection, chats[1].Selection);

        static GlobalChatOutcome Outcome(GlobalRunChat chat, GlobalChatResult result) =>
            new() { Id = chat.Selection.Id, Name = "as the messenger titles it", Result = result };
    }

    [Fact]
    public void TheChatsThatEndedWithAReason_AreToldInTwoLists_ThoseRemovedApartFromThoseThatFailed()
    {
        // Arrange
        var run = FinishedRun(GlobalChatResult.Failed, GlobalChatResult.Removed, GlobalChatResult.Summarized, GlobalChatResult.Removed);
        var withoutRemoved = FinishedRun(GlobalChatResult.Summarized, GlobalChatResult.Failed);

        // Act & Assert
        RunView.Told(run).Should().Equal(("2 chats were removed from Global", 2), ("1 chat could not be summarized", 1));
        RunView.Told(withoutRemoved).Should().Equal(("1 chat could not be summarized", 1));
        RunView.Told(FinishedRun(GlobalChatResult.Removed)).Should().Equal(("1 chat was removed from Global", 1));
        RunView.Legend(run).Should().Contain("removed");
        RunView.Legend(withoutRemoved).Should().NotContain("removed");
    }

    [Fact]
    public void AChatOutOfTheLists_IsNotListed_SoItsNameLinksNowhere()
    {
        // Arrange
        var view = new RunView(FinishedRun(GlobalChatResult.Summarized), KeepsMessages);
        view.List(WorkflowTestFactory.Chat("3"));

        // Act & Assert
        view.Lists(Chat(ConversationKind.Group, "3")).Should().BeTrue();
        view.Lists(Chat(ConversationKind.Private, "3")).Should().BeFalse("a person and a group can share a number");
        view.Lists(Chat(ConversationKind.Group, "4")).Should().BeFalse();
    }

    [Fact]
    public void SessionEndedReason_IsToldOnceTheRunIsOver_OfASessionTheMessengerEnded()
    {
        // Arrange
        var stopped = FinishedRun(GlobalChatResult.Failed);
        var running = GlobalRuns.Of(10);

        // Act & Assert
        new RunView(stopped, KeepsMessages, sessionEnded: true).EndedReason
            .Should().Be("Telegram ended this session. Sign in again to go on.");
        new RunView(running, KeepsMessages, sessionEnded: true).EndedReason.Should().BeNull();
        new RunView(stopped, KeepsMessages).EndedReason.Should().BeNull();
    }

    private static GlobalRunChat Chat(ConversationKind kind, string id) => new()
    {
        Selection = new GlobalChatSelection { Kind = kind, Id = id },
        Name = id,
    };

    private static GlobalLoadingProgress FinishedRun(params GlobalChatResult[] results)
    {
        var run = GlobalRuns.Of([.. results.Select(_ => 10)]);
        for (var index = 0; index < results.Length; index++)
            run.CompleteChat(index, new GlobalChatOutcome { Id = $"{index}", Name = $"{index}", Result = results[index] });

        run.Finish(cancelled: false);
        return run;
    }

    private sealed class RunView : GlobalRunViewComponent
    {
        public RunView(
            GlobalLoadingProgress run, UserSettings settings, ProviderCapabilities capabilities = ProviderCapabilities.RemoteHistory,
            bool sessionEnded = false)
        {
            Run = run;
            AppState = new ScopedAppState { Settings = settings };
            AppState.Services.DataProvider = new FakeDataProvider { Capabilities = capabilities, MessengerName = "Telegram" };
            AppState.Services.SessionEnded = sessionEnded;
        }

        public bool TellsKept => TellsKeptChats;

        public string? EndedReason => SessionEndedReason;

        public static string Route(GlobalRunChat chat) => ChatRoute(chat);

        public static IEnumerable<(string Header, int Chats)> Told(GlobalLoadingProgress run) =>
            ToldChats(run.SnapshotChats()).Select(group => (group.Header, group.Chats.Count));

        public static IEnumerable<string> Legend(GlobalLoadingProgress run) => TileLegend(run.SnapshotChats()).Select(entry => entry.Label);

        public void List(DtoChat chat) => AppState.Chats = [chat];

        public bool Lists(GlobalRunChat chat) => IsListed(chat);

        public static IEnumerable<string> FailedNames(GlobalLoadingProgress run) => FailedOf(run.SnapshotChats()).Select(status => status.Chat.Name);

        public async Task<IReadOnlyList<GlobalChatSelection>> RetryAsync()
        {
            IReadOnlyList<GlobalChatSelection> started = [];
            OnStartRun = EventCallback.Factory.Create<IReadOnlyList<GlobalChatSelection>>(new object(), selections => started = selections);
            await RetryFailedAsync();
            return started;
        }
    }
}
