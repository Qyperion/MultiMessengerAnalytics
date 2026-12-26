using AntDesign;
using AntDesign.TableModels;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dashboards;

public class DialogsDashboardComponentTests
{
    [Fact]
    public void FilteredDialogs_WithEmptySearch_ReturnsDialogsForSelectedBotMode()
    {
        // Arrange
        var component = CreateComponent(
            isBots: false,
            CreateDialog("user-dialog", isBot: false, firstName: "Ada"),
            CreateDialog("bot-dialog", isBot: true, firstName: "Bot"));

        // Act
        var rows = component.GetFilteredDialogs().ToList();

        // Assert
        rows.Should().ContainSingle()
            .Which.ConversationId.Should().Be("user-dialog");
    }

    [Theory]
    [InlineData("ada")]
    [InlineData("  LOVELACE  ")]
    [InlineData("countess")]
    [InlineData("@countess")]
    [InlineData(" @Count")]
    [InlineData("+123")]
    [InlineData("dialog-1")]
    public void FilteredDialogs_WithSearchText_MatchesCaseInsensitiveTrimmedColumns(string searchText)
    {
        // Arrange
        var component = CreateComponent(
            isBots: false,
            CreateDialog("dialog-1", isBot: false, firstName: "Ada", lastName: "Lovelace", userName: "countess", phone: "+123"),
            CreateDialog("dialog-2", isBot: false, firstName: "Grace", lastName: "Hopper", userName: "admiral", phone: "+456"));
        component.SetSearchText(searchText);

        // Act
        var rows = component.GetFilteredDialogs().ToList();

        // Assert
        rows.Should().ContainSingle()
            .Which.ConversationId.Should().Be("dialog-1");
    }

    [Fact]
    public void FilteredDialogs_WithNoSearchMatch_ReturnsEmptyCollection()
    {
        // Arrange
        var component = CreateComponent(
            isBots: false,
            CreateDialog("dialog-1", isBot: false, firstName: "Ada", lastName: "Lovelace", userName: "ada", phone: "+123"));
        component.SetSearchText("missing");

        // Act
        var rows = component.GetFilteredDialogs();

        // Assert
        rows.Should().BeEmpty();
    }

