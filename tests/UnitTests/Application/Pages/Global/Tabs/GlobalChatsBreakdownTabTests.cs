using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global.SharedGroupPeopleTests;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalChatsBreakdownTabTests
{
    [Fact]
    public void GroupPeople_TakeThePrivateChats_OnceTheChatListArrives()
    {
        // Arrange — the tab first renders before the circuit has the chat list.
        var tab = new ProbeChatsTab(Summaries.Result(Group("g1", ("x", 5)), Group("g2", ("x", 3))));
        var beforeList = tab.People;

        // Act
        tab.ReplaceList([new DtoDialog { Id = "x", Recipient = new DtoUser { Id = "x", FirstName = "Xavier" } }]);
        var afterList = tab.People;

        // Assert
        beforeList.People.Should().ContainSingle().Which.PrivateChatId.Should().BeNull();
        afterList.People.Should().ContainSingle().Which.Should().Match<SharedPersonRow>(row => row.PrivateChatId == "x" && row.Name == "Xavier");
        tab.People.Should().BeSameAs(afterList, "the same list builds the card once");
    }

    [Fact]
    public void AChatUnderTheRankingFloor_IsLeftOutOfTheBalanceRanking_ButNotOfTheCounts()
    {
        // Arrange
        var tab = new ProbeChatsTab(new GlobalAnalysisResult(
            [Summaries.Chat("tiny", 2) with { BalanceScore = 1 }, Summaries.Chat("real", 400) with { BalanceScore = 0.8 }],
            new GlobalStatisticsOptions { MinMessagesPerChat = 10 }));

        // Act & Assert
        tab.RankedBy("balance").Should().Equal(GlobalPresentationContext.ChatKey(DialogKind.Private, "real"));
        tab.RankedBy("messages").Should().Equal(
            GlobalPresentationContext.ChatKey(DialogKind.Private, "real"), GlobalPresentationContext.ChatKey(DialogKind.Private, "tiny"));
    }

    [Fact]
    public async Task RankPicker_NamesTheMetricOfTheChart_AfterASwitchToAScopeThatDoesNotOfferTheChosenOne()
    {
        // Arrange
        await using var host = new TabRenderHost(new ScopedAppState { User = new DtoUser { Id = "me" } });
        ScopeSwitch? page = null;
        Action<ScopeSwitch> keep = created => page = created;

        // Act & Assert
        await host.RenderAsync(typeof(ScopeSwitch), new Dictionary<string, object> { [nameof(ScopeSwitch.OnCreated)] = keep }, []);
        PickedMetric(await host.MarkupAsync()).Should().Be("Balance");

        await host.InvokeAsync(() => page!.Show(DialogKind.Group));
        PickedMetric(await host.MarkupAsync()).Should().Be("Messages", "groups have no balance, so the chart ranks them by messages");

        await host.InvokeAsync(() => page!.Show(DialogKind.Private));
        PickedMetric(await host.MarkupAsync()).Should().Be("Balance", "the choice waits for the scope that offers it");
    }

    [Fact]
    public async Task ARankedChat_LinksToItsPage()
    {
        // Arrange
        await using var host = new TabRenderHost(new ScopedAppState { User = new DtoUser { Id = "me" } });

        // Act
        var markup = await host.RenderAsync(
            typeof(TabRankedByBalance),
            new Dictionary<string, object> { [nameof(GlobalTabBase.Result)] = Summaries.Result(Summaries.Chat("77", 100) with { BalanceScore = 0.9 }) },
            []);

        // Assert
        markup.Should().Contain($"href=\"{AppRoutes.DialogStatistics("77")}\"");
    }

    private static string PickedMetric(string markup) =>
        markup.Split("ant-select-selection-item\" title=\"")[1].Split('"')[0];

    /// <summary>Hands one tab instance the scopes in turn, as the page does.</summary>
    private sealed class ScopeSwitch : ComponentBase
    {
        private static readonly Dictionary<DialogKind, GlobalAnalysisResult> Results = new()
        {
            [DialogKind.Private] = Summaries.Result(Summaries.Chat("p", 100) with { BalanceScore = 0.9 }),
            [DialogKind.Group] = Summaries.Result(Summaries.Chat("g", 100, DialogKind.Group)),
        };

        private DialogKind _scope = DialogKind.Private;

        [Parameter] public Action<ScopeSwitch>? OnCreated { get; set; }

        protected override void OnInitialized() => OnCreated?.Invoke(this);

        public void Show(DialogKind scope)
        {
            _scope = scope;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TabRankedByBalance>(0);
            builder.AddComponentParameter(1, nameof(TabRankedByBalance.Result), Results[_scope]);
            builder.AddComponentParameter(2, nameof(TabRankedByBalance.Scope), _scope);
            builder.CloseComponent();
        }
    }

    private sealed class TabRankedByBalance : GlobalChatsBreakdownTab
    {
        public TabRankedByBalance() => SelectedMetricKey = "balance";
    }

    private sealed class ProbeChatsTab : GlobalChatsBreakdownTabComponent
    {
        public ProbeChatsTab(GlobalAnalysisResult result)
        {
            Result = result;
            AppState = new ScopedAppState { User = new DtoUser { Id = "me" } };
        }

        public SharedGroupPeopleView People => GroupPeople;

        public IEnumerable<string?> RankedBy(string metricKey)
        {
            SelectedMetricKey = metricKey;
            return MetricBreakdown.NamedRows.Select(row => row.UserId);
        }

        public void ReplaceList(DtoDialog[] dialogs) => AppState.Dialogs = dialogs;
    }
}
