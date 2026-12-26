using AwesomeAssertions;

using Microsoft.Extensions.Configuration;

using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class DiagnosticsOptionsBindingTests
{
    [Fact]
    public void DiagnosticsOptionsOf_TakesTheConfiguredCaps()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Diagnostics:MaxApiCallRecords"] = "2000",
                ["Diagnostics:MaxWorkflowRecords"] = "300",
            })
            .Build();

        // Act
        var options = SharedServiceExtensions.DiagnosticsOptionsOf(configuration, "diagnostics.db");

        // Assert
        options.DatabasePath.Should().Be("diagnostics.db");
        options.MaxApiCallRecords.Should().Be(2000);
        options.MaxWorkflowRecords.Should().Be(300);
    }

    [Fact]
    public void DiagnosticsOptionsOf_KeepsTheDefaults_WhereTheConfigurationIsSilent()
    {
        // Act
        var options = SharedServiceExtensions.DiagnosticsOptionsOf(new ConfigurationBuilder().Build(), "diagnostics.db");

        // Assert
        options.MaxApiCallRecords.Should().Be(DiagnosticsOptions.DefaultMaxApiCallRecords);
        options.MaxWorkflowRecords.Should().Be(DiagnosticsOptions.DefaultMaxWorkflowRecords);
    }
}
