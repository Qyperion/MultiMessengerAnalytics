using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.UnitTests.Application.Workflows;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

[Collection(NoRetryDelay.Collection)]
public class ClockRegistrationTests
{
    [Fact]
    public void TheClock_IsTheSystemOne_UnlessTheHostRegisteredItsOwn()
    {
        // Arrange
        var shared = new ServiceCollection();
        shared.ConfigureSharedDependencies(new ConfigurationBuilder().Build());
        var own = new FakeTimeProvider();
        var withOwn = new ServiceCollection().AddSingleton<TimeProvider>(own);
        withOwn.ConfigureSharedDependencies(new ConfigurationBuilder().Build());

        // Act
        using var sharedProvider = shared.BuildServiceProvider();
        using var withOwnProvider = withOwn.BuildServiceProvider();

        // Assert
        sharedProvider.GetRequiredService<TimeProvider>().Should().BeSameAs(TimeProvider.System);
        withOwnProvider.GetRequiredService<TimeProvider>().Should().BeSameAs(own);
    }

    [Fact]
    public async Task AStepBuiltByTheContainer_ReadsItsClock()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        var services = new ServiceCollection().AddSingleton<TimeProvider>(clock);
        services.ConfigureSharedDependencies(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var appState = WorkflowTestFactory.State(new FakeDataProvider
        {
            UserConversationsHandler = _ => Task.FromResult(new DtoUserConversations()),
        });
        var step = provider.GetRequiredService<MyConversationsStep>();
        step.AppState = appState;

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        step.FetchedAtUtc.Should().Be(clock.GetUtcNow().UtcDateTime);
    }
}
