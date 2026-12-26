using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class LoginComponent : BasicComponent
{
    [Inject]
    protected IDataProviderLocator DataProviderLocator { get; set; } = default!;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    protected AccountSession AccountSession { get; set; } = default!;

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    [Inject]
    protected SignInProgress Progress { get; set; } = default!;

    protected OwnApiIdInput OwnApiId => Progress.OwnApiId;

    protected OwnApiIdFields? OwnApiIdFields { get; set; }

    protected IReadOnlyList<SignInMessenger> Messengers => _messengers ??= SignInMessenger.Of(ConversationProviderInfos);

    /// <summary>The messenger the user went into; null on the list of messengers and when there is only one.</summary>
    protected SignInMessenger? OpenedMessenger => Messengers.Count > 1
        ? Messengers.FirstOrDefault(messenger => messenger.Name == Progress.MessengerName)
        : null;

    // The only messenger there is needs no choosing.
    private SignInMessenger? ShownMessenger => OpenedMessenger ?? (Messengers is [var only] ? only : null);

    protected IReadOnlyList<IConversationProviderInfo> ShownWays => ShownMessenger?.Ways ?? [];

    protected bool OffersOwnApiId => ShownWays.Any(way => way.AcceptsOwnApiCredentials);

    protected bool OffersFileImport => ConversationProviderInfos.Any(info => info.ImportsFile);

    /// <summary>Follows "Your data stays on this computer.": true of every way in on offer.</summary>
    protected string WhatTheAppConnectsTo => DownloadedFrom switch
    {
        null => "The app connects to no website or server: your export is read from a file on this computer and stored encrypted.",
        { } messengers when OffersFileImport =>
            $"The app connects to no website or server except the servers of {messengers} — and only when you sign in there " +
            "with your account. An export is read from a file on this computer, with no connection at all. Either way the messages are stored encrypted.",
        { } messengers =>
            $"The app connects to no website or server except the servers of {messengers}: messages are downloaded straight " +
            "to this computer and stored encrypted.",
    };

    /// <summary>The messengers messages are downloaded from; null when every way in is a file.</summary>
    private string? DownloadedFrom => Messengers.Where(messenger => messenger.Ways.Any(way => !way.ImportsFile))
        .Select(messenger => messenger.Name).ToList() is { Count: > 0 } names
        ? TextList.JoinWithAnd(names)
        : null;

    /// <summary>Of the provider being signed in to; null unless it imports a file.</summary>
    protected FileImportGuide? ImportGuide => ConversationProviderInfos.ImportGuideOf(PendingSession?.ProviderName);

    // Beside another way in, the fields say whose sign-in they belong to.
    protected string? OwnApiIdProviderName => ShownWays.Count > 1
        ? ShownWays.FirstOrDefault(way => way.AcceptsOwnApiCredentials)?.ProviderName
        : null;

    protected SessionInfo? PendingSession
    {
        get => Progress.PendingSession;
        private set => Progress.PendingSession = value;
    }

    protected IDataProvider? CurrentDataProvider
    {
        get => Progress.DataProvider;
        set => Progress.DataProvider = value;
    }

    /// <summary>The session's own services know the provider only once the sign-in ends.</summary>
    protected string SigningInMessenger => CurrentDataProvider?.Profile.MessengerName ?? ProviderProfile.UnnamedMessenger;

    protected IAuthProvider? CurrentAuthProvider
    {
        get => Progress.Step;
        set => Progress.Step = value;
    }

    protected string? StepError { get; set; }

    /// <summary>The part of an export the file step asks for once another part is in.</summary>
    protected FileImportWay? AddedPart
    {
        get => Progress.AddedPart;
        private set => Progress.AddedPart = value;
    }

    protected bool IsResending { get; private set; }

    protected int? CurrentStep => CurrentAuthProvider switch
    {
        PhoneAuthProvider => 0,
        PhoneCodeAuthProvider => 1,
        PasswordAuthProvider => 2,
        _ => null,
    };

    protected string StepTitle => CurrentAuthProvider switch
    {
        FileImportAuthProvider or FileImportOwnerAuthProvider or FileImportedAuthProvider => FileImportGuide.SignInTitle,
        null when CurrentDataProvider is null && OpenedMessenger is { } messenger => messenger.Name,
        _ => "Sign in",
    };

    /// <summary>Set by "Sign in with another account": the page skips the saved accounts until the user goes back to
    /// them and, with one provider, opens its first step.</summary>
    protected bool AsksForAnotherAccount { get; private set; }

    private IReadOnlyList<SignInMessenger>? _messengers;

    // The list itself shows nothing while there is no account to continue as.
    protected bool OffersSavedAccounts => !AsksForAnotherAccount && OpenedMessenger is null;

    protected bool IsOpeningAnotherAccount { get; private set; }

    private string? SingleProviderName => ConversationProviderInfos.Count == 1 ? ConversationProviderInfos.First().ProviderName : null;

    protected override void OnInitialized()
    {
        AsksForAnotherAccount = AppRoutes.AsksForAnotherAccount(Navigation.Uri);
        IsOpeningAnotherAccount = AsksForAnotherAccount && CurrentDataProvider is null && SingleProviderName is not null;
    }

    // Needs the browser's time zone and a live circuit, so it runs once interactive, not during the prerender.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || !IsOpeningAnotherAccount || SingleProviderName is not { } providerName)
            return;

        try
        {
            await SelectDataProvider(providerName);
        }
        finally
        {
            IsOpeningAnotherAccount = false;
            await StateHasChangedSafeAsync();
        }
    }

    protected void OpenMessenger(SignInMessenger messenger) => Progress.MessengerName = messenger.Name;

    protected void CloseMessenger() => Progress.MessengerName = null;

    protected async Task SelectDataProvider(string dataProviderName)
    {
        ApiCredentials? ownApiCredentials = null;
        if (AcceptsOwnApiCredentials(dataProviderName))
        {
            var check = OwnApiId.Check();
            if (!check.IsValid)
            {
                OwnApiIdFields?.ShowProblems(check);
                return;
            }

            ownApiCredentials = check.Credentials;
        }

        try
        {
            var pendingSession = await SessionManager.CreatePendingSession(dataProviderName);
            PendingSession = pendingSession;

            // Activate first: the cache pipeline must derive its AES key from this session during the auth round-trips.
            await AccountSession.ActivateAsync(pendingSession.SessionId, await BrowserTimeZoneAsync());

            var dataProvider = await DataProviderLocator.Locate(
                pendingSession.SessionId, dataProviderName, shouldBeAuthorized: false, ownApiCredentials);
            var authProvider = await dataProvider.GetNextAuthProvider(null);

            CurrentAuthProvider = authProvider;
            CurrentDataProvider = dataProvider;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to select data provider '{DataProviderName}'", dataProviderName);
            await NotifyAsync(SignInErrorText.Describe(ex, dataProviderName, ConversationProviderInfos.ImportGuideOf(dataProviderName)) ?? SignInErrorText.Unexpected, NotificationType.Error);
        }
    }

    protected async Task Proceed(IAuthProvider authProvider)
    {
        if (CurrentDataProvider is not { } dataProvider || PendingSession is not { } pendingSession)
            return;

        StepError = null;
        try
        {
            Log.Debug("Login.Proceed: Starting with {AuthProviderType}", authProvider.GetType().Name);

            var nextAuthProvider = await dataProvider.GetNextAuthProvider(authProvider);
            Log.Debug("Login.Proceed: GetNextAuthProvider returned {NextAuthProviderType}", nextAuthProvider?.GetType().Name ?? "null");

            // Another part of an export comes over the one this sign-in just imported, which nobody has looked at yet:
            // there is nothing to review, and the summary that follows shows what both hold.
            if (nextAuthProvider is FileImportReviewAuthProvider review)
                nextAuthProvider = await dataProvider.GetNextAuthProvider(review with { Apply = true });

            if (nextAuthProvider is FileImportedAuthProvider)
                ForgetAddedPart();

            if (nextAuthProvider is null)
            {
                var user = await dataProvider.GetUserInfo();
                var dataEndsAt = (authProvider as FileImportedAuthProvider)?.Summary.LatestMessageDate;
                await AccountSession.SignInAsync(
                    await SessionManager.FinalizeLogin(pendingSession.SessionId, user, await BrowserTimeZoneAsync(), dataEndsAt));
            }

            CurrentAuthProvider = nextAuthProvider;
        }
        // The user called the step off; the step itself decides where that leads.
        catch (OperationCanceledException)
        {
            Log.Information("Login.Proceed: {AuthProviderType} step was canceled", authProvider.GetType().Name);
        }
        catch (Exception ex) when (SignInErrorText.Describe(ex, pendingSession.ProviderName, ImportGuide) is { } message)
        {
            Log.Warning(ex, "Login.Proceed: {AuthProviderType} step was turned down", authProvider.GetType().Name);
            StepError = message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Login.Proceed failed for {AuthProviderType}", authProvider.GetType().Name);
            await NotifyAsync(SignInErrorText.Unexpected, NotificationType.Error);
        }
    }

    protected void AddPart(FileImportWay part)
    {
        if (CurrentAuthProvider is not FileImportedAuthProvider imported)
            return;

        Progress.ImportedBefore = imported;
        AddedPart = part;
        StepError = null;
        CurrentAuthProvider = new FileImportAuthProvider();
    }

    protected void BackToSummary()
    {
        // Canceled too late: the part is in, and the summary on the page counts it.
        if (Progress.ImportedBefore is not { } summary)
            return;

        CurrentAuthProvider = summary;
        ForgetAddedPart();
        StepError = null;
    }

    protected async Task BackToStart()
    {
        await DiscardPendingSignIn();
        if (AsksForAnotherAccount)
        {
            AsksForAnotherAccount = false;
            Navigation.NavigateTo(AppRoutes.Login, replace: true);
        }
    }

    // The provider's login cannot change the number once a code is out, so a new number starts a new sign-in.
    protected async Task UseAnotherNumber()
    {
        if (PendingSession is not { ProviderName: { } providerName })
            return;

        await DiscardPendingSignIn();
        await SelectDataProvider(providerName);
    }

    protected async Task ResendCode()
    {
        if (IsResending
            || CurrentDataProvider is not { } dataProvider
            || CurrentAuthProvider is not PhoneCodeAuthProvider codeStep
            || PendingSession is not { } pendingSession)
            return;

        IsResending = true;
        StepError = null;
        try
        {
            CurrentAuthProvider = await dataProvider.GetNextAuthProvider(new ResendCodeAuthProvider(codeStep.Phone));
        }
        catch (Exception ex) when (SignInErrorText.Describe(ex, pendingSession.ProviderName, ImportGuide) is { } message)
        {
            Log.Warning(ex, "Login.ResendCode: the provider turned the request down");
            StepError = message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Login.ResendCode failed");
            await NotifyAsync(SignInErrorText.Unexpected, NotificationType.Error);
        }
        finally
        {
            IsResending = false;
        }
    }

    // Deleting the half-made session also closes its provider and drops its cache rows.
    private async Task DiscardPendingSignIn()
    {
        var pendingSession = PendingSession;
        PendingSession = null;
        CurrentDataProvider = null;
        CurrentAuthProvider = null;
        ForgetAddedPart();
        StepError = null;

        if (pendingSession is null)
            return;

        try
        {
            await SessionManager.DeleteSession(pendingSession.SessionId);
            await AccountSession.ForgetSignInAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to discard the pending session {SessionId}", pendingSession.SessionId);
        }
    }

    private void ForgetAddedPart()
    {
        AddedPart = null;
        Progress.ImportedBefore = null;
    }

    private bool AcceptsOwnApiCredentials(string dataProviderName) =>
        ConversationProviderInfos.Any(info => info.ProviderName == dataProviderName && info.AcceptsOwnApiCredentials);
}
