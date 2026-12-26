using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.UnitTests.DemoExport;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using WorkflowCore.Interface;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Services;

public class DemoWarmUpTests(PreparedSmallWorld small) : IClassFixture<PreparedSmallWorld>
{
    [Fact]
    public async Task EveryChatOfTheAccount_IsCountedOnce_BeforeAnyVisitorOpensIt()
    {
        // Arrange
        await using var host = DataFolderHost.Over(small.Folder, isDemo: true);
        host.StartSharedWorkflowHost();
        try
        {
            var warmUp = host.GetServices<IHostedService>().OfType<DemoWarmUp>().Should().ContainSingle().Subject;

            // Act
            await warmUp.WarmUpAsync(TestContext.Current.CancellationToken);
            var counted = host.GetRequiredService<SharedAnalyses>().Count;
            await warmUp.WarmUpAsync(TestContext.Current.CancellationToken);

            // Assert
            counted.Should().Be(WorldGenerator.Create(WorldGenerator.StandardSeed, languages: WorldLanguages.English).Chats.Count);
            host.GetRequiredService<SharedAnalyses>().Count.Should().Be(counted);
        }
        finally
        {
            host.GetRequiredService<IWorkflowHost>().Stop();
        }
    }

    [Fact]
    public async Task TheWarmUp_WaitsForTheHostToStart()
    {
        // Arrange
        await using var host = DataFolderHost.Over(small.Folder, isDemo: true);
        var warmUp = host.GetServices<IHostedService>().OfType<DemoWarmUp>().Single();

        // Act: the lifetime of the test's host never tells that it has started
        await warmUp.StartAsync(TestContext.Current.CancellationToken);
        await warmUp.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        host.GetRequiredService<SharedAnalyses>().Count.Should().Be(0);
        warmUp.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }
}
