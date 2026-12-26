using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components.Account;

/// <summary>A new export over the one in use: read beside it, reviewed, and only then applied — after which the app
/// starts afresh, since every chat, list and summary on screen came from the old one.</summary>
public class ExportUpdateDialogComponent : BasicComponent
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Parameter]
    public bool Visible { get; set; }

    [Parameter]
    public EventCallback OnClose { get; set; }

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    [Parameter, EditorRequired]
    public string ProviderName { get; set; } = string.Empty;

    protected FileImportGuide? Guide => ConversationProviderInfos.ImportGuideOf(ProviderName);

    protected TimeZoneInfo SessionTimeZone => AppState.DefaultTimeZone;

    protected string? Error { get; set; }

    protected FileImportReviewAuthProvider? Review { get; private set; }

    protected bool IsApplying { get; private set; }

    private string? ChatsText(IReadOnlyList<ChangedConversation> conversations) =>
        ExportUpdateText.Chats(conversations, AppState.OwnerUserId, AppState.Services.OwnChatName);

    protected string? Updated => Review is { } review ? ChatsText(review.Changes.Updated) : null;

    protected string? Added => Review is { } review ? ChatsText(review.Changes.Added) : null;

    protected string? Removed => Review is { } review ? ChatsText(review.Changes.Removed) : null;

    /// <summary>Under the one chat the file of a group adds or updates.</summary>
    protected string? KeptTwice => Review is { } review ? FileImportText.KeptTwice(review.Summary) : null;

    protected string? Unchanged => Review is { Changes.Unchanged: > 0 and var count } ? ExportUpdateText.Unchanged(count) : null;

    protected IReadOnlyList<FileImportLeftOutLine> LeftOut => Review is { } review ? FileImportText.LeftOut(review.Summary, Guide) : [];

    protected string? MessagesUpTo => Review?.Changes.DataEndsAtUtc is { } latest
        ? DateFormat.Day(AppState.ToDisplayTime(latest))
        : null;

    /// <summary>Of an export of several files: which of them the chats come from once the new one is applied.</summary>
    protected FileImportParts? Parts => Review is { } review ? FileImportText.Parts(review.Summary, Guide) : null;

    protected string? Rule => Review?.Summary switch
    {
        // Whether a file of a chat replaces it whole or only within the file's own span is the provider's rule.
        { IsSingleChat: true } => Guide?.UpdateRule,
        { Parts.Count: > 0 } => ExportUpdateText.PartRule,
        _ => ExportUpdateText.AccountRule,
    };

    protected bool ChangesNothing => Review is { Changes: { Updated.Count: 0, Added.Count: 0, Removed.Count: 0 } };

    protected async Task ReadAsync(IAuthProvider file)
    {
        if (AppState.Services.DataProvider is not { } provider)
            return;

        Error = null;
        try
        {
            if (await provider.GetNextAuthProvider(file) is FileImportReviewAuthProvider review)
                Review = review;
        }
        // The file step calls itself off and goes on from there.
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (SignInErrorText.Describe(ex, ProviderName, Guide) is { } message)
        {
            Log.Warning(ex, "A new export was turned down");
            Error = message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Reading a new export failed");
            Error = ExportUpdateText.ReadFailed;
        }

        await StateHasChangedSafeAsync();
    }

    protected async Task ApplyAsync()
    {
        if (Review is not { } review || AppState.Services.DataProvider is not { } provider || IsApplying)
            return;

        IsApplying = true;
        Error = null;
        try
        {
            var applied = await provider.GetNextAuthProvider(review with { Apply = true });
            if (applied is FileImportedAuthProvider { Changes: { } changes })
            {
                if (AppState.Services.CacheService is { } cache)
                    await RemovedConversations.ForgetAsync(cache, changes);

                SessionManager.SaveImport(AppState.SessionId, await provider.GetUserInfo(), changes.DataEndsAtUtc);
            }

            Navigation.NavigateTo(AppRoutes.Dashboard, forceLoad: true);
        }
        catch (Exception ex)
        {
            // A failed apply drops what was read, and the corpus in use stays as it was.
            Log.Error(ex, "Applying a new export failed");
            Review = null;
            IsApplying = false;
            Error = ExportUpdateText.ApplyFailed;
            await StateHasChangedSafeAsync();
        }
    }

    protected async Task CloseAsync()
    {
        if (IsApplying)
            return;

        if (Review is { } review && AppState.Services.DataProvider is { } provider)
        {
            try
            {
                await provider.GetNextAuthProvider(review with { Apply = false });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Dropping a new export that was not applied failed");
            }
        }

        Review = null;
        Error = null;
        await OnClose.InvokeAsync();
    }
}
