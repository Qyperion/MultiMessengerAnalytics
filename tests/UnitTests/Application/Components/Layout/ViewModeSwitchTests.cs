using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Layout;

public class ViewModeSwitchTests
{
    [Fact]
    public void ShowsTheViewTheSettingsHold()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default | UserSettings.SimpleView;

        // Act
        var component = new TestSwitch(appState);

        // Assert
        component.GetIsSimpleView().Should().BeTrue();
    }

    [Fact]
    public async Task ChoosingSimple_SavesTheFlagIntoTheSignIn_KeepsTheOtherFlags_AndRepaintsOpenStatistics()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.EnableCaching;
        var topics = new List<StateTopic>();
        appState.Notifier.StateChanged += (_, topic) => topics.Add(topic);
        var component = new TestSwitch(appState);

        // Act
        await component.Choose(simple: true);

        // Assert
        appState.Settings.Should().Be(UserSettings.EnableCaching | UserSettings.SimpleView);
        appState.UserPrincipal.FindFirst(CustomClaimTypes.UserSettings)!.Value
            .Should().Be((UserSettings.EnableCaching | UserSettings.SimpleView).ToClaimValue());
        topics.Should().Contain(StateTopic.Statistics);
    }

    [Fact]
    public async Task ChoosingFull_ClearsTheFlag()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.EnableCaching | UserSettings.SimpleView;
        var component = new TestSwitch(appState);

        // Act
        await component.Choose(simple: false);

        // Assert
        appState.Settings.Should().Be(UserSettings.EnableCaching);
        component.GetIsSimpleView().Should().BeFalse();
    }

    [Fact]
    public void ASessionStartsInTheFullView()
    {
        UserSettings.Default.HasFlag(UserSettings.SimpleView).Should().BeFalse();
    }

    private sealed class TestSwitch : ViewModeSwitchComponent
    {
        public TestSwitch(ScopedAppState appState)
        {
            AppState = appState;
            ClaimsWriter = TestCircuit.ClaimsWriter(appState);
        }

        public bool GetIsSimpleView() => IsSimpleView;

        public Task Choose(bool simple) => OnViewChangedAsync(simple);
    }
}
