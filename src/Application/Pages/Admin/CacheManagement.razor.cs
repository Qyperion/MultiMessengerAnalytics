using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using System.Text.Encodings.Web;
using System.Text.Json;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class CacheManagementComponent : AppStateComponent
{
    private const int DefaultPageSize = StatisticsDisplayConstants.Tables.PageSize;
    private const int ValuePreviewLength = 200;

    // A Messages entry is ≈100 KB: a hint with the full JSON put ≈5 MB into the circuit for a page of 50 rows.
    private const int ValueHintLength = 1000;

    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // Deliberately the raw cache, not the session wrapper: this page shows and clears stores across every session.
    [Inject]
    protected ICacheService CacheService { get; set; } = default!;

    [Inject]
    protected IAuthTokenStore AuthTokenStore { get; set; } = default!;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    protected override StateTopic SubscribedTopics => StateTopic.GlobalLoading;

    protected string? AuthToken { get; set; }
    protected bool KeepsTokenInCookie => AuthTokenStore is NullAuthTokenStore;

    protected string Facts => KeepsTokenInCookie
        ? "Inspect cache.db contents without leaving the app."
        : "Inspect auth.db and cache.db contents without leaving the app.";
    protected IReadOnlyList<CacheEntryViewModel>? CacheEntries { get; set; }
    protected IReadOnlyList<SummaryStoreViewModel>? SummaryStores { get; set; }
    protected IReadOnlyList<ImportedExportViewModel>? ImportedExports { get; set; }
    protected CacheEntryViewModel? SelectedCacheEntry { get; set; }

    private static string[] SummaryStoreNames { get; } = [.. CacheConstants.SummaryStores.Select(store => store.StoreName)];

    // Summary stores are large word maps and an import is thousands of encrypted message pages: both get a stats-only
    // section instead of a JSON tab.
    protected static string[] StoreNames { get; } =
        [.. CacheConstants.AllStoreNames.Except([.. SummaryStoreNames, CacheConstants.ProviderCorpusStoreName])];

    // A store can hold thousands of chunks of ≈100 KB, so only the shown page is decrypted and written out as JSON.
    private readonly Dictionary<string, (int Index, int Size)> _shownPages = [];

    protected string ActiveStore { get; set; } = StoreNames[0];

    protected (int Index, int Size) ShownPage(string storeName) =>
        _shownPages.GetValueOrDefault(storeName, (1, DefaultPageSize));

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        await LoadData();
        await InvokeAsync(StateHasChanged);
    }

    protected async Task Refresh()
    {
        CacheEntries = null;
        SummaryStores = null;
        ImportedExports = null;
        _shownPages.Clear();
        await InvokeAsync(StateHasChanged);

        await LoadData();
        await InvokeAsync(StateHasChanged);
    }

    protected async Task ShowStore(string storeName)
    {
        ActiveStore = storeName;
        await LoadShownPage(storeName);
    }

    protected async Task ShowPage(string storeName, PaginationEventArgs args, EventCallback<PaginationEventArgs> tableChange)
    {
        _shownPages[storeName] = (args.Page, args.PageSize);
        await LoadShownPage(storeName);
        await tableChange.InvokeAsync(args);
    }

    // The provider sessions hold every account's Telegram sign-in, without which "Continue as" could not reopen any;
    // an imported export exists nowhere else in the app.
    protected static bool IsClearable(string storeName) =>
        storeName is not (CacheConstants.AuthStoreName or CacheConstants.ProviderCorpusStoreName);

    protected async Task ClearStore(string storeName)
    {
        if (!IsClearable(storeName))
            return;

        await CacheService.ClearAll(storeName);
        await Refresh();
    }

    protected async Task ClearSummaryStores(IEnumerable<string> storeNames)
    {
        SummaryStores = null;
        await InvokeAsync(StateHasChanged);

        foreach (var storeName in storeNames)
            await CacheService.ClearAll(storeName);
        await ReloadSummaryStores();
        await InvokeAsync(StateHasChanged);
    }

    // The reload drops the in-memory chats, which would otherwise write back manifests the emptied stores no longer match.
    protected async Task ClearAllStores()
    {
        foreach (var storeName in CacheConstants.AllStoreNames.Where(IsClearable))
            await CacheService.ClearAll(storeName);

        Navigation.NavigateTo(Navigation.Uri, forceLoad: true);
    }

    // A running Global run keeps writing chunks and summaries, and the reload would leave it going without a page.
    protected bool IsClearAllBlocked => AppState.GlobalLoading is { IsRunning: true };

    protected static string StoreTitle(string storeName) => storeName == CacheConstants.AuthStoreName
        ? "Provider session (cache.db)"
        : storeName;

    private static string SummaryStoreLabel(DialogKind kind) => kind switch
    {
        DialogKind.Private or DialogKind.Group => ConversationLists.Of(kind).Title,
        _ => kind.ToString(),
    };

    protected IReadOnlyList<CacheEntryViewModel> GetEntriesForStore(string storeName)
    {
        if (CacheEntries is null)
            return [];

        return CacheEntries
            .Where(entry => entry.Store == storeName)
            .ToList();
    }

    protected static string? GetValuePreview(string? valueJson) => Shorten(valueJson, ValuePreviewLength);

    protected static string? GetValueHint(string? valueJson) => Shorten(valueJson, ValueHintLength);

    private static string? Shorten(string? valueJson, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(valueJson) || valueJson.Length <= maxLength)
            return valueJson;

        return $"{valueJson[..maxLength]}…";
    }

    protected async Task OpenCacheEntryViewer(CacheEntryViewModel entry)
    {
        await LoadValues(entry.Store, [entry]);
        SelectedCacheEntry = entry;
    }

    protected void CloseCacheEntryViewer() => SelectedCacheEntry = null;

    private async Task LoadData()
    {
        AuthToken = await AuthTokenStore.GetToken();

        List<CacheEntryViewModel> cacheEntries = [];
        foreach (var storeName in StoreNames)
        {
            var storeEntries = await CacheService.GetEntrySizes(string.Empty, storeName);
            cacheEntries.AddRange(storeEntries
                .OrderBy(entry => entry.Id, StringComparer.Ordinal)
                .Select(entry => new CacheEntryViewModel
                {
                    Store = storeName,
                    Id = entry.Id,
                }));
        }

        CacheEntries = cacheEntries;
        await LoadShownPage(ActiveStore);

        await ReloadSummaryStores();

        var importRows = await CacheService.GetEntrySizes(string.Empty, CacheConstants.ProviderCorpusStoreName);
        ImportedExports = ImportedExportsOf(importRows, sessionId => SessionManager.GetSession(sessionId)?.DisplayName);
    }

    protected static IReadOnlyList<ImportedExportViewModel> ImportedExportsOf(
        IEnumerable<(string Id, ByteSize Size)> rows, Func<string, string?> accountNameOf)
    {
        Dictionary<string, (int Rows, ByteSize Size)> bySession = new(StringComparer.Ordinal);
        foreach (var (id, size) in rows)
        {
            if (SessionScopedCacheService.SessionIdOf(id) is not { } sessionId)
                continue;

            var (count, total) = bySession.GetValueOrDefault(sessionId);
            bySession[sessionId] = (count + 1, total + size);
        }

        return
        [
            .. bySession
                .OrderBy(session => session.Key, StringComparer.Ordinal)
                .Select(session => new ImportedExportViewModel(session.Key, accountNameOf(session.Key), session.Value.Rows, session.Value.Size)),
        ];
    }

    private Task LoadShownPage(string storeName)
    {
        var (index, size) = ShownPage(storeName);
        return LoadValues(storeName, GetEntriesForStore(storeName).Skip((index - 1) * size).Take(size));
    }

    private async Task LoadValues(string storeName, IEnumerable<CacheEntryViewModel> entries)
    {
        var pending = entries.Where(entry => entry.ValueJson is null).ToList();
        if (pending.Count == 0)
            return;

        var values = (await CacheService.GetByIds([.. pending.Select(entry => entry.Id)], storeName))
            .ToDictionary(entry => entry.Id, entry => entry.Entry);
        foreach (var entry in pending)
        {
            var value = values.GetValueOrDefault(entry.Id);
            entry.TypeName = value?.GetType().Name ?? "null";
            entry.ValueJson = JsonSerializer.Serialize(value, CacheJsonOptions);
        }
    }

    private async Task ReloadSummaryStores()
    {
        List<SummaryStoreViewModel> summaryStores = [];
        foreach (var (kind, storeName) in CacheConstants.SummaryStores)
        {
            var sizes = await CacheService.GetEntrySizes(string.Empty, storeName);
            summaryStores.Add(new SummaryStoreViewModel
            {
                Label = SummaryStoreLabel(kind),
                StoreName = storeName,
                EntriesCount = sizes.Count,
                StoredSize = new ByteSize(sizes.Sum(entry => entry.Size.Bytes)),
            });
        }

        SummaryStores = summaryStores;
    }
}
