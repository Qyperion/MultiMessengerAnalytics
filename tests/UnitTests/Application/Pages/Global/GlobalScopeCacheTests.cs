using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalScopeCacheTests
{
    [Fact]
    public async Task BeforeTheCircuitCacheIsSet_ReadsNothing()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var cache = new GlobalScopeCache(store, new EmptySelectionStore(), new ScopedAppState());

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.IsLoaded(DialogKind.Private).Should().BeFalse();
        store.Reads.Should().Be(0);
    }

    [Fact]
    public async Task ReadsAScopeOnce_AndKeepsItsMerge_AcrossSignals()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10), Stored("b", 20));
        var cache = Cache(store);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var first = cache.ResultOf(DialogKind.Private);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        store.Reads.Should().Be(1);
        cache.ResultOf(DialogKind.Private).Should().BeSameAs(first);
        first!.ChatRows.Should().HaveCount(2);
    }

    [Fact]
    public async Task TheMerge_KnowsWhatTheSessionsProviderTells()
    {
        // Arrange
        var appState = SignedInWithCache();
        appState.Services.DataProvider = new FakeDataProvider { Data = ProviderData.Calls | ProviderData.CallKinds };
        var cache = Cache(new CountingSummaryStore(Stored("a", 10)), appState);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        var result = cache.ResultOf(DialogKind.Private)!;
        result.Tells(SourceData.CallKinds).Should().BeTrue();
        result.Tells(SourceData.Albums).Should().BeFalse();
    }

    [Fact]
    public async Task KeepsEachScopeApart()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10), Stored("g", 20, DialogKind.Group));
        var cache = Cache(store);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Group);

        // Assert
        cache.IsLoaded(DialogKind.Group).Should().BeTrue();
        cache.IsLoaded(DialogKind.Private).Should().BeFalse();
        cache.ResultOf(DialogKind.Group)!.ChatRows.Select(row => row.Summary.DialogId).Should().Equal("g");
    }

    [Fact]
    public async Task ARankingFloorChange_MergesAgain_WithoutReadingAgain()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10), Stored("b", 20));
        var appState = SignedInWithCache();
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var first = cache.ResultOf(DialogKind.Private);

        // Act
        appState.StatisticsSettings = appState.StatisticsSettings with
        {
            GlobalMinMessagesPerChat = appState.StatisticsSettings.GlobalMinMessagesPerChat + 1,
        };
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.ResultOf(DialogKind.Private).Should().NotBeSameAs(first);
        store.Reads.Should().Be(1);
    }

    [Fact]
    public async Task ARunThatHasJustFinished_ReadsTheScopeAgain()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var appState = SignedInWithCache();
        var run = GlobalRuns.Of(10);
        appState.GlobalLoading = run;
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        store.Add(Stored("b", 20));

        // Act
        run.Finish(cancelled: false);
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        store.Reads.Should().Be(2);
        cache.ResultOf(DialogKind.Private)!.ChatRows.Should().HaveCount(2);
    }

    [Fact]
    public async Task WhileAFinishedRunsSummariesAreRead_KeepsTheResultBefore_AndSaysItIsNotCurrent()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var appState = SignedInWithCache();
        var run = GlobalRuns.Of(10);
        appState.GlobalLoading = run;
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var before = cache.ResultOf(DialogKind.Private);
        var reading = new TaskCompletionSource();
        store.NextReadWaitsFor = reading.Task;

        // Act
        run.Finish(cancelled: false);
        var read = cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.IsLoaded(DialogKind.Private).Should().BeTrue();
        cache.ResultOf(DialogKind.Private).Should().BeSameAs(before);
        cache.IsCurrent(DialogKind.Private).Should().BeFalse();

        reading.SetResult();
        await read;
        cache.IsCurrent(DialogKind.Private).Should().BeTrue();
    }

    [Fact]
    public async Task WhileAFinishedRunsSummariesAreMerged_TheResultBeforeIsNotCurrentEither()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var appState = SignedInWithCache();
        var run = GlobalRuns.Of(10);
        appState.GlobalLoading = run;
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var merge = new TaskCompletionSource();
        store.Add(HeldInTheMerge("b", 20, merge.Task));
        run.Finish(cancelled: false);

        // Act
        var merging = cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        store.Reads.Should().Be(2);
        cache.ResultOf(DialogKind.Private)!.ChatRows.Should().HaveCount(1);
        cache.IsCurrent(DialogKind.Private).Should().BeFalse("the freshness is still the one of before the run");

        merge.SetResult();
        await merging;
        cache.IsCurrent(DialogKind.Private).Should().BeTrue();
    }

    [Fact]
    public async Task AFailedReadAfterARun_KeepsTheResultBefore_AndIsTriedAgainOnTheNextSignal()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var appState = SignedInWithCache();
        var run = GlobalRuns.Of(10);
        appState.GlobalLoading = run;
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var before = cache.ResultOf(DialogKind.Private);
        store.Add(Stored("b", 20));
        store.FailNextRead = true;
        run.Finish(cancelled: false);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var failed = cache.HasFailed(DialogKind.Private);
        var shownAfterTheFailure = cache.ResultOf(DialogKind.Private);
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        failed.Should().BeFalse();
        shownAfterTheFailure.Should().BeSameAs(before);
        cache.ResultOf(DialogKind.Private)!.ChatRows.Should().HaveCount(2);
    }

    [Fact]
    public async Task ARunThatWroteNothing_KeepsTheMerge_AndOneThatWroteAChatAgain_MovesTheDateOn()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var appState = SignedInWithCache();
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var before = cache.ResultOf(DialogKind.Private);
        var writtenAgain = Stored("a", 10) with { SummarizedAtUtc = new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc) };

        // Act
        await RunAsync();
        var afterNothing = cache.ResultOf(DialogKind.Private);
        store.Replace(writtenAgain);
        await RunAsync();

        // Assert
        afterNothing.Should().BeSameAs(before);
        cache.ResultOf(DialogKind.Private).Should().NotBeSameAs(before);
        cache.CoverageAsOfUtcOf(DialogKind.Private).Should().Be(writtenAgain.SummarizedAtUtc);

        async Task RunAsync()
        {
            var run = GlobalRuns.Of(10);
            appState.GlobalLoading = run;
            await cache.EnsureLoadedAsync(DialogKind.Private);
            run.Finish(cancelled: false);
            await cache.EnsureLoadedAsync(DialogKind.Private);
        }
    }

    [Fact]
    public async Task ClassifiesEachSummary_AgainstItsChatsScoutedSignal()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10), Stored("b", 20));
        var appState = SignedInWithCache();
        appState.Dialogs = [new DtoDialog { Id = "a", LastMessageId = "newer" }, new DtoDialog { Id = "b", LastMessageId = "last" }];
        var cache = Cache(store, appState);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        var freshness = cache.FreshnessOf(DialogKind.Private);
        freshness.SummaryCount.Should().Be(2);
        freshness.NeedsDownload.Select(selection => selection.Id?.Id).Should().Equal("a");
    }

    [Fact]
    public async Task NamesEachChat_AsItsSummary_AndTheOwnersOwnChatAsSavedMessages()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10) with { Summary = Summaries.Chat("a", 10) with { Name = "Ada" } }, Stored("owner", 5));
        var appState = SignedInWithCache();
        appState.User = new DtoUser { Id = "owner" };
        var cache = Cache(store, appState);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.ChatNamesOf(DialogKind.Private).Should().Equal(new Dictionary<string, string>
        {
            ["a"] = "Ada",
            ["owner"] = ProviderProfile.DefaultOwnChatName,
        });
    }

    [Fact]
    public async Task NumbersChatsOfOneName_AsTheCardsOfThePageDo()
    {
        // Arrange
        var store = new CountingSummaryStore(
            Stored("a", 10) with { Summary = Summaries.Chat("a", 10) with { Name = "Alex" } },
            Stored("b", 20) with { Summary = Summaries.Chat("b", 20) with { Name = "Alex" } });
        var cache = Cache(store);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.ChatNamesOf(DialogKind.Private).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["b"] = "Alex",
            ["a"] = "Alex 2",
        });
    }

    [Fact]
    public async Task NamesEachChat_AsTheChatListDoes_AndAsItsSummaryWhereTheListDoesNotHoldIt()
    {
        // Arrange
        var store = new CountingSummaryStore(Named("a", "Ada"), Named("b", "Bo"));
        var appState = SignedInWithCache();
        appState.Dialogs = [Listed("a", "Adele")];
        var cache = Cache(store, appState);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.ResultOf(DialogKind.Private)!.ChatRows.Select(row => row.Summary.Name).Should().BeEquivalentTo("Adele", "Bo");
        cache.ChatNamesOf(DialogKind.Private).Should().Equal(new Dictionary<string, string>
        {
            ["a"] = "Adele",
            ["b"] = "Bo",
        });
    }

    [Fact]
    public async Task ANewChatList_RenamesWithoutReadingAgain_AndKeepsTheMergeWhileTheNamesHold()
    {
        // Arrange
        var store = new CountingSummaryStore(Named("a", "Ada"), Named("b", "Bo"));
        var appState = SignedInWithCache();
        appState.Dialogs = [Listed("a", "Ada")];
        var cache = Cache(store, appState);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var first = cache.ResultOf(DialogKind.Private);

        // Act
        appState.Dialogs = [Listed("a", "Ada")];
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var sameNames = cache.ResultOf(DialogKind.Private);
        appState.Dialogs = [Listed("a", "Adele")];
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        sameNames.Should().BeSameAs(first);
        cache.ResultOf(DialogKind.Private).Should().NotBeSameAs(first);
        cache.ResultOf(DialogKind.Private)!.ChatRows.Select(row => row.Summary.Name).Should().Contain("Adele").And.NotContain("Ada");
        cache.ChatNamesOf(DialogKind.Private)["a"].Should().Be("Adele");
        store.Reads.Should().Be(1);
    }

    [Fact]
    public async Task AFailedRead_LeavesTheScopeUnloaded_SaysSo_AndIsTriedAgainOnTheNextSignal()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10)) { FailNextRead = true };
        var cache = Cache(store);
        await cache.EnsureLoadedAsync(DialogKind.Private);
        var loadedAfterFailure = cache.IsLoaded(DialogKind.Private);
        var failedAfterFailure = cache.HasFailed(DialogKind.Private);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        loadedAfterFailure.Should().BeFalse();
        failedAfterFailure.Should().BeTrue();
        cache.IsLoaded(DialogKind.Private).Should().BeTrue();
        cache.HasFailed(DialogKind.Private).Should().BeFalse();
        cache.HasFailed(DialogKind.Group).Should().BeFalse();
    }

    [Fact]
    public async Task AScopeWithoutSummaries_ReadsThePickerInputsOnce()
    {
        // Arrange
        var selections = new EmptySelectionStore();
        var cache = new GlobalScopeCache(new CountingSummaryStore(), selections, SignedInWithCache());

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);
        await cache.EnsureLoadedAsync(DialogKind.Group);

        // Assert
        cache.FreshnessOf(DialogKind.Private).HasSummaries.Should().BeFalse();
        cache.PickerInputs.Should().NotBeNull();
        selections.Reads.Should().Be(1);
    }

    [Fact]
    public async Task AScopeWithSummaries_LeavesThePickerInputsUnread()
    {
        // Arrange
        var selections = new EmptySelectionStore();
        var cache = new GlobalScopeCache(new CountingSummaryStore(Stored("a", 10)), selections, SignedInWithCache());

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        cache.PickerInputs.Should().BeNull();
        selections.Reads.Should().Be(0);
    }

    [Fact]
    public async Task AFirstRun_WhileNeitherScopeHasSummaries_CoversBoth()
    {
        // Arrange
        var cache = Cache(new CountingSummaryStore());

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Group);

        // Assert
        cache.FirstRunScopes(DialogKind.Group).Should().Equal(DialogKind.Group, DialogKind.Private);
    }

    [Fact]
    public async Task AFirstRun_OfAScopeWhoseOtherHasSummaries_CoversOnlyItself_WithoutMergingTheOther()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var cache = Cache(store);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Group);

        // Assert
        cache.FirstRunScopes(DialogKind.Group).Should().Equal(DialogKind.Group);
        cache.IsLoaded(DialogKind.Private).Should().BeFalse();
        store.Reads.Should().Be(2);
    }

    [Fact]
    public async Task AScopeWithSummaries_LeavesTheOtherUnread()
    {
        // Arrange
        var store = new CountingSummaryStore(Stored("a", 10));
        var cache = Cache(store);

        // Act
        await cache.EnsureLoadedAsync(DialogKind.Private);

        // Assert
        store.Reads.Should().Be(1);
    }

    private static ScopedAppState SignedInWithCache()
    {
        var appState = TestCircuit.SignedIn();
        appState.Services.CacheService = new FakeCacheService();
        return appState;
    }

    private static GlobalScopeCache Cache(CountingSummaryStore store, ScopedAppState? appState = null) =>
        new(store, new EmptySelectionStore(), appState ?? SignedInWithCache());

    private static StoredChatSummary Named(string id, string name) =>
        Stored(id, 10) with { Summary = Summaries.Chat(id, 10) with { Name = name } };

    private static DtoDialog Listed(string id, string name) =>
        new() { Id = id, Recipient = new DtoUser { Id = id, FirstName = name } };

    private static StoredChatSummary Stored(string id, int messages, DialogKind kind = DialogKind.Private) =>
        new() { Summary = Summaries.Chat(id, messages, kind), SummarizedAtUtc = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc) };

    private static StoredChatSummary HeldInTheMerge(string id, int messages, Task until)
    {
        var stored = Stored(id, messages);
        return stored with { Summary = stored.Summary with { All = stored.Summary.All with { MonthlyActivity = new HeldMonths(until) } } };
    }

    /// <summary>Of a stored summary only the merge reads the months, so it cannot end before the test lets it.</summary>
    private sealed class HeldMonths(Task until) : IReadOnlyList<ChatSummaryMonthlyActivity>
    {
        public int Count => Months.Count;

        private IReadOnlyList<ChatSummaryMonthlyActivity> Months
        {
            get
            {
                until.Wait();
                return [];
            }
        }

        public ChatSummaryMonthlyActivity this[int index] => Months[index];

        public IEnumerator<ChatSummaryMonthlyActivity> GetEnumerator() => Months.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class CountingSummaryStore(params StoredChatSummary[] stored) : IGlobalSummaryStore
    {
        private readonly List<StoredChatSummary> _stored = [.. stored];

        public int Reads { get; private set; }

        public bool FailNextRead { get; set; }

        public Task? NextReadWaitsFor { get; set; }

        public void Add(StoredChatSummary summary) => _stored.Add(summary);

        public void Replace(StoredChatSummary summary)
        {
            _stored.RemoveAll(item => item.Summary.DialogId == summary.Summary.DialogId);
            _stored.Add(summary);
        }

        public async Task<IReadOnlyList<StoredChatSummary>> GetAll(DialogKind kind, CancellationToken cancellationToken = default)
        {
            Reads++;
            if (NextReadWaitsFor is { } reading)
            {
                NextReadWaitsFor = null;
                await reading;
            }

            if (FailNextRead)
            {
                FailNextRead = false;
                throw new InvalidOperationException("The store could not be read.");
            }

            return [.. _stored.Where(item => item.Summary.DialogKind == kind)];
        }

        public Task<StoredChatSummary?> Get(DialogKind kind, string dialogId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> Upsert(ChatSummary summary, DateTime summarizedAtUtc, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> Remove(DialogKind kind, string dialogId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EmptyChatMark?> GetEmptyMark(DialogKind kind, string dialogId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EmptyChatMark>> GetEmptyMarks(DialogKind kind, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> MarkEmpty(EmptyChatMark mark, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ForgetEmpty(DialogKind kind, string dialogId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class EmptySelectionStore : IGlobalChatSelectionStore
    {
        public int Reads { get; private set; }

        public Task<IReadOnlyList<GlobalSelectionOverride>> Get(CancellationToken cancellationToken = default)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<GlobalSelectionOverride>>([]);
        }

        public Task Save(IReadOnlyList<GlobalSelectionOverride> overrides, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
