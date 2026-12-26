using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalLoadingPersistedReadTests
{
    [Fact]
    public async Task RunView_OpensWithoutThePicker_WhichAloneReadsThePersistedState()
    {
        // Reading the summaries and manifests takes seconds; the run view must open at once.

        // Arrange
        var page = LoadingPage.Create();
        page.SetRun(GlobalRuns.Of(100));

        // Act
        await page.InitializeAsync();

        // Assert
        page.ShowsPicker.Should().BeFalse();
    }

    [Fact]
    public async Task FinishedRun_OnAFreshVisit_ShowsThePicker()
    {
        // Arrange
        var page = LoadingPage.Create();
        var run = GlobalRuns.Of(100);
        run.Finish(cancelled: false);
        page.SetRun(run);

        // Act
        await page.InitializeAsync();

        // Assert
        page.ShowsPicker.Should().BeTrue();
    }

    [Fact]
    public async Task Picker_ReadsThePersistedStateOnce_AndHidesItsRowsMeanwhile()
    {
        // Arrange
        var selectionStore = new CountingSelectionStore();
        var picker = Picker.With(selectionStore);

        // Act
        var initialization = picker.InitializeAsync();
        var readingDuringInitialization = picker.IsReading;
        selectionStore.Release();
        await initialization;

        // Assert
        readingDuringInitialization.Should().BeTrue();
        picker.IsReading.Should().BeFalse();
        selectionStore.GetCalls.Should().Be(1);
    }

    [Fact]
    public async Task Picker_BeforeTheChatListComes_DrawsASkeleton_NotALackOfChats()
    {
        // Act
        var html = await RenderPickerAsync(isListLoaded: false);

        // Assert
        html.Should().Contain("ant-skeleton").And.NotContain("The chat list has no").And.NotContain("global-picker-footer");
    }

    [Fact]
    public async Task Picker_OfAListWithoutChats_SaysSo()
    {
        // Act
        var html = await RenderPickerAsync(isListLoaded: true);

        // Assert
        html.Should().Contain("The chat list has no private chats.").And.Contain("The chat list has no group chats.")
            .And.NotContain("ant-skeleton");
    }

    private static async Task<string> RenderPickerAsync(bool isListLoaded)
    {
        var cache = new FakeCacheService();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAntDesign();
        services.AddSingleton<IJSRuntime, BrowserlessJsRuntime>();
        services.AddSingleton<IJSInvoker, RecordingJsInvoker>();
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        services.AddSingleton<IWorkflowOrchestrator, RecordingOrchestrator>();
        services.AddSingleton<IGlobalSummaryStore>(new GlobalSummaryStore(() => cache));
        services.AddSingleton<IGlobalChatSelectionStore, CountingSelectionStore>();
        services.AddSingleton(new ScopedAppState { IsConversationListLoaded = isListLoaded });
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<GlobalChatPicker>()).ToHtmlString());
    }

    private sealed class LoadingPage : GlobalLoadingComponent
    {
        public static LoadingPage Create() =>
            new() { AppState = new ScopedAppState(), Orchestrator = new RecordingOrchestrator() };

        protected override bool IsPrerendering => false;

        public bool ShowsPicker => IsPickerView;

        public void SetRun(GlobalLoadingProgress run) => AppState.GlobalLoading = run;

        public Task InitializeAsync() => OnInitializedAsync();
    }

    private sealed class Picker : GlobalChatPickerComponent
    {
        public static Picker With(IGlobalChatSelectionStore selectionStore)
        {
            var cache = new FakeCacheService();
            var appState = new ScopedAppState();
            appState.Services.CacheService = cache;
            return new Picker
            {
                AppState = appState,
                SummaryStore = new GlobalSummaryStore(() => cache),
                SelectionStore = selectionStore,
            };
        }

        protected override bool IsPrerendering => false;

        public bool IsReading => IsReadingPersisted;

        public Task InitializeAsync() => OnInitializedAsync();
    }

    private sealed class CountingSelectionStore : IGlobalChatSelectionStore
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int GetCalls { get; private set; }

        public void Release() => _released.SetResult();

        public async Task<IReadOnlyList<GlobalSelectionOverride>> Get(CancellationToken cancellationToken = default)
        {
            GetCalls++;
            await _released.Task;
            return [];
        }

        public Task Save(IReadOnlyList<GlobalSelectionOverride> overrides, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
