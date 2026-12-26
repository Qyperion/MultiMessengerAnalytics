using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class HideCommonWordsSwitchTests
{
    [Fact]
    public async Task TurningItOff_ShowsCommonWords_KeepsTheOtherFlags_AndRepaintsOpenStatistics()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.EnableCaching;
        var topics = new List<StateTopic>();
        appState.Notifier.StateChanged += (_, topic) => topics.Add(topic);
        var component = new TestSwitch(appState);

        // Act
        await component.Flip(hide: false);

        // Assert
        appState.Settings.Should().Be(UserSettings.EnableCaching | UserSettings.ShowCommonWords);
        appState.UserPrincipal.FindFirst(CustomClaimTypes.UserSettings)!.Value
            .Should().Be(((uint)(UserSettings.EnableCaching | UserSettings.ShowCommonWords)).ToString());
        topics.Should().Contain(StateTopic.Statistics);
    }

    [Fact]
    public async Task TurningItOn_HidesCommonWordsAgain()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.EnableCaching | UserSettings.ShowCommonWords;
        var component = new TestSwitch(appState);

        // Act
        await component.Flip(hide: true);

        // Assert
        appState.Settings.Should().Be(UserSettings.EnableCaching);
    }

    [Fact]
    public async Task AChoiceThatWasNotSaved_RepaintsNothing_AndTellsThePageNothing()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.EnableCaching;
        var topics = new List<StateTopic>();
        appState.Notifier.StateChanged += (_, topic) => topics.Add(topic);
        bool toldThePage = false;
        var component = new TestSwitch(
            appState,
            new RecordingJsInvoker { CookieFailure = new IOException("circuit gone") },
            EventCallback.Factory.Create(this, () => toldThePage = true));

        // Act
        await component.Flip(hide: false);

        // Assert
        appState.Settings.Should().Be(UserSettings.EnableCaching);
        topics.Should().NotContain(StateTopic.Statistics);
        toldThePage.Should().BeFalse();
    }

    [Fact]
    public void ByDefault_CommonWordsAreHidden()
    {
        UserSettings.Default.HasFlag(UserSettings.ShowCommonWords).Should().BeFalse();
    }

    private sealed class TestSwitch : HideCommonWordsSwitchComponent
    {
        public TestSwitch(ScopedAppState appState, IJSInvoker? js = null, EventCallback changed = default)
        {
            AppState = appState;
            ClaimsWriter = TestCircuit.ClaimsWriter(appState, js: js);
            Changed = changed;
        }

        public Task Flip(bool hide) => OnHideCommonWordsChanged(hide);
    }
}
