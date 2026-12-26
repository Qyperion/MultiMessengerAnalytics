using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class LoginComponentTests
{
    private const string Telegram = "Telegram";
    private const string TelegramExport = "Telegram export";
    private const string InstagramExport = "Instagram export";
    private const string Instagram = "Instagram";
    private const string MessengerExport = "Messenger export";
    private const string PlainLogin = "http://localhost" + AppRoutes.Login;
    private const string AnotherAccountLogin = "http://localhost" + AppRoutes.LoginWithAnotherAccount;

    [Fact]
    public async Task AnotherAccount_OpensTheProvidersFirstStep_PastTheSavedAccounts()
    {
        // Arrange
        var (login, sessions, locator, _, _) = LoginPage(AnotherAccountLogin);

        // Act
        login.Initialize();
        var offeredBeforeTheStep = login.OffersSaved;
        var openingBeforeTheStep = login.IsOpening;
        await login.AfterFirstRender();

        // Assert
        offeredBeforeTheStep.Should().BeFalse();
        openingBeforeTheStep.Should().BeTrue();
        login.Step.Should().BeOfType<PhoneAuthProvider>();
        login.IsOpening.Should().BeFalse();
        login.OffersSaved.Should().BeFalse();
        var pending = sessions.Sessions.Should().ContainSingle(session => session.IsPending).Subject;
        pending.ProviderName.Should().Be(Telegram);
        locator.Located.Should().Equal((pending.SessionId, Telegram));
    }

    [Fact]
    public async Task ThePlainLoginPage_OffersTheSavedAccounts_AndOpensNoStep()
    {
        // Arrange
        var (login, sessions, locator, _, _) = LoginPage(PlainLogin);

        // Act
        login.Initialize();
        await login.AfterFirstRender();

        // Assert
        login.OffersSaved.Should().BeTrue();
        login.IsOpening.Should().BeFalse();
        login.Step.Should().BeNull();
        login.Title.Should().Be("Sign in");
        sessions.Sessions.Should().NotContain(session => session.IsPending);
        locator.Located.Should().BeEmpty();
    }

    [Fact]
    public async Task BackFromTheFirstStep_DropsTheNewSignIn_AndShowsThePlainLoginPage()
    {
        // Arrange
        var (login, sessions, _, navigation, _) = LoginPage(AnotherAccountLogin);
        login.Initialize();
        await login.AfterFirstRender();
        var pendingSessionId = sessions.Sessions.Single(session => session.IsPending).SessionId;

        // Act
        await login.Back();

        // Assert
        sessions.DeletedSessions.Should().Equal(pendingSessionId);
        login.Step.Should().BeNull();
        login.OffersSaved.Should().BeTrue();
        navigation.Visits.Should().Equal((AppRoutes.Login, false));
        navigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public async Task AnotherAccount_WithSeveralProviders_OffersTheProvidersWithoutTheSavedAccounts()
    {
        // Arrange
        var (login, sessions, locator, _, _) = LoginPage(AnotherAccountLogin, Telegram, "Signal export");

        // Act
        login.Initialize();
        await login.AfterFirstRender();

        // Assert
        login.IsOpening.Should().BeFalse();
        login.OffersSaved.Should().BeFalse();
        login.Step.Should().BeNull();
        sessions.Sessions.Should().NotContain(session => session.IsPending);
        locator.Located.Should().BeEmpty();
    }

    [Fact]
    public async Task BackFromTheListOfMessengers_ShowsTheSavedAccounts_AndDeletesNothing()
    {
        // Arrange
        var (login, sessions, _, navigation, _) = LoginPage(AnotherAccountLogin, Telegram, TelegramExport, InstagramExport);
        login.Initialize();
        var offeredBack = login.OffersTheWayBack;

        // Act
        await login.Back();

        // Assert
        offeredBack.Should().BeTrue();
        login.OffersSaved.Should().BeTrue();
        login.OffersTheWayBack.Should().BeFalse();
        sessions.DeletedSessions.Should().BeEmpty();
        navigation.Visits.Should().Equal((AppRoutes.Login, false));
    }

    [Fact]
    public void WithTheExportBesideTheAccountSignIn_ThePageSpeaksOfBothWays()
    {
        // Arrange
        var (alone, _, _, _, _) = LoginPage(PlainLogin);
        var (both, _, _, _, _) = LoginPage(PlainLogin, Telegram, TelegramExport);

        // Act & Assert
        alone.SpeaksOfFileImport.Should().BeFalse();
        alone.ApiIdProvider.Should().BeNull();
        both.SpeaksOfFileImport.Should().BeTrue();
        both.ApiIdProvider.Should().Be(Telegram);
    }

    [Fact]
    public void WhatTheAppConnectsTo_IsTrueOfTheWaysInOnOffer()
    {
        // Arrange
        var (exportsOnly, _, _, _, _) = LoginPage(PlainLogin, TelegramExport, InstagramExport);
        var (both, _, _, _, _) = LoginPage(PlainLogin, Telegram, TelegramExport);
        var (accountOnly, _, _, _, _) = LoginPage(PlainLogin, Telegram);

        // Act & Assert
        exportsOnly.ConnectsTo.Should().Be(
            "The app connects to no website or server: your export is read from a file on this computer and stored encrypted.");
        both.ConnectsTo.Should().Be(
            "The app connects to no website or server except the servers of Telegram — and only when you sign in there " +
            "with your account. An export is read from a file on this computer, with no connection at all. Either way the messages are stored encrypted.");
        accountOnly.ConnectsTo.Should().Be(
            "The app connects to no website or server except the servers of Telegram: messages are downloaded straight " +
            "to this computer and stored encrypted.");
    }

    [Fact]
    public void WithOneMessenger_ItsWaysAreOfferedAtOnce_BesideTheSavedAccounts()
    {
        // Arrange
        var (login, _, _, _, _) = LoginPage(PlainLogin, Telegram, TelegramExport);

        // Act
        login.Initialize();

        // Assert
        login.Ways.Should().Equal(Telegram, TelegramExport);
        login.OffersSaved.Should().BeTrue();
        login.OffersApiId.Should().BeTrue();
        login.Title.Should().Be("Sign in");
        login.InsideMessenger.Should().BeNull();
    }

    [Fact]
    public void WithSeveralMessengers_TheMessengersComeFirst_BesideTheSavedAccounts()
    {
        // Arrange
        var (login, _, _, _, _) = LoginPage(PlainLogin, Telegram, TelegramExport, InstagramExport);

        // Act
        login.Initialize();

        // Assert
        login.MessengerNames.Should().Equal(Telegram, Instagram);
        login.Ways.Should().BeEmpty();
        login.OffersSaved.Should().BeTrue();
        login.OffersApiId.Should().BeFalse("the fields belong to the sign-in of one messenger");
        login.Title.Should().Be("Sign in");
    }

    [Fact]
    public void OpeningAMessenger_ShowsItsWays_InPlaceOfTheSavedAccounts_AndClosingItGoesBack()
    {
        // Arrange
        var (login, _, _, _, _) = LoginPage(PlainLogin, Telegram, TelegramExport, InstagramExport);
        login.Initialize();

        // Act
        login.Open(Telegram);
        var (waysInside, titleInside, savedInside, apiIdInside, apiIdProviderInside) =
            (login.Ways, login.Title, login.OffersSaved, login.OffersApiId, login.ApiIdProvider);
        login.CloseIt();

        // Assert
        waysInside.Should().Equal(Telegram, TelegramExport);
        titleInside.Should().Be(Telegram);
        savedInside.Should().BeFalse();
        apiIdInside.Should().BeTrue();
        apiIdProviderInside.Should().Be(Telegram);
        login.Ways.Should().BeEmpty();
        login.Title.Should().Be("Sign in");
        login.OffersSaved.Should().BeTrue();
    }

    [Fact]
    public async Task BackFromTheFileStep_ReturnsToTheMessengerItWasChosenIn()
    {
        // Arrange
        var page = LoginPage(PlainLogin, Telegram, TelegramExport, InstagramExport);
        page.DataProvider.NextAuthProviderHandler = _ => Task.FromResult<IAuthProvider?>(new FileImportAuthProvider());
        page.Login.Initialize();
        page.Login.Open(Telegram);
        await page.Login.Select(TelegramExport);

        // Act
        var titleOfTheStep = page.Login.Title;
        await page.Login.Back();

        // Assert
        titleOfTheStep.Should().Be("Import an export");
        page.Login.Step.Should().BeNull();
        page.Login.Title.Should().Be(Telegram);
        page.Login.Ways.Should().Equal(Telegram, TelegramExport);
    }

    [Fact]
    public async Task BackFromTheFileStepOfAMessengerWithOneWay_ReturnsToTheMessengers()
    {
        // Arrange
        var page = LoginPage(PlainLogin, Telegram, TelegramExport, InstagramExport);
        page.DataProvider.NextAuthProviderHandler = _ => Task.FromResult<IAuthProvider?>(new FileImportAuthProvider());
        page.Login.Initialize();
        await page.Login.Select(InstagramExport);

        // Act
        await page.Login.Back();

        // Assert
        page.Login.Ways.Should().BeEmpty();
        page.Login.MessengerNames.Should().Equal(Telegram, Instagram);
        page.Login.OffersSaved.Should().BeTrue();
    }

    [Fact]
    public async Task ChoosingTheExport_OpensTheFileStep()
    {
        // Arrange
        var (login, sessions, locator, _) = ImportPage(_ => Task.FromResult<IAuthProvider?>(null));

        // Act
        await login.Select(TelegramExport);

        // Assert
        login.Step.Should().BeOfType<FileImportAuthProvider>().Which.Content.Should().BeNull();
        login.Title.Should().Be("Import an export");
        var pending = sessions.Sessions.Should().ContainSingle(session => session.IsPending).Subject;
        locator.Located.Should().Equal((pending.SessionId, TelegramExport));
    }

    [Fact]
    public async Task AFileTheProviderTurnsDown_LeavesTheUserOnTheFileStep_WithTheReason()
    {
        // Arrange
        var (login, sessions, _, navigation) = ImportPage(
            _ => throw new FileImportRejectedException(FileImportRejection.UnknownContent, "Not a Telegram export."));
        await login.Select(TelegramExport);

        // Act
        await login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        login.Step.Should().BeOfType<FileImportAuthProvider>();
        login.Error.Should().Be("This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.");
        sessions.Sessions.Should().ContainSingle(session => session.IsPending);
        sessions.FinalizedLogins.Should().BeEmpty();
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task ACanceledImport_ShowsNoError_AndGoingBackDropsTheSignIn()
    {
        // Arrange
        var (login, sessions, _, _) = ImportPage(_ => throw new OperationCanceledException("The upload was canceled."));
        await login.Select(TelegramExport);
        var pendingSessionId = sessions.Sessions.Single(session => session.IsPending).SessionId;

        // Act
        await login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });
        var errorAfterCancel = login.Error;
        var stepAfterCancel = login.Step;
        await login.Back();

        // Assert
        errorAfterCancel.Should().BeNull();
        stepAfterCancel.Should().BeOfType<FileImportAuthProvider>();
        sessions.DeletedSessions.Should().Equal(pendingSessionId);
        login.Step.Should().BeNull();
    }

    [Fact]
    public async Task AnImportedFile_ShowsWhatWasTaken_AndSignsInOnlyWhenTheUserGoesOn()
    {
        // Arrange
        var latestMessage = new DateTime(2026, 11, 16, 9, 30, 0, DateTimeKind.Utc);
        var imported = new FileImportedAuthProvider(
            new FileImportSummary { PrivateChats = 3, Messages = 250, LatestMessageDate = latestMessage });
        var (login, sessions, _, navigation) = ImportPage(_ => Task.FromResult<IAuthProvider?>(imported));
        await login.Select(TelegramExport);
        var pendingSessionId = sessions.Sessions.Single(session => session.IsPending).SessionId;

        // Act
        await login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });
        var stepAfterImport = login.Step;
        var signedInAfterImport = sessions.FinalizedLogins.Count;
        await login.ProceedWith(imported);

        // Assert
        stepAfterImport.Should().BeSameAs(imported);
        signedInAfterImport.Should().Be(0);
        sessions.FinalizedLogins.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { SessionId = pendingSessionId, DataEndsAtUtc = latestMessage }, options => options.ExcludingMissingMembers());
        navigation.Visits.Should().Equal((AppRoutes.Dashboard, true));
    }

    [Fact]
    public async Task AFileThatDoesNotTellItsOwner_AsksForIt_AndSignsInOnlyAfterTheImportIsShown()
    {
        // Arrange
        var question = new FileImportOwnerAuthProvider([new FileImportAuthor("1001", "Olive Owner", 3, 1)]);
        var (login, sessions, _, _) = ImportPage(_ => Task.FromResult<IAuthProvider?>(question));
        await login.Select(TelegramExport);

        // Act
        await login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });
        var askedStep = login.Step;
        var askedTitle = login.Title;
        await login.ProceedWith(question with { OwnerUserId = "1001" });

        // Assert
        askedStep.Should().BeSameAs(question);
        askedTitle.Should().Be("Import an export");
        login.Step.Should().BeNull("the fake provider ends the sign-in on any later step");
        sessions.FinalizedLogins.Should().ContainSingle();
    }

    [Fact]
    public async Task TheOtherPartOfAnExport_IsAddedFromTheSummary_AppliedAtOnce_AndItsFileStepGoesBackToTheSummary()
    {
        // Arrange
        var export = new ExportInTwoParts();
        var (login, sessions) = await export.ImportFirstPartAsync();

        // Act
        login.Add(ExportInTwoParts.SecondPart);
        var stepOfThePart = login.Step;
        var partAsked = login.Adding;
        login.BackToTheSummary();
        var stepAfterBack = login.Step;
        login.Add(ExportInTwoParts.SecondPart);
        await login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        stepOfThePart.Should().BeOfType<FileImportAuthProvider>().Which.Content.Should().BeNull();
        partAsked.Should().BeSameAs(ExportInTwoParts.SecondPart);
        stepAfterBack.Should().BeSameAs(export.First);
        export.Applied.Should().Be(1, "nobody has looked at the first part yet, so there is nothing to review");
        login.Step.Should().BeSameAs(export.Both);
        login.Adding.Should().BeNull();
        sessions.FinalizedLogins.Should().BeEmpty("the sign-in ends only when the user goes on from the summary");
    }

    [Fact]
    public async Task GoingBackFromAPartThatIsAlreadyIn_StaysOnTheSummaryOfBoth()
    {
        // Arrange
        var export = new ExportInTwoParts();
        var (login, _) = await export.ImportFirstPartAsync();
        login.Add(ExportInTwoParts.SecondPart);

        // Act: the file step goes back once its import has ended, and a cancel during the joining does not stop it.
        await login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });
        login.BackToTheSummary();

        // Assert
        login.Step.Should().BeSameAs(export.Both);
        login.Adding.Should().BeNull();
    }

    private sealed class ExportInTwoParts
    {
        public static FileImportWay SecondPart { get; } =
            new MessengerConversationProviderInfo().ImportGuide.Ways.Single(way => way.Part == MessengerExportParts.SecureStorage);

        public FileImportedAuthProvider First { get; } =
            new(new FileImportSummary { PrivateChats = 25, Parts = [MessengerExportParts.Export] });

        public FileImportedAuthProvider Both { get; } =
            new(new FileImportSummary { PrivateChats = 26, Parts = [MessengerExportParts.Export, MessengerExportParts.SecureStorage], JoinedChats = 1 });

        public int Applied { get; private set; }

        public async Task<(TestLogin Login, RecordingSessionManager Sessions)> ImportFirstPartAsync()
        {
            var files = 0;
            var page = LoginPage(PlainLogin, Telegram, MessengerExport);
            page.DataProvider.NextAuthProviderHandler = step => Task.FromResult<IAuthProvider?>(step switch
            {
                null => new FileImportAuthProvider(),
                FileImportAuthProvider => ++files == 1 ? First : new FileImportReviewAuthProvider(new ConversationChanges(), Both.Summary),
                FileImportReviewAuthProvider { Apply: true } => Apply(),
                _ => null,
            });
            await page.Login.Select(MessengerExport);
            await page.Login.ProceedWith(new FileImportAuthProvider { Content = Stream.Null });
            return (page.Login, page.Sessions);
        }

        private FileImportedAuthProvider Apply()
        {
            Applied++;
            return Both;
        }
    }

    private static (TestLogin Login, RecordingSessionManager Sessions, RecordingLocator Locator, TestNavigationManager Navigation) ImportPage(
        Func<FileImportAuthProvider, Task<IAuthProvider?>> import)
    {
        var page = LoginPage(PlainLogin, Telegram, TelegramExport);
        page.DataProvider.NextAuthProviderHandler = step => step switch
        {
            null => Task.FromResult<IAuthProvider?>(new FileImportAuthProvider()),
            FileImportAuthProvider file => import(file),
            _ => Task.FromResult<IAuthProvider?>(null),
        };
        page.DataProvider.UserInfoHandler = _ => Task.FromResult(new DtoUser { Id = "1001", FirstName = "Olive" });
        page.Login.Initialize();
        return (page.Login, page.Sessions, page.Locator, page.Navigation);
    }

    private static (TestLogin Login, RecordingSessionManager Sessions, RecordingLocator Locator, TestNavigationManager Navigation, FakeDataProvider DataProvider) LoginPage(
        string uri, params string[] providers)
    {
        var sessions = new RecordingSessionManager();
        sessions.Sessions.Add(new SessionInfo { SessionId = "saved", ProviderName = Telegram, AccountName = "Остап" });
        var navigation = new TestNavigationManager(uri);
        var jsInvoker = new RecordingJsInvoker();
        var accountSession = new AccountSession(sessions, new SignInToken(jsInvoker, new RecordingAuthTokenStore()), navigation);
        var dataProvider = new FakeDataProvider
        {
            NextAuthProviderHandler = step => Task.FromResult<IAuthProvider?>(step is null ? new PhoneAuthProvider(null) : null),
        };
        var locator = new RecordingLocator(dataProvider);
        IReadOnlyCollection<IConversationProviderInfo> providerInfos = (providers.Length == 0 ? [Telegram] : providers)
            .Select(name => new ProviderInfo(name))
            .ToList();
        return (new TestLogin(sessions, accountSession, locator, providerInfos, jsInvoker, navigation), sessions, locator, navigation, dataProvider);
    }

    private sealed class TestLogin : LoginComponent
    {
        public TestLogin(
            ISessionManager sessions,
            AccountSession accountSession,
            IDataProviderLocator locator,
            IReadOnlyCollection<IConversationProviderInfo> providerInfos,
            IJSInvoker jsInvoker,
            TestNavigationManager navigation)
        {
            SessionManager = sessions;
            AccountSession = accountSession;
            DataProviderLocator = locator;
            ConversationProviderInfos = providerInfos;
            Progress = new SignInProgress();
            JsInvoker = jsInvoker;
            Navigation = navigation;
        }

        public bool OffersSaved => OffersSavedAccounts;

        public bool OffersTheWayBack => AsksForAnotherAccount;

        public bool IsOpening => IsOpeningAnotherAccount;

        public IAuthProvider? Step => CurrentAuthProvider;

        public void Initialize() => OnInitialized();

        public Task AfterFirstRender() => OnAfterRenderAsync(firstRender: true);

        public Task Back() => BackToStart();

        public string? Error => StepError;

        public string Title => StepTitle;

        public bool SpeaksOfFileImport => OffersFileImport;

        public string ConnectsTo => WhatTheAppConnectsTo;

        public string? ApiIdProvider => OwnApiIdProviderName;

        public bool OffersApiId => OffersOwnApiId;

        public IEnumerable<string> MessengerNames => Messengers.Select(messenger => messenger.Name);

        public IReadOnlyList<string> Ways => [.. ShownWays.Select(way => way.ProviderName)];

        public string? InsideMessenger => OpenedMessenger?.Name;

        public void Open(string messenger) => OpenMessenger(Messengers.Single(candidate => candidate.Name == messenger));

        public void CloseIt() => CloseMessenger();

        public Task Select(string providerName) => SelectDataProvider(providerName);

        public Task ProceedWith(IAuthProvider step) => Proceed(step);

        public FileImportWay? Adding => AddedPart;

        public void Add(FileImportWay part) => AddPart(part);

        public void BackToTheSummary() => BackToSummary();
    }

    private sealed class RecordingLocator(IDataProvider dataProvider) : IDataProviderLocator
    {
        public List<(string SessionId, string ProviderName)> Located { get; } = [];

        public Task<IDataProvider> Locate(
            string sessionId,
            string providerName,
            bool shouldBeAuthorized = true,
            ApiCredentials? ownApiCredentials = null,
            CancellationToken cancellationToken = default)
        {
            Located.Add((sessionId, providerName));
            return Task.FromResult(dataProvider);
        }
    }

    private sealed record ProviderInfo(string ProviderName) : IConversationProviderInfo
    {
        public string MessengerName => ProviderName switch
        {
            TelegramExport => Telegram,
            InstagramExport => Instagram,
            MessengerExport => "Facebook Messenger",
            _ => ProviderName,
        };

        public string ImageSrc => string.Empty;
        public string SignInTitle => string.Empty;
        public string SignInHint => string.Empty;
        public bool AcceptsOwnApiCredentials => ProviderName == Telegram;
        public bool ImportsFile => ProviderName is TelegramExport or InstagramExport or MessengerExport;

        public FileImportGuide? ImportGuide => ProviderName switch
        {
            MessengerExport => new MessengerConversationProviderInfo().ImportGuide,
            _ when ImportsFile => new TelegramExportConversationProviderInfo().ImportGuide,
            _ => null,
        };
    }
}
