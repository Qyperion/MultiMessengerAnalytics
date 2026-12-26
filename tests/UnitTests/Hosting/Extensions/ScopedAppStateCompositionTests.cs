using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Hosting.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

// Same-instance resolution is the contract: a plain AddScoped<CircuitNotifier>() would create a second hub whose
// subscribers never hear the workflows publish.
public class ScopedAppStateCompositionTests
{
    [Fact]
    public void NarrowComponentRegistrations_ResolveTheCompositionRootInstances()
    {
        // Arrange
        var services = new ServiceCollection();
        services.ConfigureSharedDependencies(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        // Act
        var appState = scope.ServiceProvider.GetRequiredService<ScopedAppState>();

        // Assert
        scope.ServiceProvider.GetRequiredService<CircuitNotifier>().Should().BeSameAs(appState.Notifier);
        scope.ServiceProvider.GetRequiredService<DialogResidency>().Should().BeSameAs(appState.Residency);
        scope.ServiceProvider.GetRequiredService<CircuitServices>().Should().BeSameAs(appState.Services);
    }

    [Fact]
    public void NarrowComponentRegistrations_AreScopedToTheirCircuit()
    {
        // Arrange
        var services = new ServiceCollection();
        services.ConfigureSharedDependencies(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();
        using var circuitA = provider.CreateScope();

        // Act
        using var circuitB = provider.CreateScope();

        // Assert
        circuitA.ServiceProvider.GetRequiredService<CircuitNotifier>()
            .Should().NotBeSameAs(circuitB.ServiceProvider.GetRequiredService<CircuitNotifier>());
    }
}
