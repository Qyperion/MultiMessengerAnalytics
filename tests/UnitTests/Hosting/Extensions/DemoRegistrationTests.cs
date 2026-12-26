using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Auth;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class DemoRegistrationTests
{
    [Fact]
    public async Task ADemo_StoresNothing_AndSignsEveryVisitorInWithItsAccount()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        await using var host = DataFolderHost.Over(directory.DirectoryPath, isDemo: true);
        await using var circuit = host.CreateAsyncScope();
        var services = circuit.ServiceProvider;

        // Act & Assert
        services.GetRequiredService<DemoMode>().IsOn.Should().BeTrue();
        services.GetServices<ICacheService>().Should().ContainSingle().Which.Should().BeOfType<ReadOnlyCacheService>();
        services.GetServices<ISessionStore>().Should().ContainSingle().Which.Should().BeOfType<ReadOnlySessionStore>();
        services.GetRequiredService<IAuthTokenStore>().Should().BeSameAs(services.GetRequiredService<DemoAccount>());
        services.GetServices<IHostedService>().Should().Contain(services.GetRequiredService<DemoAccount>());
        services.GetService<SharedAnalyses>().Should().NotBeNull();
        (await SignInHandlerAsync(services)).Should().Be<JwtStoreAuthenticationHandler>();
    }

    [Fact]
    public async Task AHostThatIsNoDemo_StoresWhatItIsGiven_AndTakesTheSignInFromTheCookie()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        await using var host = DataFolderHost.Over(directory.DirectoryPath);
        await using var circuit = host.CreateAsyncScope();
        var services = circuit.ServiceProvider;

        // Act & Assert
        services.GetRequiredService<DemoMode>().IsOn.Should().BeFalse();
        services.GetRequiredService<ICacheService>().Should().BeOfType<LiteDbCacheService>();
        services.GetRequiredService<ISessionStore>().Should().BeOfType<LiteDbSessionStore>();
        services.GetService<DemoAccount>().Should().BeNull();
        services.GetService<SharedAnalyses>().Should().BeNull();
        (await SignInHandlerAsync(services)).Should().Be<JwtCookieAuthenticationHandler>();
    }

    [Fact]
    public async Task ADemo_HoldsLessForAVisitorWhoLeft_AndTakesNoLargeMessage()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        await using var host = DataFolderHost.Over(directory.DirectoryPath, isDemo: true);

        // Act
        var circuits = host.GetRequiredService<IOptions<CircuitOptions>>().Value;
        var hub = host.GetRequiredService<IOptions<HubOptions>>().Value;

        // Assert
        circuits.DisconnectedCircuitRetentionPeriod.Should().Be(TimeSpan.FromMinutes(1));
        circuits.DisconnectedCircuitMaxRetained.Should().Be(5);
        hub.MaximumReceiveMessageSize.Should().Be(1024 * 1024);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData(null, false)]
    public void TheHostIsADemo_OnlyWhereItsSettingsSaySo(string? enabled, bool expected)
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(enabled is null ? [] : new Dictionary<string, string?> { ["Demo:Enabled"] = enabled })
            .Build();

        // Act & Assert
        configuration.IsDemo.Should().Be(expected);
    }

    private static async Task<Type?> SignInHandlerAsync(IServiceProvider services) =>
        (await services.GetRequiredService<IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync())?.HandlerType;
}
