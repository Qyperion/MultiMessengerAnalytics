using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages;

public class SettingsComponentTests
{
    [Fact]
    public async Task OnSelectedTimezoneChanged_InvalidatesStatisticsForNextDialogLoad_AndLeavesALoadInFlightToSeeItItself()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Residency.PublishStatistics("dialog-1", null!);
        appState.Residency.MarkMessagesAssembled("dialog-2");
        appState.Residency.MarkLoadStarted("dialog-1");
        appState.Residency.MarkLoadStarted("dialog-2");
        appState.MarkWorkflowStarted(MainDashboardWorkflow.WorkflowId);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeTimezone(UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id));

        // Assert
        appState.Residency.HasStatistics("dialog-1").Should().BeFalse();
        appState.Residency.HasAssembledMessages("dialog-2").Should().BeTrue();
        appState.Residency.IsLoadStarted("dialog-1").Should().BeFalse();
        appState.Residency.IsLoadStarted("dialog-2").Should().BeTrue();
        appState.IsWorkflowStarted(MainDashboardWorkflow.WorkflowId).Should().BeTrue();
    }

    [Fact]
    public async Task OnSelectedTimezoneChanged_ToTheSavedZone_KeepsTheLoadedDialogs()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)));
        appState.Residency.PublishStatistics("dialog-1", null!);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeTimezone(new UserTimeZone("UTC", TimeZoneInfo.Utc.Id));

        // Assert
        appState.Residency.HasStatistics("dialog-1").Should().BeTrue();
    }

    [Fact]
    public async Task OnSelectedTimezoneChanged_SavesTheZonesId()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        var zone = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeTimezone(zone);

        // Assert
        appState.UserPrincipal.FindFirst(CustomClaimTypes.Timezone)!.Value.Should().Be(zone.TimeZoneId);
        appState.UserPrincipal.Timezone!.Id.Should().Be(zone.TimeZoneId);
    }

    [Fact]
    public async Task SaveZonePeriods_SavesThePeriods_AndInvalidatesStatisticsForNextDialogLoad()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(
            new Claim(ClaimTypes.Sid, "s1"), new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)));
        appState.Residency.PublishStatistics("dialog-1", null!);
        appState.Residency.MarkLoadStarted("dialog-1");
        var provider = new ZoneChangingDataProvider();
        appState.Services.DataProvider = provider;

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeZonePeriods(periods =>
        {
            periods.Add();
            periods.Rows[0].Days = [new DateTime(2019, 9, 1), new DateTime(2021, 6, 30)];
            periods.Rows[0].TimeZoneId = TimeZoneInfo.Utc.Id;
        });

        // Assert
        appState.UserPrincipal.FindFirst(CustomClaimTypes.ZonePeriods)!.Value.Should().Be("2019-09-01..2021-06-30=UTC");
        appState.ZoneTimeline.Periods.Should().Equal(new ZonePeriod(new DateOnly(2019, 9, 1), new DateOnly(2021, 6, 30), TimeZoneInfo.Utc));
        component.Sessions.SavedClaims["s1"].Should().Contain(claim =>
            claim.Type == CustomClaimTypes.ZonePeriods && claim.Value == "2019-09-01..2021-06-30=UTC");
        appState.Residency.HasStatistics("dialog-1").Should().BeFalse();
        appState.Residency.IsLoadStarted("dialog-1").Should().BeFalse();
        provider.ZoneChanges.Should().BeEmpty("a file without zones stays read in the default zone");
    }

    [Fact]
    public async Task SaveZonePeriods_WhileARowOverlapsAnother_SavesNothingAndKeepsTheLoadedDialogs()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)),
            new Claim(CustomClaimTypes.ZonePeriods, "2019-09-01..2021-06-30=UTC"));
        appState.Residency.PublishStatistics("dialog-1", null!);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeZonePeriods(periods =>
        {
            periods.Add();
            periods.Rows[1].Days = [new DateTime(2021, 6, 1), new DateTime(2021, 12, 31)];
            periods.Rows[1].TimeZoneId = TimeZoneInfo.Utc.Id;
        });

        // Assert
        appState.UserPrincipal.FindFirst(CustomClaimTypes.ZonePeriods)!.Value.Should().Be("2019-09-01..2021-06-30=UTC");
        appState.Residency.HasStatistics("dialog-1").Should().BeTrue();
        component.PeriodProblems.Should().HaveCount(2);
        component.PeriodProblems[0].Should().BeNull();
        component.PeriodProblems[1].Should().StartWith("Overlaps ");
    }

    [Fact]
    public async Task SaveZonePeriods_WithTheSavedPeriods_KeepsTheLoadedDialogs()
    {
        // Arrange — a row still without its zone changes nothing that is saved.
        var appState = TestCircuit.SignedIn(
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)),
            new Claim(CustomClaimTypes.ZonePeriods, "2019-09-01..2021-06-30=UTC"));
        appState.Residency.PublishStatistics("dialog-1", null!);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeZonePeriods(periods =>
        {
            periods.Add();
            periods.Rows[1].Days = [new DateTime(2023, 7, 10), new DateTime(2023, 7, 24)];
        });

        // Assert
        appState.Residency.HasStatistics("dialog-1").Should().BeTrue();
    }

    [Fact]
    public async Task SaveZonePeriods_AfterTheLastPeriodIsRemoved_RemovesThePreference()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)),
            new Claim(CustomClaimTypes.ZonePeriods, "2019-09-01..2021-06-30=UTC"));
        appState.Residency.PublishStatistics("dialog-1", null!);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeZonePeriods(periods => periods.Remove(periods.Rows[0]));

        // Assert
        appState.UserPrincipal.FindFirst(CustomClaimTypes.ZonePeriods).Should().BeNull();
        appState.ZoneTimeline.Periods.Should().BeEmpty();
        appState.Residency.HasStatistics("dialog-1").Should().BeFalse();
    }

    [Fact]
    public async Task OnSelectedTimezoneChanged_ReadsTheProvidersDataInTheNewZone_FromTheOldOne()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)));
        var provider = new ZoneChangingDataProvider();
        appState.Services.DataProvider = provider;
        var zone = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeTimezone(zone);

        // Assert
        provider.ZoneChanges.Should().ContainSingle().Which.Should().Be(TimeZoneInfo.FindSystemTimeZoneById(zone.TimeZoneId));
        component.Sessions.SavedImports.Should().BeEmpty("nothing the provider keeps changed");
    }

    [Fact]
    public async Task OnSelectedTimezoneChanged_ToTheSavedZone_LeavesTheProvidersDataAlone()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)));
        var provider = new ZoneChangingDataProvider();
        appState.Services.DataProvider = provider;

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.ChangeTimezone(new UserTimeZone("UTC", TimeZoneInfo.Utc.Id));

        // Assert
        provider.ZoneChanges.Should().BeEmpty();
    }

    [Fact]
    public async Task OnSelectedTimezoneChanged_DataReadAnew_SavesItsEndAndReloads()
    {
        // The chat lists hold the old ids and times, which only a fresh circuit reads anew.

        // Arrange
        var appState = TestCircuit.SignedIn(
            new Claim(ClaimTypes.Sid, "s1"), new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.Utc)));
        appState.SessionId = "s1";
        appState.Services.DataProvider = new ZoneChangingDataProvider { Changes = ZoneChangingDataProvider.OneChatRetimed };
        var zone = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);
        var navigation = new TestNavigationManager();

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);
        component.SetNavigation(navigation);

        // Act
        await component.ChangeTimezone(zone);

        // Assert
        appState.UserPrincipal.Timezone!.Id.Should().Be(zone.TimeZoneId);
        component.Sessions.SavedImports["s1"].DataEndsAt.Should().Be(ZoneChangingDataProvider.OneChatRetimed.DataEndsAtUtc);
        navigation.ForcedReloads.Should().Be(1);
    }

    [Fact]
    public async Task OnSelectedRegionalFormatChanged_WritesCultureClaimToPrincipal()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);
        component.SetNavigation(new TestNavigationManager());

        // Act
        await component.ChangeRegionalFormat(new RegionalFormatOption("German (Germany)", "de-DE"));

        // Assert
        appState.UserPrincipal.RegionalFormatCulture.Should().NotBeNull();
        appState.UserPrincipal.RegionalFormatCulture!.Name.Should().Be("de-DE");
    }

    [Fact]
    public async Task OnSelectedRegionalFormatChanged_SystemDefault_ClearsCultureClaim()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.RegionalFormat, "de-DE"));

        var component = new TestSettingsComponent();
        component.SetDependencies(appState);
        component.SetNavigation(new TestNavigationManager());

        // Act
        await component.ChangeRegionalFormat(new RegionalFormatOption("System default", string.Empty));

        // Assert
        appState.UserPrincipal.RegionalFormatCulture.Should().BeNull();
    }

    [Fact]
    public async Task ResetLoadingAppearanceAndAdvanced_ResetsTheCardSwitches_AndKeepsWhatOtherPagesRemember()
    {
        // Arrange
        const UserSettings remembered = UserSettings.CollapsePeriodTimeline | UserSettings.StayOnFinishedGlobalRun |
                                        UserSettings.ShowCommonWords | UserSettings.HideGlobalStartOnHome;
        var appState = TestCircuit.SignedIn();
        appState.Settings = (UserSettings.Default & ~(UserSettings.CachePhotos | UserSettings.ShowDiagnostics)) |
                            UserSettings.ShowDebugTab | UserSettings.FetchReactionIdentities | remembered;
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.Reset();

        // Assert
        appState.Settings.Should().Be(UserSettings.Default | remembered);
    }

    [Fact]
    public async Task ResetLoadingAppearanceAndAdvanced_TurnsTheLoadingExtrasOff_AndDiagnosticsBackOn()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = (UserSettings.Default & ~UserSettings.ShowDiagnostics) | UserSettings.ShowLoadingExtras;
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.Reset();

        // Assert
        appState.Settings.HasFlag(UserSettings.ShowLoadingExtras).Should().BeFalse();
        appState.Settings.HasFlag(UserSettings.ShowDiagnostics).Should().BeTrue();
    }

    [Fact]
    public async Task ResetLoadingAppearanceAndAdvanced_HandsTheSwitchesTheirResetValues()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);
        await component.Toggle(UserSettings.ShowLoadingExtras, true);
        await component.Toggle(UserSettings.ShowDebugTab, true);

        // Act
        await component.Reset();

        // Assert
        component.SwitchValue(UserSettings.ShowLoadingExtras).Should().BeFalse();
        component.SwitchValue(UserSettings.ShowDebugTab).Should().BeFalse();
    }

    [Fact]
    public void CacheParts_GiveEveryKeptPartOneSwitch()
    {
        // Arrange
        var component = new TestSettingsComponent();
        component.SetDependencies(TestCircuit.SignedIn());

        // Act
        var flags = component.CachePartFlags;

        // Assert
        flags.Should().OnlyHaveUniqueItems();
        flags.Aggregate((all, flag) => all | flag).Should().Be(UserSettings.CacheEverything & ~UserSettings.EnableCaching);
    }

    [Fact]
    public void CacheParts_NameTheSessionsMessengerAsWhereTheDataComesFrom()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Services.DataProvider = new FakeDataProvider { MessengerName = "Signal" };
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        var texts = component.CachePartTexts;

        // Assert
        texts.Should().Contain("Your name, username and phone on Home. Off: asked from Signal at every start.");
        texts.Should().NotContain(text => text.Contains("Telegram"));
    }

    [Fact]
    public void ALiveAccount_KeepsEveryLoadingOptionAndTheFullResetText()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Services.DataProvider = new FakeDataProvider { MessengerName = "Telegram" };
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act & Assert
        component.LoadingShown.Should().Be(new LoadingOptions(KeepsDownloadedData: true, FindsWhoReacted: true, "Telegram"));
        component.ResetButton.Should().Be("Reset loading, appearance and advanced options");
        component.ResetText.Should().Be(
            "Turns “Keep downloaded data on this computer” and every part it keeps and “Show diagnostics” back on, and " +
            "“Find out who reacted in groups”, “Loading page extras” and “Show Debug tab on the statistics page” off. Time " +
            "zone, regional format, statistics view and statistics settings stay.");
        component.DiagnosticsText.Should().Be(
            "Adds Diagnostics to the menu: Telegram API calls, background workflows and the raw cache — for troubleshooting.");
    }

    [Fact]
    public void AnImport_OffersNoLoadingOptionAndNamesOnlyWhatTheResetTouches()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act & Assert
        component.LoadingShown.Any.Should().BeFalse();
        component.ResetButton.Should().Be("Reset appearance and advanced options");
        component.ResetText.Should().Be(
            "Turns “Show diagnostics” back on, and “Loading page extras” and “Show Debug tab on the statistics page” off. " +
            "Time zone, regional format, statistics view and statistics settings stay.");
        component.DiagnosticsText.Should().NotContain("Telegram");
    }

    [Fact]
    public async Task TheStatisticsViewRow_SavesTheView_AsTheTopBarSwitchDoes()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default;
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.Toggle(UserSettings.SimpleView, true);

        // Assert
        component.SwitchValue(UserSettings.SimpleView).Should().BeTrue();
        appState.UserPrincipal.Settings.HasFlag(UserSettings.SimpleView).Should().BeTrue();
    }

    [Fact]
    public async Task TheResetOfAppearance_LeavesTheStatisticsView()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default | UserSettings.SimpleView | UserSettings.ShowLoadingExtras;
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        await component.Reset();

        // Assert
        appState.Settings.HasFlag(UserSettings.SimpleView).Should().BeTrue();
        appState.Settings.HasFlag(UserSettings.ShowLoadingExtras).Should().BeFalse();
    }

    [Fact]
    public async Task TheResetOfLoadingAppearanceAndAdvanced_WaitsForAConfirmationThatSaysWhatItChanges()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default | UserSettings.ShowDebugTab;
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);

        // Act
        var confirmation = RenderTrees.ParametersOf<AntDesign.Popconfirm>(component.Markup)
            .Should().ContainSingle(parameters => (string)parameters[nameof(AntDesign.Popconfirm.Title)] == component.ResetText).Subject;
        var settingsUntilConfirmed = appState.Settings;
        await ((EventCallback<MouseEventArgs>)confirmation[nameof(AntDesign.Popconfirm.OnConfirm)]).InvokeAsync(new MouseEventArgs());

        // Assert
        settingsUntilConfirmed.Should().Be(UserSettings.Default | UserSettings.ShowDebugTab);
        appState.Settings.Should().Be(UserSettings.Default);
    }

    [Fact]
    public async Task ASwitchWhoseSaveFails_StandsWhereItWas()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default;
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);
        component.FailWrites();

        // Act
        await component.Toggle(UserSettings.ShowDebugTab, true);
        await component.Reset();

        // Assert
        component.SwitchValue(UserSettings.ShowDebugTab).Should().BeFalse();
        appState.Settings.Should().Be(UserSettings.Default);
    }

    [Fact]
    public void EverySwitchOfThePage_TurnsOnlyWithItsSave()
    {
        // Arrange
        var component = new TestSettingsComponent();
        component.SetDependencies(TestCircuit.SignedIn());

        // Act
        var bareSwitches = RenderTrees.ParametersOf<AntDesign.Switch>(component.Markup);
        var savedSwitches = RenderTrees.ParametersOf<MultiMessengerAnalytics.Application.Components.Settings.PreferenceSwitch>(component.Markup);

        // Assert
        bareSwitches.Should().BeEmpty("a bare switch turns on the click and keeps that position when the save fails");
        savedSwitches.Should().NotBeEmpty();
    }

    [Fact]
    public async Task ADayStartWhoseSaveFails_GoesBackToTheSavedOne()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        var component = new TestSettingsComponent();
        component.SetDependencies(appState);
        component.FailWrites();
        var saved = appState.StatisticsSettings.DayStartHour;

        // Act
        component.TypeDayStartHour(saved + 2);
        await component.LeaveDayStartHour();

        // Assert
        component.DayStartHourShown.Should().Be(saved);
        appState.StatisticsSettings.DayStartHour.Should().Be(saved);
    }

    [Fact]
    public void ANewSession_ShowsDiagnostics_AndKeepsTheDebugTabHidden()
    {
        // Act & Assert
        UserSettings.Default.HasFlag(UserSettings.ShowDiagnostics).Should().BeTrue();
        UserSettings.Default.HasFlag(UserSettings.ShowDebugTab).Should().BeFalse();
    }

    // The page itself, for its markup; its events run without a renderer, which a re-render would need.
    private sealed class TestSettingsComponent : MultiMessengerAnalytics.Application.Pages.Settings, IHandleEvent
    {
        public RenderFragment Markup => BuildRenderTree;

        Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem item, object? arg) => item.InvokeAsync(arg);

        public LoadingOptions LoadingShown => Loading;

        public string ResetButton => ResetLabel;

        public string ResetText => ResetDescription;

        public string DiagnosticsText => DiagnosticsDescription;

        public IReadOnlyList<UserSettings> CachePartFlags => [.. CacheParts.Select(part => part.Flag)];

        public IReadOnlyList<string> CachePartTexts => [.. CacheParts.Select(part => part.Description)];

        public Task Reset() => ResetLoadingAppearanceAndAdvanced();

        public Task Toggle(UserSettings flag, bool value) => Set(flag, value);

        public bool SwitchValue(UserSettings flag) => Get(flag);

        public RecordingSessionManager Sessions { get; } = new();

        public void SetDependencies(ScopedAppState appState)
        {
            AppState = appState;
            ClaimsWriter = TestCircuit.ClaimsWriter(appState, Sessions);
            StatisticsSettingsSaver = new StatisticsSettingsSaver(ClaimsWriter, appState);
            ZoneChange = new SessionZoneChange(Sessions, appState);
            JsInvoker = new RecordingJsInvoker();
            OnInitialized();
        }

        public void SetNavigation(NavigationManager navigationManager) => Navigation = navigationManager;

        public void FailWrites()
        {
            ClaimsWriter = TestCircuit.ClaimsWriter(AppState, Sessions, js: new RecordingJsInvoker { CookieFailure = new IOException("circuit gone") });
            StatisticsSettingsSaver = new StatisticsSettingsSaver(ClaimsWriter, AppState);
        }

        public int DayStartHourShown => TimeAndFormat.DayStartHour;

        public void TypeDayStartHour(int hour) => TimeAndFormat.DayStartHour = hour;

        public Task LeaveDayStartHour() => SaveDayStartHour();

        public Task ChangeTimezone(UserTimeZone timeZone)
        {
            TimeAndFormat.TimeZoneId = timeZone.TimeZoneId;
            return SaveTimeZone();
        }

        public IReadOnlyList<string?> PeriodProblems => [.. TimeAndFormat.ZonePeriods!.Rows.Select(row => row.Problem)];

        public Task ChangeZonePeriods(Action<ZonePeriodChoices> edit)
        {
            edit(TimeAndFormat.ZonePeriods!);
            return SaveZonePeriods();
        }

        public Task ChangeRegionalFormat(RegionalFormatOption regionalFormat)
        {
            TimeAndFormat.CultureName = regionalFormat.CultureName;
            return SaveRegionalFormat();
        }
    }
}
