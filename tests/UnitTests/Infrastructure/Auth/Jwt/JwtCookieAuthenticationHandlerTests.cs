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

public class JwtCookieAuthenticationHandlerTests
{
    [Fact]
    public async Task AuthenticateAsync_WithoutCookie_HasNoResultAndClearsUserWrapper()
    {
        // Arrange
        var userWrapper = new UserWrapper { User = CreatePrincipal("existing") };
        var jwtService = new FakeJwtService();
        var context = new DefaultHttpContext();

        // Act
        var result = await AuthenticateAsync(context, jwtService, userWrapper);

        // Assert
        result.None.Should().BeTrue();
        userWrapper.User.Should().BeNull();
        jwtService.LastDecodedToken.Should().BeNull();
    }

    [Fact]
    public async Task AuthenticateAsync_WithCookieToken_SucceedsAndSetsUserWrapper()
    {
        // Arrange
        var userWrapper = new UserWrapper();
        var jwtService = new FakeJwtService { TokenToReturn = FakeJwtService.CreateToken(new Claim("role", "reader")) };
        var context = WithCookie("cookie-token");

        // Act
        var result = await AuthenticateAsync(context, jwtService, userWrapper);

        // Assert
        result.Succeeded.Should().BeTrue();
        jwtService.LastDecodedToken.Should().Be("cookie-token");
        result.Principal!.Claims.Should().Contain(claim => claim.Type == "role" && claim.Value == "reader");
        userWrapper.User.Should().NotBeNull();
        userWrapper.User!.Claims.Should().Contain(claim => claim.Type == "role" && claim.Value == "reader");
    }

    [Fact]
    public async Task AuthenticateAsync_WithTokenOnlyInAHeaderNamedLikeTheCookie_HasNoResult()
    {
        // Arrange
        var userWrapper = new UserWrapper();
        var jwtService = new FakeJwtService();
        var context = new DefaultHttpContext();
        context.Request.Headers[JwtAuthenticationOptions.CookieName] = "header-token";

        // Act
        var result = await AuthenticateAsync(context, jwtService, userWrapper);

        // Assert
        result.None.Should().BeTrue();
        jwtService.LastDecodedToken.Should().BeNull();
        userWrapper.User.Should().BeNull();
    }

    [Fact]
    public async Task AuthenticateAsync_WithInvalidToken_FailsAndLeavesUserWrapperNull()
    {
        // Arrange
        var userWrapper = new UserWrapper();
        var jwtService = new FakeJwtService { ThrowOnDecode = true };
        var context = WithCookie("bad-token");

        // Act
        var result = await AuthenticateAsync(context, jwtService, userWrapper);

        // Assert
        result.Succeeded.Should().BeFalse();
        result.Failure.Should().BeOfType<JwtDecodingException>();
        userWrapper.User.Should().BeNull();
    }

    [Fact]
    public async Task AuthenticateAsync_EachInvocationStartsByResettingUserWrapper()
    {
        // Arrange
        var userWrapper = new UserWrapper();
        var firstContext = WithCookie("first-token");

        // Act
        await AuthenticateAsync(firstContext, new FakeJwtService(), userWrapper);

        // Assert
        userWrapper.User.Should().NotBeNull();

        var secondContext = new DefaultHttpContext();
        var result = await AuthenticateAsync(secondContext, new FakeJwtService(), userWrapper);

        result.None.Should().BeTrue();
        userWrapper.User.Should().BeNull();
    }

    private static DefaultHttpContext WithCookie(string token)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["Cookie"] = $"{JwtAuthenticationOptions.CookieName}={token}";
        return context;
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(
        DefaultHttpContext context,
        FakeJwtService jwtService,
        UserWrapper userWrapper)
    {
        var handler = new JwtCookieAuthenticationHandler(
            new StaticOptionsMonitor<JwtAuthenticationOptions>(new JwtAuthenticationOptions()),
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            jwtService,
            userWrapper);
        var scheme = new AuthenticationScheme(
            JwtAuthenticationOptions.AuthenticationScheme,
            displayName: null,
            typeof(JwtCookieAuthenticationHandler));

        await handler.InitializeAsync(scheme, context);
        return await handler.AuthenticateAsync();
    }

    private static UserPrincipal CreatePrincipal(string sid) =>
        UserPrincipal.FromClaims(
        [
            new Claim(ClaimTypes.Sid, sid),
            new Claim(CustomClaimTypes.DecryptionKey, "unit-test-decryption-key"),
        ]);
}
