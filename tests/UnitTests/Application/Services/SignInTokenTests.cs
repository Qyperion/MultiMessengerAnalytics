using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SignInTokenTests
{
    [Fact]
    public async Task StoreAsync_PutsTheJwtWhereBothHostsAuthenticateFrom()
    {
        // Arrange
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore();
        var token = new SignInToken(jsInvoker, tokenStore);

        // Act
        await token.StoreAsync("jwt-1");

        // Assert
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, "jwt-1"));
        tokenStore.Token.Should().Be("jwt-1");
    }

    [Fact]
    public async Task ForgetAsync_EmptiesTheCookieAndClearsTheTokenStore()
    {
        // Arrange
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore { Token = "jwt-1" };
        var token = new SignInToken(jsInvoker, tokenStore);

        // Act
        await token.ForgetAsync();

        // Assert
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, string.Empty));
        tokenStore.Token.Should().BeNull();
    }
}
