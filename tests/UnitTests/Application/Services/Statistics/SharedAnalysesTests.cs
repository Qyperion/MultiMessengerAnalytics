using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Statistics;

public class SharedAnalysesTests
{
    private static readonly AnalysisKey Key = new("chat-1", MessagesCount: 10, LastMessageId: "10", new StatisticsConfiguration(), ZonesKey: "Europe/Kyiv");

    private readonly SharedAnalyses _analyses = new();

    [Fact]
    public async Task ThoseWhoAskAtOnce_WaitForOneAnalysis()
    {
        // Arrange
        int computed = 0;
        using var release = new ManualResetEventSlim();
        object Compute()
        {
            Interlocked.Increment(ref computed);
            release.Wait(TestContext.Current.CancellationToken);
            return new object();
        }

        // Act
        var asked = Enumerable.Range(0, 3)
            .Select(_ => Task.Run(() => _analyses.GetOrCompute(Key, Compute), TestContext.Current.CancellationToken))
            .ToList();
        release.Set();
        var given = await Task.WhenAll(asked);

        // Assert
        computed.Should().Be(1);
        given.Distinct().Should().ContainSingle();
    }

    [Fact]
    public void AnotherChat_Message_Setting_OrZone_IsAnotherAnalysis()
    {
        // Arrange
        AnalysisKey[] keys =
        [
            Key,
            Key with { ResidencyKey = "chat-2" },
            Key with { MessagesCount = 11 },
            Key with { LastMessageId = "11" },
            Key with { Configuration = new StatisticsConfiguration { MonologueMinLength = 9 } },
            Key with { ZonesKey = "UTC" },
        ];

        // Act
        var given = keys.Select(key => _analyses.GetOrCompute(key, () => new object())).ToList();

        // Assert
        given.Should().OnlyHaveUniqueItems();
        _analyses.GetOrCompute(Key with { Configuration = new StatisticsConfiguration() }, () => new object()).Should().BeSameAs(given[0]);
    }

    [Fact]
    public void AFailure_IsNotKept()
    {
        // Arrange
        var expected = new object();
        var fail = () => _analyses.GetOrCompute<object>(Key, () => throw new InvalidOperationException("no memory"));
        fail.Should().Throw<InvalidOperationException>();

        // Act
        var given = _analyses.GetOrCompute(Key, () => expected);

        // Assert
        given.Should().BeSameAs(expected);
    }
}
