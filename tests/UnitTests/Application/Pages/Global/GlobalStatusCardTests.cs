using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalStatusCardTests
{
    [Theory]
    [InlineData(0, 0, true, "Up to date")]
    [InlineData(3, 0, true, "3 chats have new messages")]
    [InlineData(0, 2, true, "2 chats were summarized under previous settings")]
    [InlineData(1, 0, false, "1 chat changed in the new export")]
    public void StatusLabel_IsUpToDate_OrTheFreshnessBannersLine(int newMessages, int recompute, bool downloads, string expected)
    {
        // Act & Assert
        GlobalStatusCardComponent.StatusLabelOf(newMessages, recompute, downloads).Should().Be(expected);
    }

    [Fact]
    public async Task NotNow_RemembersTheChoiceForTheAccount_AndKeepsTheOtherFlags()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.Settings = UserSettings.Default;
        var card = new TestCard(appState);

        // Act
        await card.PutOff();

        // Assert
        appState.Settings.Should().Be(UserSettings.Default | UserSettings.HideGlobalStartOnHome);
        appState.UserPrincipal.FindFirst(CustomClaimTypes.UserSettings)!.Value
            .Should().Be(((uint)(UserSettings.Default | UserSettings.HideGlobalStartOnHome)).ToString());
    }

    private sealed class TestCard : GlobalStatusCardComponent
    {
        public TestCard(ScopedAppState appState)
        {
            AppState = appState;
            ClaimsWriter = TestCircuit.ClaimsWriter(appState);
        }

        public Task PutOff() => PutOffAsync();
    }
}
