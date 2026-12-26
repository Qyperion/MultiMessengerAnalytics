using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Hosting.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

// The sign-in page reads its step from this state on every visit, so a step survives a trip to the About page only while
// the circuit resolves the same instance — and two tabs signing in at once must not share one.
public class SignInProgressRegistrationTests
{
    [Fact]
    public void SignInProgress_IsOnePerCircuit()
    {
        // Arrange
        var services = new ServiceCollection();
        services.ConfigureSharedDependencies(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();
        using var circuitA = provider.CreateScope();
        using var circuitB = provider.CreateScope();

        // Act
        var progress = circuitA.ServiceProvider.GetRequiredService<SignInProgress>();

        // Assert
        circuitA.ServiceProvider.GetRequiredService<SignInProgress>().Should().BeSameAs(progress);
        circuitB.ServiceProvider.GetRequiredService<SignInProgress>().Should().NotBeSameAs(progress);
    }
}
