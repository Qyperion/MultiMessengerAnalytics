using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class DataProviderCacheServiceTests
{
    [Fact]
    public void Dispose_WithCachedDisposableProviders_DisposesEachProviderOnce()
    {
        // Arrange
        var service = new DataProviderCacheService(new StoppableHostLifetime());
        var first = new DisposableFakeDataProvider();
        var second = new DisposableFakeDataProvider();
        service.TrySaveDataProvider(first, "session-1");
        service.TrySaveDataProvider(second, "session-2");

        // Act
        service.Dispose();
        service.Dispose();

        // Assert
        first.DisposedCount.Should().Be(1);
        second.DisposedCount.Should().Be(1);
        service.LoadDataProvider("session-1").Should().BeNull();
    }

    [Fact]
    public void ApplicationStopped_DisposesCachedProvidersBeforeTheContainerDisposesTheService()
    {
        // Arrange
        var lifetime = new StoppableHostLifetime();
        var service = new DataProviderCacheService(lifetime);
        var provider = new DisposableFakeDataProvider();
        service.TrySaveDataProvider(provider, "session-1");

        // Act
        lifetime.Stop();
        var disposedOnStop = provider.DisposedCount;
        service.Dispose();

        // Assert
        disposedOnStop.Should().Be(1);
        provider.DisposedCount.Should().Be(1);
        service.LoadDataProvider("session-1").Should().BeNull();
    }

    [Fact]
    public void RemoveDataProvider_WhenSessionIsUnknown_DoesNotThrow()
    {
        // Arrange
        var service = new DataProviderCacheService(new StoppableHostLifetime());

        // Act
        var act = () => service.RemoveDataProvider("missing-session");

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void TrySaveDataProvider_AfterTheStop_RefusesAndLeavesTheProviderToTheCaller()
    {
        // Arrange
        var lifetime = new StoppableHostLifetime();
        var service = new DataProviderCacheService(lifetime);
        var provider = new DisposableFakeDataProvider();
        lifetime.Stop();

        // Act
        var saved = service.TrySaveDataProvider(provider, "session-1");
        service.Dispose();

        // Assert
        saved.Should().BeFalse();
        provider.DisposedCount.Should().Be(0);
        service.LoadDataProvider("session-1").Should().BeNull();
    }

    [Fact]
    public void TrySaveDataProvider_ForASessionThatHasOne_ReleasesTheEarlierOnce()
    {
        // Arrange
        var service = new DataProviderCacheService(new StoppableHostLifetime());
        var earlier = new DisposableFakeDataProvider();
        var later = new DisposableFakeDataProvider();
        service.TrySaveDataProvider(earlier, "session-1");

        // Act
        var saved = service.TrySaveDataProvider(later, "session-1");
        service.TrySaveDataProvider(later, "session-1");

        // Assert
        saved.Should().BeTrue();
        earlier.DisposedCount.Should().Be(1);
        later.DisposedCount.Should().Be(0);
        service.LoadDataProvider("session-1").Should().BeSameAs(later);
    }

    [Fact]
    public async Task TrySaveDataProvider_RacingTheStop_LeavesEveryProviderWithExactlyOneOwner()
    {
        // Arrange
        var lifetime = new StoppableHostLifetime();
        var service = new DataProviderCacheService(lifetime);
        var providers = Enumerable.Range(0, 400).Select(_ => new DisposableFakeDataProvider()).ToArray();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var saving = providers.Select((provider, i) => Task.Run(async () =>
        {
            await start.Task;
            return service.TrySaveDataProvider(provider, $"session-{i}");
        }, TestContext.Current.CancellationToken)).ToArray();
        var stopping = Task.Run(async () =>
        {
            await start.Task;
            lifetime.Stop();
        }, TestContext.Current.CancellationToken);

        // Act
        start.SetResult();
        var saved = await Task.WhenAll(saving);
        await stopping;

        // Assert — the cache released what it took; what it refused is still the caller's to release.
        providers.Where((_, i) => saved[i]).Should().OnlyContain(provider => provider.DisposedCount == 1);
        providers.Where((_, i) => !saved[i]).Should().OnlyContain(provider => provider.DisposedCount == 0);
    }
}
