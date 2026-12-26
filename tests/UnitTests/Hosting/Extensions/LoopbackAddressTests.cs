using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

using MultiMessengerAnalytics.Hosting.Extensions;

using System.Globalization;
using System.Net;
using System.Net.Sockets;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class LoopbackAddressTests
{
    [Theory]
    [InlineData("urls", "http://localhost:4300")]
    [InlineData("http_ports", "8080")]
    [InlineData("https_ports", "8443")]
    [InlineData("Kestrel:Endpoints:Http:Url", "http://localhost:4300")]
    public void AnAddressSomeoneNamed_IsSeen(string key, string value) =>
        Settings(key, value).NamesAddress.Should().BeTrue();

    [Theory]
    [InlineData("urls", "")]
    [InlineData("Storage:RootDirectory", "elsewhere")]
    public void ABareStart_NamesNone(string key, string value) =>
        Settings(key, value).NamesAddress.Should().BeFalse();

    [Fact]
    public void TheAppsOwnPort_IsTaken_UnlessAnotherProgramHoldsIt()
    {
        // Arrange
        using var program = new TcpListener(IPAddress.Loopback, 0);
        program.Start();
        var address = string.Create(CultureInfo.InvariantCulture, $"http://localhost:{((IPEndPoint)program.LocalEndpoint).Port}");

        // Act
        var held = AddressOf(address);
        program.Stop();
        var free = AddressOf(address);

        // Assert
        held.Should().Be("http://127.0.0.1:0");
        free.Should().Be(address);
    }

    private static IConfiguration Settings(string key, string value) =>
        new ConfigurationBuilder().AddInMemoryCollection([new(key, value)]).Build();

    private static string? AddressOf(string preferred) =>
        WebApplication.CreateEmptyBuilder(new WebApplicationOptions()).UseLoopbackAddress(preferred).WebHost.GetSetting(WebHostDefaults.ServerUrlsKey);
}
