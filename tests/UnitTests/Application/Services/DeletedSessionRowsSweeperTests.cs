using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public sealed class DeletedSessionRowsSweeperTests : IDisposable
{
    private readonly TemporaryLiteDatabase _database = TemporaryLiteDatabase.Create();
    private readonly LiteDbCacheService _cache;
    private readonly ServiceProvider _services;

    public DeletedSessionRowsSweeperTests()
    {
        _cache = TestCaches.Open(_database.Open());
        _services = new ServiceCollection()
            .AddScoped<ICacheService>(_ => TestCaches.Open(_database.Open()))
            .BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        _cache.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task Sweep_DeletesTheRowsOfSessionsTheStoreNoLongerHas_InEveryStore()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await _cache.SaveRaw("sessions:gone:telegramSession:wtelegram", [1], CacheConstants.AuthStoreName, cancellationToken);
        await _cache.SaveRaw("sessions:gone:dialog-1", [2], CacheConstants.MessagesStoreName, cancellationToken);
        await _cache.SaveRaw("sessions:kept:telegramSession:wtelegram", [3], CacheConstants.AuthStoreName, cancellationToken);
        await _cache.SaveRaw("sessions:kept:dialog-1", [4], CacheConstants.MessagesStoreName, cancellationToken);
        var sweeper = new DeletedSessionRowsSweeper(
            InMemorySessionStore.Of("kept"), _services.GetRequiredService<IServiceScopeFactory>());

        // Act
        var swept = await sweeper.SweepAsync(TestContext.Current.CancellationToken);

        // Assert
        swept.Should().Be(2);
        (await _cache.GetIds("", CacheConstants.AuthStoreName, cancellationToken)).Should().Equal("sessions:kept:telegramSession:wtelegram");
        (await _cache.GetIds("", CacheConstants.MessagesStoreName, cancellationToken)).Should().Equal("sessions:kept:dialog-1");
    }

    [Fact]
    public async Task Sweep_LeavesRowsNoSessionScoped_AndFindsNothingWhenEverySessionExists()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await _cache.SaveRaw("sessions:kept:telegramSession:wtelegram", [1], CacheConstants.AuthStoreName, cancellationToken);
        await _cache.SaveRaw("unscoped", [2], CacheConstants.AuthStoreName, cancellationToken);
        var sweeper = new DeletedSessionRowsSweeper(
            InMemorySessionStore.Of("kept"), _services.GetRequiredService<IServiceScopeFactory>());

        // Act
        var swept = await sweeper.SweepAsync(TestContext.Current.CancellationToken);

        // Assert
        swept.Should().Be(0);
        (await _cache.GetIds("", CacheConstants.AuthStoreName, cancellationToken))
            .Should().BeEquivalentTo("sessions:kept:telegramSession:wtelegram", "unscoped");
    }
}
