using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dashboards;

public class GroupsDashboardComponentTests
{
    [Fact]
    public void FilteredGroups_WithEmptySearch_ReturnsAllGroups()
    {
        // Arrange
        var component = CreateComponent(
            CreateChat("group-1", title: "Family"),
            CreateChat("group-2", title: "Work"));

        // Act
        var rows = component.GetFilteredGroups().ToList();

        // Assert
        rows.Should().HaveCount(2);
        rows.Select(r => r.ConversationId).Should().BeEquivalentTo(["group-1", "group-2"]);
    }

    [Theory]
    [InlineData("family")]
    [InlineData("  FAMILY  ")]
    [InlineData("group-1")]
    public void FilteredGroups_WithSearchText_MatchesCaseInsensitiveTrimmedTitleOrId(string searchText)
    {
        // Arrange
        var component = CreateComponent(
            CreateChat("group-1", title: "Family"),
            CreateChat("group-2", title: "Work"));
        component.SetSearchText(searchText);

        // Act
        var rows = component.GetFilteredGroups().ToList();

        // Assert
        rows.Should().ContainSingle()
            .Which.ConversationId.Should().Be("group-1");
    }

    [Fact]
    public void FilteredGroups_WithNoSearchMatch_ReturnsEmptyCollection()
    {
        // Arrange
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.SetSearchText("missing");

        // Act
        var rows = component.GetFilteredGroups();

        // Assert
        rows.Should().BeEmpty();
    }

    [Fact]
    public void GroupTableRowViewModel_BeforeScouting_HasNoPhotoOrCount()
    {
        // Arrange: a freshly listed group, not yet scouted.
        var chat = CreateChat("group-1", title: "Family", membersCount: 7);

        // Act
        var row = new GroupTableRowViewModel(chat);

        // Assert
        row.ConversationId.Should().Be("group-1");
        row.Name.Should().Be("Family");
        row.MembersCount.Should().Be(7);
        row.PhotoSrc.Should().BeNull();
        row.MessagesCount.Should().BeNull();
    }

    [Theory]
    [InlineData(7, 7)]
    [InlineData(0, null)]
    public void GroupTableRowViewModel_ReportsNoMemberCount_ForTheZeroOfAGroupTheAccountCannotSeeInto(int membersCount, int? expected) =>
        new GroupTableRowViewModel(new DtoChat { Id = "g", MembersCount = membersCount }).ReportedMembersCount.Should().Be(expected);

    [Fact]
    public void GroupTableRowViewModel_PutsAMissingMemberCountDownToTheSessionsMessenger() =>
        GroupTableRowViewModel.UnreportedMembersHint("Signal").Should().Be("Signal doesn't report a member count for this group");

    [Fact]
    public void GroupTableRowViewModel_AfterScouting_SurfacesScoutedCountAndPhoto()
    {
        // Arrange: the background group scout has filled the chat's count and photo.
        var chat = CreateChat("group-1", title: "Family", membersCount: 7);
        chat.MessagesCount = 1234;
        chat.SetPhoto("data:image/png;base64,group", overwriteIfExists: true);

        // Act
        var row = new GroupTableRowViewModel(chat);

        // Assert: the list reflects scouted values instead of a fixed placeholder.
        row.MessagesCount.Should().Be(1234);
        row.PhotoSrc.Should().Be("data:image/png;base64,group");
    }

    [Fact]
    public void GetScoutingProgress_CountsScoutedCountsAndResolvedPhotos()
    {
        // Arrange: 3 groups — one count scouted; one photo resolved, one photo failed.
        var withCount = CreateChat("g-count", title: "A");
        withCount.MessagesCount = 10;
        var withPhoto = CreateChat("g-photo", title: "B");
        var failed = CreateChat("g-failed", title: "C");
        var component = CreateComponent(withCount, withPhoto, failed);
        component.AppStateRef.LoadedGroupPhotoIds.Add(withPhoto.Id);
        component.AppStateRef.FailedGroupPhotoIds.Add(failed.Id);

        // Act
        var progress = component.GetProgress();

        // Assert
        progress.Total.Should().Be(3);
        progress.CountsLoaded.Should().Be(1);
        progress.PhotosLoaded.Should().Be(1);
        progress.PhotosFailed.Should().Be(1);
        // A failed photo still counts as resolved, so the bar advances past it.
        progress.PhotosResolved.Should().Be(2);
    }

