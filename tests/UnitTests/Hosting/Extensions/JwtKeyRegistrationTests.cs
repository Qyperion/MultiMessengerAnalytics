using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class JwtKeyRegistrationTests
{
    [Fact]
    public void TheSigningKey_ComesFromTheDataFolder_SoTwoHostsOnItShareIt()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        using var web = Host(directory, configuredKey: null);
        using var desktop = Host(directory, configuredKey: null);

        // Act
        var webKey = SigningKeyOf(web);
        var desktopKey = SigningKeyOf(desktop);

        // Assert
        webKey.Should().NotBeNullOrWhiteSpace().And.Be(desktopKey);
        File.ReadAllText(directory.GetFilePath("jwt.key")).Should().Be(webKey);
    }

    [Fact]
    public void AConfiguredKey_Wins_AndNoKeyFileIsWritten()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var configuredKey = new string('k', 48);
        using var host = Host(directory, configuredKey);

        // Act
        var key = SigningKeyOf(host);

        // Assert
        key.Should().Be(configuredKey);
        File.Exists(directory.GetFilePath("jwt.key")).Should().BeFalse();
    }

    private static string SigningKeyOf(ServiceProvider host) =>
        Encoding.UTF8.GetString(((SymmetricSecurityKey)host.GetRequiredService<TokenValidationParameters>().IssuerSigningKey).Key);

    private static ServiceProvider Host(TemporaryDirectory directory, string? configuredKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:RootDirectory"] = directory.DirectoryPath,
                ["JwtConfiguration:Version"] = "1",
                ["JwtConfiguration:Issuer"] = "MultiMessengerAnalytics",
                ["JwtConfiguration:Key"] = configuredKey,
            })
            .Build();
        var services = new ServiceCollection();
        services.ConfigureSharedDependencies(configuration);
        return services.BuildServiceProvider();
    }
}