    [Fact]
    public void PageNumber_LeftOnPrivateChats_DoesNotCarryIntoBots()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 14);
        CreateComponent(appState, isBots: false).ChangePage(3);

        // Act
        var bots = CreateComponent(appState, isBots: true);

        // Assert
        bots.GetPageNumber().Should().Be(1);
        bots.GetCurrentPageDialogs().Should().HaveCount(10);
    }

    [Fact]
    public void PageNumber_WhenTheSameListIsOpenedAgain_IsRestored()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 14);
        CreateComponent(appState, isBots: false).ChangePage(3);

        // Act
        var reopened = CreateComponent(appState, isBots: false);

        // Assert
        reopened.GetPageNumber().Should().Be(3);
        reopened.GetCurrentPageDialogs().Select(row => row.ConversationId).Should().Equal(
            Enumerable.Range(21, 10).Select(i => $"user-{i}"));
    }

    [Fact]
    public void PageNumber_RememberedPastTheLastPage_IsClampedToTheLastPage()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 14);
        appState.ListView(ConversationLists.Bots).Page = 3;

        // Act
        var bots = CreateComponent(appState, isBots: true);

        // Assert
        bots.GetPageNumber().Should().Be(2);
        bots.GetCurrentPageDialogs().Should().HaveCount(4);
    }

    [Fact]
    public void Search_FromALaterPage_ShowsItsMatches()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 14);
        var bots = CreateComponent(appState, isBots: true);
        bots.ChangePage(2);

        // Act
        bots.Search("bot-7");

        // Assert
        bots.GetCurrentPageDialogs().Should().ContainSingle()
            .Which.ConversationId.Should().Be("bot-7");
    }

    [Fact]
    public void Search_RepeatingTheAppliedText_KeepsThePage()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 0);
        var privateChats = CreateComponent(appState, isBots: false);
        privateChats.Search("user");
        privateChats.ChangePage(2);

        // Act
        privateChats.Search("user");

        // Assert
        privateChats.GetPageNumber().Should().Be(2);
    }

    [Fact]
    public void Search_WithNewText_ReturnsToTheFirstPage()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 0);
        var privateChats = CreateComponent(appState, isBots: false);
        privateChats.Search("user");
        privateChats.ChangePage(2);

        // Act
        privateChats.Search("user-");

        // Assert
        privateChats.GetPageNumber().Should().Be(1);
    }

    [Theory]
    [InlineData("ann_handle")]
    [InlineData("380501112233")]
    public void FromASourceWithoutContacts_TheColumnsAreGone_AndTheirValuesFindNobody(string search)
    {
        // Arrange
        var appState = ProviderAppState.Telling(ProviderSets.AllData & ~ProviderData.PeopleContacts);
        appState.Dialogs = [CreateDialog("user-1", isBot: false, firstName: "Ann", userName: "ann_handle", phone: "380501112233")];
        var component = CreateComponent(appState, isBots: false);

        // Act
        component.SetSearchText(search);

        // Assert
        component.Contacts.Should().BeFalse();
        component.GetFilteredDialogs().Should().BeEmpty();
    }

    [Fact]
    public void FromASourceOfContacts_AUsernameFindsItsChat()
    {
        // Arrange
        var appState = ProviderAppState.Telling(ProviderSets.AllData);
        appState.Dialogs = [CreateDialog("user-1", isBot: false, firstName: "Ann", userName: "ann_handle")];
        var component = CreateComponent(appState, isBots: false);

        // Act
        component.SetSearchText("ann_handle");

        // Assert
        component.Contacts.Should().BeTrue();
        component.GetFilteredDialogs().Should().ContainSingle();
    }

    [Fact]
    public void ReturningToTheList_ShowsTheSameSearchOrderAndPage()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 0);
        var left = CreateComponent(appState, isBots: false);
        left.Search("user");
        left.Sort(ByMessages(SortDirection.Descending));
        left.ChangePage(2);

        // Act
        var returned = CreateComponent(appState, isBots: false);

        // Assert
        returned.GetSearchText().Should().Be("user");
        returned.GetPageNumber().Should().Be(2);
        returned.SortOf("MessagesCount").Should().Be(SortDirection.Descending);
        returned.GetCurrentPageDialogs().Select(row => row.ConversationId).Should().Equal(
            Enumerable.Range(11, 10).Reverse().Select(i => $"user-{i}"));
    }

    [Fact]
    public void ASearchInPrivateChats_StaysOutOfBots()
    {
        // Arrange
        var appState = CreateAppState(privateChatsCount: 30, botsCount: 14);
        var privateChats = CreateComponent(appState, isBots: false);
        privateChats.Search("user-1");
        privateChats.Sort(ByMessages(SortDirection.Ascending));

        // Act
        var bots = CreateComponent(appState, isBots: true);

        // Assert
        bots.GetSearchText().Should().BeNull();
        bots.SortOf("MessagesCount").Should().BeNull();
        bots.GetCurrentPageDialogs().Should().HaveCount(10);
    }

    [Fact]
    public void AKeptSortByAColumnTheSourceDoesNotFill_LeavesTheRowsInListOrder()
    {
        // Arrange
        var appState = ProviderAppState.Telling(ProviderSets.AllData & ~ProviderData.PeopleContacts);
        appState.Dialogs =
        [
            CreateDialog("user-1", isBot: false, firstName: "Ann", userName: "zed"),
            CreateDialog("user-2", isBot: false, firstName: "Bob", userName: "amy"),
        ];
        CreateComponent(appState, isBots: false).Sort(QueryBy<string>("UserName", SortDirection.Ascending));

        // Act
        var returned = CreateComponent(appState, isBots: false);

        // Assert
        returned.SortOf("UserName").Should().BeNull();
        returned.GetCurrentPageDialogs().Select(row => row.ConversationId).Should().Equal("user-1", "user-2");
    }

    [Fact]
    public async Task AChatWithoutACount_IsCalculating_WhileTheListIsScouted()
    {
        // Act
        var html = await RenderAsync(isScouting: true);

        // Assert
        html.Should().Contain("Calculating…").And.Contain("ant-skeleton");
    }

    [Fact]
    public async Task AChatWhoseCountNeverCame_SaysSo_OnceTheScoutIsDone()
    {
        // Act
        var html = await RenderAsync(isScouting: false);

        // Assert
        html.Should().Contain($"<span class=\"calculating-text\">{Placeholder.Missing}</span>")
            .And.NotContain("Calculating…").And.NotContain("ant-skeleton");
    }

    private static async Task<string> RenderAsync(bool isScouting)
    {
        var appState = ProviderAppState.With(ProviderCapabilities.Photos);
        appState.Dialogs = [CreateDialog("user-1", isBot: false, firstName: "Ada")];
        appState.IsConversationListLoaded = true;
        appState.IsScouting = isScouting;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAntDesign();
        services.AddSingleton<IJSRuntime, BrowserlessJsRuntime>();
        services.AddSingleton<IJSInvoker, RecordingJsInvoker>();
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        services.AddSingleton<IWorkflowOrchestrator, RecordingOrchestrator>();
        services.AddSingleton(appState);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<DialogsDashboard>()).ToHtmlString()));
    }

    private static QueryModel<DialogTableRowViewModel> ByMessages(SortDirection direction) =>
        QueryBy<int?>(nameof(DialogTableRowViewModel.MessagesCount), direction);

    private static QueryModel<DialogTableRowViewModel> QueryBy<TField>(string field, SortDirection direction) =>
        new(1, 10, 0, [new SortModel<TField>(columnIndex: 0, priority: 0, field, direction)], []);

    private static ScopedAppState CreateAppState(int privateChatsCount, int botsCount) => new()
    {
        Dialogs =
        [
            .. Enumerable.Range(1, privateChatsCount).Select(i => CreateDialog($"user-{i}", isBot: false, firstName: $"User {i}", messagesCount: i)),
            .. Enumerable.Range(1, botsCount).Select(i => CreateDialog($"bot-{i}", isBot: true, firstName: $"Bot {i}")),
        ],
    };

    private static TestDialogsDashboardComponent CreateComponent(bool isBots, params DtoDialog[] dialogs) =>
        CreateComponent(new ScopedAppState { Dialogs = dialogs }, isBots);

    private static TestDialogsDashboardComponent CreateComponent(ScopedAppState appState, bool isBots)
    {
        var component = new TestDialogsDashboardComponent();
        component.SetAppState(appState);
        component.SetIsBots(isBots);
        return component;
    }

    private static DtoDialog CreateDialog(
        string id,
        bool isBot,
        string firstName,
        string? lastName = null,
        string? userName = null,
        string? phone = null,
        int? messagesCount = null) =>
        new()
        {
            Id = id,
            MessagesCount = messagesCount,
            Recipient = new DtoUser
            {
                IsBot = isBot,
                FirstName = firstName,
                LastName = lastName ?? string.Empty,
                UserName = userName,
                Phone = phone ?? string.Empty,
            },
        };

    private sealed class TestDialogsDashboardComponent : DialogsDashboardComponent
    {
        public bool Contacts => ShowsContacts;

        public void SetAppState(ScopedAppState appState)
        {
            AppState = appState;
        }

        public void SetIsBots(bool isBots)
        {
            IsBots = isBots;
        }

        public void SetSearchText(string searchText)
        {
            SearchText = searchText;
        }

        public IEnumerable<DialogTableRowViewModel> GetFilteredDialogs() => FilteredRows;

        public IEnumerable<DialogTableRowViewModel> GetCurrentPageDialogs() => CurrentPageRows();

        public int GetPageNumber() => PageNumber;

        public void ChangePage(int page) => HandlePageChange(new PaginationEventArgs(page, PageSize));

        public void Search(string value) => OnChangeSearch(value);

        public void Sort(QueryModel<DialogTableRowViewModel> query) => OnSortOrderChange(query);

        public string? GetSearchText() => SearchText;

        public SortDirection? SortOf(string field) => RememberedSortOf(field);
    }
}
