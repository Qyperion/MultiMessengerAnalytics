using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

using MultiMessengerAnalytics.Infrastructure.Auth.Exceptions;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;
using System.Text.Encodings.Web;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Jwt;

public class JwtStoreAuthenticationHandlerTests
{
    [Fact]
    public async Task AuthenticateAsync_WithoutStoredToken_HasNoResult()
    {
        // Arrange
        var store = new RecordingAuthTokenStore();
        var jwtService = new FakeJwtService();
        var userWrapper = new UserWrapper();

        // Act
        var result = await AuthenticateAsync(store, jwtService, userWrapper);

        // Assert
        result.None.Should().BeTrue();
        jwtService.LastDecodedToken.Should().BeNull();
        userWrapper.User.Should().BeNull();
    }

    [Fact]
    public async Task AuthenticateAsync_WithStoredToken_SucceedsAndKeepsTheToken()
    {
        // Arrange
        var store = new RecordingAuthTokenStore { Token = "stored-token" };
        var jwtService = new FakeJwtService { TokenToReturn = FakeJwtService.CreateToken(new Claim("role", "reader")) };
        var userWrapper = new UserWrapper();

        // Act
        var result = await AuthenticateAsync(store, jwtService, userWrapper);

        // Assert
        result.Succeeded.Should().BeTrue();
        jwtService.LastDecodedToken.Should().Be("stored-token");
        userWrapper.User!.Claims.Should().Contain(claim => claim.Type == "role" && claim.Value == "reader");
        store.Cleared.Should().BeFalse();
    }

    [Fact]
    public async Task AuthenticateAsync_WithInvalidStoredToken_FailsAndClearsTheStore()
    {
        // Arrange
        var store = new RecordingAuthTokenStore { Token = "bad-token" };
        var userWrapper = new UserWrapper();

        // Act
        var result = await AuthenticateAsync(store, new FakeJwtService { ThrowOnDecode = true }, userWrapper);

        // Assert
        result.Succeeded.Should().BeFalse();
        result.Failure.Should().BeOfType<JwtDecodingException>();
        store.Cleared.Should().BeTrue();
        userWrapper.User.Should().BeNull();
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(
        RecordingAuthTokenStore store,
        FakeJwtService jwtService,
        UserWrapper userWrapper)
    {
        var handler = new JwtStoreAuthenticationHandler(
            new StaticOptionsMonitor<JwtAuthenticationOptions>(new JwtAuthenticationOptions()),
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            jwtService,
            userWrapper,
            store);
        var scheme = new AuthenticationScheme(
            JwtAuthenticationOptions.AuthenticationScheme,
            displayName: null,
            typeof(JwtStoreAuthenticationHandler));

        await handler.InitializeAsync(scheme, new DefaultHttpContext());
        return await handler.AuthenticateAsync();
    }
}
