using MultiMessengerAnalytics.E2ETests.Infrastructure;

using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

/// <summary>To a browser a site is its name, and a site may lead its name to this computer: answered under it, the app
/// would be the site's own pages, “Continue as” included.</summary>
public class HostNameTests(AppHost host)
{
    [E2ETheory]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("localhost", HttpStatusCode.OK)]
    [InlineData("site.example", HttpStatusCode.BadRequest)]
    public async Task TheSignInPage_IsAnsweredUnderThisComputersNamesAlone(string name, HttpStatusCode expected)
    {
        // Arrange
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(host.Address, "login"));
        request.Headers.Host = $"{name}:{host.Address.Port}";

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }
}
