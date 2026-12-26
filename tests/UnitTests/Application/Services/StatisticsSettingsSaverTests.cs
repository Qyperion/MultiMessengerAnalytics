using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class StatisticsSettingsSaverTests
{
    [Fact]
    public async Task Save_InvalidatesCalculatedStatisticsForNextDialogLoad()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Residency.PublishStatistics("dialog-1", null!);
        appState.Residency.PublishStatistics("dialog-2", null!);
        appState.Residency.MarkLoadStarted("dialog-1");
        appState.Residency.MarkLoadStarted("dialog-2");
        appState.Residency.MarkLoadStarted("dialog-in-flight");
        appState.MarkWorkflowStarted(MainDashboardWorkflow.WorkflowId);

        // Act
        await Saver(appState).SaveAsync(settings => settings with { SessionPauseMinutes = 15 });

        // Assert
        appState.Residency.HasStatistics("dialog-1").Should().BeFalse();
        appState.Residency.HasStatistics("dialog-2").Should().BeFalse();
        appState.Residency.IsLoadStarted("dialog-1").Should().BeFalse();
        appState.Residency.IsLoadStarted("dialog-2").Should().BeFalse();
        appState.Residency.IsLoadStarted("dialog-in-flight").Should().BeTrue();
        appState.IsWorkflowStarted(MainDashboardWorkflow.WorkflowId).Should().BeTrue();
    }

    [Fact]
    public async Task Save_WritesTheSettingsIntoTheSessionsClaim()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();

        // Act
        await Saver(appState).SaveAsync(settings => settings with { SessionPauseMinutes = 15 });

        // Assert
        appState.StatisticsSettings.SessionPauseMinutes.Should().Be(15);
        appState.UserPrincipal.FindFirst(CustomClaimTypes.StatisticsSettings)!.Value
            .Should().Be(appState.StatisticsSettings.Serialize());
    }

    [Fact]
    public async Task SaveWithoutRecompute_KeepsTheCalculatedStatistics()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Residency.PublishStatistics("dialog-1", null!);
        appState.Residency.MarkLoadStarted("dialog-1");

        // Act
        await Saver(appState).SaveWithoutRecomputeAsync(settings => settings with { GroupTopMembers = 12 });

        // Assert
        appState.StatisticsSettings.GroupTopMembers.Should().Be(12);
        appState.Residency.HasStatistics("dialog-1").Should().BeTrue();
        appState.Residency.IsLoadStarted("dialog-1").Should().BeTrue();
    }

    [Fact]
    public async Task SaveDayStartHour_TheSavedHour_SavesNothing()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Residency.PublishStatistics("dialog-1", null!);

        // Act
        var saved = await Saver(appState).SaveDayStartHourAsync(appState.StatisticsSettings.DayStartHour);

        // Assert
        saved.Should().BeFalse();
        appState.UserPrincipal.FindFirst(CustomClaimTypes.StatisticsSettings).Should().BeNull();
        appState.Residency.HasStatistics("dialog-1").Should().BeTrue();
    }

    [Fact]
    public async Task SaveDayStartHour_AnotherHour_SavesItAndInvalidatesTheStatistics()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Residency.PublishStatistics("dialog-1", null!);
        var hour = (appState.StatisticsSettings.DayStartHour + 1) % 24;

        // Act
        var saved = await Saver(appState).SaveDayStartHourAsync(hour);

        // Assert
        saved.Should().BeTrue();
        appState.StatisticsSettings.DayStartHour.Should().Be(hour);
        appState.Residency.HasStatistics("dialog-1").Should().BeFalse();
    }

    [Fact]
    public async Task Reset_RestoresTheDefaults_AndHidesCommonWordsAgain()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default | UserSettings.ShowCommonWords | UserSettings.CollapsePeriodTimeline;
        appState.StatisticsSettings = StatisticsSettings.Default with { SessionPauseMinutes = 15 };

        // Act
        await Saver(appState).ResetAsync();

        // Assert
        appState.StatisticsSettings.Should().Be(StatisticsSettings.Default);
        appState.Settings.Should().Be(UserSettings.Default | UserSettings.CollapsePeriodTimeline);
    }

    [Fact]
    public async Task ASaveThatFails_PutsTheSettingsBack()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        var before = StatisticsSettings.Default with { SessionPauseMinutes = 15 };
        appState.StatisticsSettings = before;

        // Act
        var save = () => FailingSaver(appState).SaveAsync(settings => settings with { SessionPauseMinutes = 30 });

        // Assert
        await save.Should().ThrowAsync<IOException>();
        appState.StatisticsSettings.Should().BeSameAs(before);
    }

    [Fact]
    public async Task AResetThatFails_PutsTheSettingsBack_AndTheCommonWordsSwitch()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        var before = StatisticsSettings.Default with { SessionPauseMinutes = 15 };
        appState.StatisticsSettings = before;
        appState.Settings = UserSettings.Default | UserSettings.ShowCommonWords;

        // Act
        var reset = () => FailingSaver(appState).ResetAsync();

        // Assert
        await reset.Should().ThrowAsync<IOException>();
        appState.StatisticsSettings.Should().BeSameAs(before);
        appState.Settings.Should().Be(UserSettings.Default | UserSettings.ShowCommonWords);
    }

    private static StatisticsSettingsSaver Saver(ScopedAppState appState) =>
        new(TestCircuit.ClaimsWriter(appState), appState);

    private static StatisticsSettingsSaver FailingSaver(ScopedAppState appState) =>
        new(TestCircuit.ClaimsWriter(appState, js: new RecordingJsInvoker { CookieFailure = new IOException("circuit gone") }), appState);
}
