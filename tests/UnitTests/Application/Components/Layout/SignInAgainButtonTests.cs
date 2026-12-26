using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Layout;

public class SignInAgainButtonTests
{
    [Fact]
    public void Pressed_SignsOutAsAnAccountThatWouldNotOpen_WithAFullLoad()
    {
        // Arrange
        var navigation = new TestNavigationManager();
        var button = new TestSignInAgainButton(new ScopedAppState { SessionId = "session-ended" }, navigation);

        // Act
        button.Press();

        // Assert
        navigation.Visits.Should().ContainSingle().Which.Should().Be((AppRoutes.LogoutAfterNotOpened("session-ended"), true));
    }

    private sealed class TestSignInAgainButton : SignInAgainButtonComponent
    {
        public TestSignInAgainButton(ScopedAppState appState, TestNavigationManager navigation)
        {
            AppState = appState;
            Navigation = navigation;
        }

        public void Press() => SignInAgain();
    }
}
