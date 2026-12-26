using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class FirstRunSetupDialogTests
{
    [Fact]
    public async Task Continue_WithoutChanges_SavesTheDefaultsAndCompletesTheSetup()
    {
        // Arrange
        var (dialog, appState, sessionManager, navigation) = Open();

        // Act
        await dialog.Continue();

        // Assert
        sessionManager.CompletedFirstSetups.Should().Equal("s1");
        dialog.CompletedCount.Should().Be(1);
        navigation.ForcedReloads.Should().Be(0);
        appState.UserPrincipal.Timezone.Should().Be(TimeZoneInfo.Utc);
        appState.UserPrincipal.RegionalFormatCulture.Should().BeNull();
        StatisticsSettings.Parse(appState.UserPrincipal.StatisticsSettingsJson).DayStartHour
            .Should().Be(StatisticsSettings.Default.DayStartHour);
        appState.UserPrincipal.Settings.Should().Be(UserSettings.Default | UserSettings.SimpleView);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Continue_WritesTheChosenView_WithTheOtherSettings_InOneWrite(bool simple)
    {
        // Arrange
        var (dialog, appState, sessionManager, _) = Open();
        var writes = 0;
        appState.Notifier.StateChanged += (_, topic) => writes += topic == StateTopic.Settings ? 1 : 0;
        dialog.ChooseView(simple);

        // Act
        await dialog.Continue();

        // Assert
        appState.Settings.HasFlag(UserSettings.SimpleView).Should().Be(simple);
        appState.UserPrincipal.Settings.Should().Be(appState.Settings);
        sessionManager.SavedClaims["s1"].Single(claim => claim.Type == CustomClaimTypes.UserSettings).Value
            .Should().Be(appState.Settings.ToClaimValue());
        writes.Should().Be(1);
    }

    [Fact]
    public void TheDialog_OffersTheSimpleView()
    {
        // Arrange & Act
        var (dialog, _, _, _) = Open();

        // Assert
        dialog.ViewShown.Should().BeTrue();
    }

    [Fact]
    public void TheDialog_AsksTheViewInAStepOfItsOwn_AndKeepsTheChoicesOnTheWayBack()
    {
        // Arrange
        var (dialog, _, sessionManager, _) = Open();
        var settingsTitle = dialog.TitleShown;
        dialog.Choose(TimeZoneInfo.Utc.Id, dayStartHour: 6, keepDownloadedData: true, fetchWhoReacted: false);

        // Act
        dialog.GoToTheView();
        var viewTitle = dialog.TitleShown;
        dialog.ChooseView(simple: false);
        dialog.GoBack();

        // Assert
        settingsTitle.Should().Be("Before your first statistics");
        viewTitle.Should().Be("Default statistics view");
        dialog.OnTheViewStep.Should().BeFalse();
        dialog.ViewShown.Should().BeFalse();
        dialog.DayStartHourShown.Should().Be(6);
        sessionManager.CompletedFirstSetups.Should().BeEmpty("neither step saves before the last button");
    }

    [Fact]
    public void TheDialog_OffersNoZonesOfOtherPeriods()
    {
        // Arrange & Act
        var (dialog, _, _, _) = Open();

        // Assert
        dialog.OffersZonePeriods.Should().BeFalse();
    }

    [Fact]
    public async Task Continue_WithChangedChoices_WritesThemToTheClaimsAndTheCircuit()
    {
        // Arrange
        var (dialog, appState, sessionManager, _) = Open();
        var zone = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);
        dialog.Choose(zone.TimeZoneId, dayStartHour: 6, keepDownloadedData: false, fetchWhoReacted: true);

        // Act
        await dialog.Continue();

        // Assert
        appState.UserPrincipal.Timezone!.Id.Should().Be(zone.TimeZoneId);
        appState.UserPrincipal.FindFirst(CustomClaimTypes.Timezone)!.Value.Should().Be(zone.TimeZoneId);
        StatisticsSettings.Parse(appState.UserPrincipal.StatisticsSettingsJson).DayStartHour.Should().Be(6);
        appState.StatisticsSettings.DayStartHour.Should().Be(6);
        appState.Settings.HasFlag(UserSettings.EnableCaching).Should().BeFalse();
        appState.Settings.HasFlag(UserSettings.FetchReactionIdentities).Should().BeTrue();
        appState.UserPrincipal.Settings.Should().Be(appState.Settings);
        sessionManager.SavedClaims.Should().ContainKey("s1");
    }

    [Fact]
    public async Task Continue_WhenTheWriteFails_PutsTheCircuitBack_AndKeepsTheDialogOpenWithTheChoices()
    {
        // Arrange
        var (dialog, appState, sessionManager, _) = Open();
        var settingsBefore = appState.Settings;
        var statisticsSettingsBefore = appState.StatisticsSettings;
        dialog.Choose(TimeZoneInfo.Utc.Id, dayStartHour: 6, keepDownloadedData: false, fetchWhoReacted: true);
        dialog.FailWrites();

        // Act
        await dialog.Continue();

        // Assert
        appState.Settings.Should().Be(settingsBefore);
        appState.StatisticsSettings.Should().BeSameAs(statisticsSettingsBefore);
        dialog.DayStartHourShown.Should().Be(6);
        dialog.Saving.Should().BeFalse();
        dialog.CompletedCount.Should().Be(0);
        sessionManager.CompletedFirstSetups.Should().BeEmpty();
    }

    [Fact]
    public async Task Continue_WithANewRegionalFormat_ReloadsInsteadOfClosing()
    {
        // A circuit fixes its culture when it connects, so the new format needs a fresh one.

        // Arrange
        var (dialog, appState, sessionManager, navigation) = Open();
        dialog.ChooseRegionalFormat("uk-UA");

        // Act
        await dialog.Continue();

        // Assert
        appState.UserPrincipal.RegionalFormatCulture!.Name.Should().Be("uk-UA");
        sessionManager.CompletedFirstSetups.Should().Equal("s1");
        navigation.ForcedReloads.Should().Be(1);
        dialog.CompletedCount.Should().Be(0);
    }

    [Fact]
    public async Task Continue_WithANewZone_ReadsTheProvidersDataInIt_FromTheZoneTheSignInSet()
    {
        // Arrange
        var (dialog, appState, sessionManager, navigation) = Open();
        var provider = new ZoneChangingDataProvider();
        appState.Services.DataProvider = provider;
        var zone = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);
        dialog.Choose(zone.TimeZoneId, dayStartHour: 4, keepDownloadedData: true, fetchWhoReacted: false);

        // Act
        await dialog.Continue();

        // Assert
        provider.ZoneChanges.Should().ContainSingle().Which.Should().Be(TimeZoneInfo.FindSystemTimeZoneById(zone.TimeZoneId));
        sessionManager.SavedImports.Should().BeEmpty();
        navigation.ForcedReloads.Should().Be(0);
        dialog.CompletedCount.Should().Be(1);
    }

    [Fact]
    public async Task Continue_WithTheZoneTheSignInSet_LeavesTheProvidersDataAlone()
    {
        // Arrange
        var (dialog, appState, _, _) = Open();
        var provider = new ZoneChangingDataProvider();
        appState.Services.DataProvider = provider;

        // Act
        await dialog.Continue();

        // Assert
        provider.ZoneChanges.Should().BeEmpty();
    }

    [Fact]
    public async Task Continue_WithDataReadAnewInTheNewZone_ReloadsInsteadOfClosing()
    {
        // Arrange
        var (dialog, appState, sessionManager, navigation) = Open();
        appState.Services.DataProvider = new ZoneChangingDataProvider { Changes = ZoneChangingDataProvider.OneChatRetimed };
        var zone = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);
        dialog.Choose(zone.TimeZoneId, dayStartHour: 4, keepDownloadedData: true, fetchWhoReacted: false);

        // Act
        await dialog.Continue();

        // Assert
        appState.UserPrincipal.Timezone!.Id.Should().Be(zone.TimeZoneId);
        sessionManager.CompletedFirstSetups.Should().Equal("s1");
        sessionManager.SavedImports.Should().ContainKey("s1");
        navigation.ForcedReloads.Should().Be(1);
        dialog.CompletedCount.Should().Be(0);
    }

    private static (TestDialog Dialog, ScopedAppState AppState, RecordingSessionManager SessionManager,
        TestNavigationManager Navigation) Open()
    {
        var appState = TestCircuit.SignedIn(
            new Claim(ClaimTypes.Sid, "s1"),
            new Claim(CustomClaimTypes.UserSettings, UserSettings.Default.ToClaimValue()),
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)));
        appState.SessionId = "s1";
        appState.Settings = UserSettings.Default;
        var sessionManager = new RecordingSessionManager();
        var navigation = new TestNavigationManager();
        var dialog = new TestDialog(appState, sessionManager, navigation);
        dialog.Initialize();
        return (dialog, appState, sessionManager, navigation);
    }

    [Fact]
    public void Loading_ForALiveAccount_OffersBothRows()
    {
        // Arrange
        var (dialog, appState, _, _) = Open();
        appState.Services.DataProvider = new FakeDataProvider();

        // Act & Assert
        dialog.LoadingShown.Should().Be(new LoadingOptions(KeepsDownloadedData: true, FindsWhoReacted: true));
    }

    [Fact]
    public async Task Loading_ForAnImport_IsLeftOut_AndContinueStillCompletesTheSetup()
    {
        // Arrange
        var (dialog, appState, sessionManager, _) = Open();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };

        // Act
        var shown = dialog.LoadingShown;
        await dialog.Continue();

        // Assert
        shown.Any.Should().BeFalse();
        sessionManager.CompletedFirstSetups.Should().Equal("s1");
        dialog.CompletedCount.Should().Be(1);
    }

    private sealed class TestDialog : FirstRunSetupDialogComponent
    {
        public LoadingOptions LoadingShown => Loading;

        public bool ViewShown => IsSimpleView;

        public void ChooseView(bool simple) => IsSimpleView = simple;

        public bool OnTheViewStep => AsksView;

        public string TitleShown => Title;

        public int DayStartHourShown => Choices.DayStartHour;

        public void GoToTheView() => AskView();

        public void GoBack() => BackToSettings();

        public bool OffersZonePeriods => Choices.ZonePeriods is not null;

        public TestDialog(ScopedAppState appState, ISessionManager sessionManager, NavigationManager navigation)
        {
            AppState = appState;
            SessionManager = sessionManager;
            ClaimsWriter = TestCircuit.ClaimsWriter(appState, sessionManager);
            ZoneChange = new SessionZoneChange(sessionManager, appState);
            Navigation = navigation;
            Completed = new EventCallback(null, (Action)(() => CompletedCount++));
        }

        public int CompletedCount { get; private set; }

        public bool Saving => IsSaving;

        public void FailWrites() => ClaimsWriter = TestCircuit.ClaimsWriter(
            AppState, SessionManager, js: new RecordingJsInvoker { CookieFailure = new IOException("circuit gone") });

        public void Initialize() => OnInitialized();

        public Task Continue() => ContinueAsync();

        public void Choose(string timeZoneId, int dayStartHour, bool keepDownloadedData, bool fetchWhoReacted)
        {
            Choices.TimeZoneId = timeZoneId;
            Choices.DayStartHour = dayStartHour;
            KeepDownloadedData = keepDownloadedData;
            FetchWhoReacted = fetchWhoReacted;
        }

        public void ChooseRegionalFormat(string cultureName) => Choices.CultureName = cultureName;
    }
}
