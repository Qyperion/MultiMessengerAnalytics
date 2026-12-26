using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Admin;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Admin;

public class CacheManagementComponentTests
{
    private static readonly string[] KeptStores = [CacheConstants.AuthStoreName, CacheConstants.ProviderCorpusStoreName];

    [Fact]
    public async Task ClearAllStores_ClearsEveryStoreButTheProviderSessionsAndImports_AndReloadsThePage()
    {
        // Arrange
        var cache = new FakeCacheService();
        var navigation = new TestNavigationManager($"http://localhost{AppRoutes.CacheManagement}");
        var page = new Page(cache, navigation);

        // Act
        await page.ClearAll();

        // Assert
        cache.ClearedStores.Should().BeEquivalentTo(CacheConstants.AllStoreNames.Except(KeptStores));
        cache.ClearedStores.Should().NotContain(KeptStores);
        navigation.Visits.Should().Equal(($"http://localhost{AppRoutes.CacheManagement}", true));
    }

    [Fact]
    public async Task ClearStore_OfTheProviderSessionsOrTheImports_ClearsNothing()
    {
        // Arrange
        var cache = new FakeCacheService();
        var page = new Page(cache, new TestNavigationManager($"http://localhost{AppRoutes.CacheManagement}"));

        // Act
        foreach (var storeName in KeptStores)
            await page.Clear(storeName);

        // Assert
        cache.ClearedStores.Should().BeEmpty();
        Page.Stores.Where(Page.Clearable).Should().BeEquivalentTo(Page.Stores.Except(KeptStores));
    }

    [Fact]
    public void Stores_LeaveTheImportsAndSummariesToTheirOwnSections()
    {
        Page.Stores.Should().NotContain(CacheConstants.ProviderCorpusStoreName)
            .And.NotContain(CacheConstants.SummaryStores.Select(store => store.StoreName));
    }

    [Fact]
    public void ImportedExports_AreOneRowPerSession_WithItsRowsAndSize()
    {
        // Arrange
        (string Id, ByteSize Size)[] rows =
        [
            ("sessions:bbb:meta", new ByteSize(100)),
            ("sessions:aaa:conversations", new ByteSize(10)),
            ("sessions:aaa:import:1:page:dialog:7:0", new ByteSize(30)),
            ("sessions:bbb:import:2:page:chat:8:0", new ByteSize(5)),
            ("orphan-without-session", new ByteSize(1000)),
        ];

        // Act
        var exports = Page.ImportsOf(rows, sessionId => sessionId == "aaa" ? "Ostap" : null);

        // Assert
        exports.Should().Equal(
            new ImportedExportViewModel("aaa", "Ostap", 2, new ByteSize(40)),
            new ImportedExportViewModel("bbb", null, 2, new ByteSize(105)));
        exports[0].Label.Should().Be("Ostap · aaa");
        exports[1].Label.Should().Be("bbb");
    }

    [Fact]
    public void ClearAll_IsBlockedOnlyWhileThisTabsGlobalRunIsRunning()
    {
        // Arrange
        var page = new Page(new FakeCacheService(), new TestNavigationManager($"http://localhost{AppRoutes.CacheManagement}"));
        var run = new GlobalLoadingProgress([]);

        // Act & Assert
        page.Blocked.Should().BeFalse();

        page.SetRun(run);
        page.Blocked.Should().BeTrue();

        run.Finish(cancelled: false);
        page.Blocked.Should().BeFalse();
    }

    private sealed class Page : CacheManagementComponent
    {
        public Page(FakeCacheService cache, NavigationManager navigation)
        {
            CacheService = cache;
            Navigation = navigation;
            AppState = new ScopedAppState();
        }

        public bool Blocked => IsClearAllBlocked;

        public Task ClearAll() => ClearAllStores();

        public Task Clear(string storeName) => ClearStore(storeName);

        public static bool Clearable(string storeName) => IsClearable(storeName);

        public static string[] Stores => StoreNames;

        public static IReadOnlyList<ImportedExportViewModel> ImportsOf(IEnumerable<(string Id, ByteSize Size)> rows, Func<string, string?> accountNameOf) =>
            ImportedExportsOf(rows, accountNameOf);

        public void SetRun(GlobalLoadingProgress run) => AppState.GlobalLoading = run;
    }
}
