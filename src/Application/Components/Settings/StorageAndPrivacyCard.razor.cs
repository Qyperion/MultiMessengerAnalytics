using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components.Settings;

public class StorageAndPrivacyCardComponent : AppStateComponent
{
    [Inject]
    protected IDataFolder DataFolder { get; set; } = default!;

    [Inject]
    protected StorageUsageReader StorageUsageReader { get; set; } = default!;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    protected StorageUsage? StorageUsage { get; private set; }

    protected bool StorageUsageUnavailable { get; private set; }

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    protected AccountDeletionPrompt AccountDeletion { get; } = new();

    /// <summary>The imported exports and the window cache only when there are any: most computers never hold an export,
    /// and only the desktop app has a window of its own.</summary>
    protected static IReadOnlyList<(string Label, ByteSize Size)> UsageParts(StorageUsage usage) =>
    [
        ("Downloaded chats", usage.DownloadedChats),
        .. usage.HasImportedExports ? new[] { ("Imported exports", usage.ImportedExports) } : [],
        ("Global statistics summaries", usage.GlobalSummaries),
        ("Diagnostics log", usage.Diagnostics),
        .. usage.HasWindowCache ? new[] { ("Window cache", usage.WindowCache) } : [],
    ];

    private const string AccountsData =
        "Sign-in sessions, downloaded chats, imported exports and Global statistics summaries of every account signed in on this computer";

    protected string FolderContents => DataFolder.HoldsWindowCache
        ? $"{AccountsData}, and the cache of the app's window."
        : $"{AccountsData}.";

    protected string? SignedInSessionId => AppState.UserPrincipal?.SessionId;

    private bool IsImport => ConversationProviderInfos.ImportsFile(AppState.UserPrincipal?.DataProvider);

    protected string MessengerName => AppState.Services.MessengerName;

    protected string WhatItReads => IsImport
        ? $"These chats were read from export files on this computer, with no connection to {MessengerName} at all."
        : $"The app only reads from {MessengerName}: it never sends, edits or deletes anything there.";

    protected string DeleteDescription => IsImport
        ? "Removes this imported export, its Global statistics summaries and its log entries from this computer and signs it out. Your " +
          $"{MessengerName} account and the export file stay as they are: import the file again to bring it back."
        : "Removes this account's downloaded chats, photos, Global statistics summaries and log entries from this computer and signs " +
          $"it out. Your {MessengerName} account and its messages stay as they are: sign in again to bring it back.";

    // The provider, and with it the messenger's name, arrives after the first render of a page opened directly.
    protected override StateTopic SubscribedTopics => StateTopic.Session;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
            await MeasureStorageAsync();
    }

    private async Task MeasureStorageAsync()
    {
        try
        {
            StorageUsage = await StorageUsageReader.ReadAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to measure the data folder");
            StorageUsageUnavailable = true;
        }

        await StateHasChangedSafeAsync();
    }

    protected async Task CopyDataFolderPath()
    {
        if (await JsInvoker.CopyToClipboard(DataFolder.Path))
            await NotifyAsync("Path copied.", AntDesign.NotificationType.Success);
        else
            await NotifyAsync("Could not copy the path. Select it and copy it by hand.", AntDesign.NotificationType.Error);
    }

    protected async Task OpenDataFolder()
    {
        try
        {
            await DataFolder.OpenAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to open the data folder {Path}", DataFolder.Path);
            await NotifyAsync("Could not open the data folder.", AntDesign.NotificationType.Error);
        }
    }

    protected void AskToDeleteAccountData()
    {
        if (SignedInSessionId is not { Length: > 0 } sessionId)
            return;

        AccountDeletion.Ask(sessionId, SessionManager.GetSession(sessionId)?.DisplayName ?? "this account", IsImport, MessengerName);
    }
}
