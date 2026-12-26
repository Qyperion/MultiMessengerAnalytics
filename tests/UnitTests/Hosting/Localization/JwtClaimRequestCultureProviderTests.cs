using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using MultiMessengerAnalytics.Hosting.Localization;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Localization;

public class JwtClaimRequestCultureProviderTests
{
    [Fact]
    public async Task DetermineProviderCultureResult_WithRegionalFormatClaim_SetsCultureButKeepsEnglishInterface()
    {
        // Arrange
        var context = CreateContext(new Claim(CustomClaimTypes.RegionalFormat, "uk-UA"));

        // Act
        var result = await new JwtClaimRequestCultureProvider().DetermineProviderCultureResult(context);

        // Assert
        result.Should().NotBeNull();
        result!.Cultures.Select(culture => culture.Value).Should().Equal("uk-UA");
        result.UICultures.Select(culture => culture.Value).Should().Equal(InterfaceCulture.Name);
    }

    [Fact]
    public async Task DetermineProviderCultureResult_WithoutRegionalFormatClaim_YieldsNoResult()
    {
        // Arrange
        var context = CreateContext();

        // Act
        var result = await new JwtClaimRequestCultureProvider().DetermineProviderCultureResult(context);

        // Assert
        result.Should().BeNull();
    }

    private static DefaultHttpContext CreateContext(params Claim[] claims) =>
        new() { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) };
}