    [Fact]
    public void GetScoutingProgress_WhileTheListIsBeingRefreshed_ReportsLoadingBeforeTheGroupScoutStarts()
    {
        // Arrange
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.AppStateRef.IsRefreshingConversations = true;

        // Act
        var progress = component.GetProgress();

        // Assert
        progress.IsActive.Should().BeTrue();
    }

    [Fact]
    public void ListAsOfLabel_ForAListCachedWithoutItsFetchTime_SaysUnknown()
    {
        // Arrange
        var component = CreateComponent(CreateChat("group-1", title: "Family"));

        // Act & Assert
        component.GetListAsOfLabel().Should().Be("unknown");
    }

    [Fact]
    public void ListAsOfLabel_WithAFetchTime_ShowsItAsADateAndTime()
    {
        // Arrange
        var fetchedAtUtc = new DateTime(2026, 10, 12, 0, 10, 0, DateTimeKind.Utc);
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.AppStateRef.ConversationsFetchedAtUtc = fetchedAtUtc;

        // Act & Assert: no principal means no timezone claim, so the UTC instant is shown as is.
        component.GetListAsOfLabel().Should().Be(fetchedAtUtc.ToString("g", CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task RefreshList_ClearsThisListsCountsAndStartsTheSharedRefresh()
    {
        // Arrange
        var cache = new FakeCacheService();
        var orchestrator = new RecordingOrchestrator();
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.AppStateRef.Services.CacheService = cache;
        component.SetOrchestrator(orchestrator);

        // Act
        await component.RefreshAsync(reloadPhotos: false);

        // Assert
        cache.ClearedStores.Should().Equal(CacheConstants.GroupMessagesCountStoreName);
        orchestrator.RefreshConversationsCalls.Should().Be(1);
    }

    [Fact]
    public async Task RefreshList_ClickedAgainWhileTheCountsAreCleared_StartsTheSharedRefreshOnce()
    {
        // The orchestrator's own guard comes only after the clear, so it alone would let the second click through once
        // the first refresh has ended.

        // Arrange
        var clear = new TaskCompletionSource();
        var cache = new FakeCacheService { ClearAllFinish = clear.Task };
        var orchestrator = new RecordingOrchestrator();
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.AppStateRef.Services.CacheService = cache;
        component.SetOrchestrator(orchestrator);

        // Act
        var first = component.RefreshAsync(reloadPhotos: false);
        var second = component.RefreshAsync(reloadPhotos: false);
        clear.SetResult();
        await Task.WhenAll(first, second);

        // Assert
        cache.ClearedStores.Should().ContainSingle();
        orchestrator.RefreshConversationsCalls.Should().Be(1);
    }

    [Fact]
    public async Task RefreshList_WithPhotoReload_AlsoClearsThisListsPhotos()
    {
        // Arrange
        var cache = new FakeCacheService();
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.AppStateRef.Services.CacheService = cache;
        component.SetOrchestrator(new RecordingOrchestrator());

        // Act
        await component.RefreshAsync(reloadPhotos: true);

        // Assert
        cache.ClearedStores.Should().Equal(CacheConstants.GroupMessagesCountStoreName, CacheConstants.GroupPhotosStoreName);
    }

    [Fact]
    public async Task RefreshList_OfAnEmptyList_StartsTheSharedRefresh()
    {
        // A list cached without groups is otherwise stuck: the page reads it from the cache on every reload.

        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var component = CreateComponent();
        component.AppStateRef.Services.CacheService = new FakeCacheService();
        component.SetOrchestrator(orchestrator);

        // Act
        await component.RefreshAsync(reloadPhotos: false);

        // Assert
        orchestrator.RefreshConversationsCalls.Should().Be(1);
    }

    [Fact]
    public async Task RefreshList_WhileAnotherListIsStillScouting_DoesNothing()
    {
        // The refresh swaps the arrays under every list, so the private scout holding the old one blocks it here too.

        // Arrange
        var cache = new FakeCacheService();
        var orchestrator = new RecordingOrchestrator();
        var component = CreateComponent(CreateChat("group-1", title: "Family"));
        component.AppStateRef.Services.CacheService = cache;
        component.AppStateRef.IsScouting = true;
        component.SetOrchestrator(orchestrator);

        // Act
        await component.RefreshAsync(reloadPhotos: false);

        // Assert
        cache.ClearedStores.Should().BeEmpty();
        orchestrator.RefreshConversationsCalls.Should().Be(0);
    }

    [Fact]
    public void Search_RepeatingTheAppliedText_KeepsThePage()
    {
        // Arrange
        var component = CreateComponent([.. Enumerable.Range(1, 30).Select(i => CreateChat($"group-{i}", title: $"Group {i}"))]);
        component.Search("group");
        component.ChangePage(2);

        // Act
        component.Search("group");

        // Assert
        component.GetPageNumber().Should().Be(2);
    }

    [Fact]
    public void PageNumber_AfterTheListShrinksPastIt_IsClampedToTheLastPage()
    {
        // Arrange
        var component = CreateComponent([.. Enumerable.Range(1, 30).Select(i => CreateChat($"group-{i}", title: $"Group {i}"))]);
        component.ChangePage(3);

        // Act
        component.AppStateRef.Chats = [.. Enumerable.Range(1, 12).Select(i => CreateChat($"group-{i}", title: $"Group {i}"))];

        // Assert
        component.GetPageNumber().Should().Be(2);
        component.GetCurrentPageGroups().Should().HaveCount(2);
    }

    [Fact]
    public async Task AnEmptyList_SaysSoOnce_InPlaceOfTheTableRows()
    {
        // Act
        var html = await RenderAsync();

        // Assert
        html.Should().Contain("ant-table-placeholder");
        Regex.Count(html, Regex.Escape("The chat list has no groups.")).Should().Be(1);
    }

    private static async Task<string> RenderAsync(params DtoChat[] chats)
    {
        var appState = ProviderAppState.With(ProviderCapabilities.Photos);
        appState.Chats = chats;
        appState.IsConversationListLoaded = true;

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
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<GroupsDashboard>()).ToHtmlString()));
    }

    private static TestGroupsDashboardComponent CreateComponent(params DtoChat[] chats)
    {
        var appState = new ScopedAppState
        {
            Chats = chats,
        };

        var component = new TestGroupsDashboardComponent();
        component.SetAppState(appState);
        return component;
    }

    private static DtoChat CreateChat(string id, string title, int membersCount = 0) =>
        new()
        {
            Id = id,
            Title = title,
            MembersCount = membersCount,
        };

    private sealed class TestGroupsDashboardComponent : GroupsDashboardComponent
    {
        public ScopedAppState AppStateRef => AppState;

        public void SetAppState(ScopedAppState appState)
        {
            AppState = appState;
        }

        public void SetSearchText(string searchText)
        {
            SearchText = searchText;
        }

        public void SetOrchestrator(IWorkflowOrchestrator orchestrator)
        {
            Orchestrator = orchestrator;
        }

        public IEnumerable<GroupTableRowViewModel> GetFilteredGroups() => FilteredRows;

        public int GetPageNumber() => PageNumber;

        public IEnumerable<GroupTableRowViewModel> GetCurrentPageGroups() => CurrentPageRows();

        public void ChangePage(int page) => HandlePageChange(new PaginationEventArgs(page, PageSize));

        public void Search(string value) => OnChangeSearch(value);

        public ScoutingProgress GetProgress() => GetScoutingProgress();

        public string GetListAsOfLabel() => ListAsOfLabel;

        public Task RefreshAsync(bool reloadPhotos) => RefreshList(reloadPhotos);
    }
}
