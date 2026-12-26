using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class MemoCacheTests
{
    [Fact]
    public void GetOrCompute_ComputesOncePerKey()
    {
        // Arrange
        var cache = new MemoCache();
        var calls = 0;

        // Act
        var first = cache.GetOrCompute("a", () => ++calls);
        var second = cache.GetOrCompute("a", () => ++calls);
        var other = cache.GetOrCompute("b", () => ++calls);

        // Assert
        first.Should().Be(1);
        second.Should().Be(1);
        other.Should().Be(2);
        calls.Should().Be(2);
    }

    [Fact]
    public void GetOrCompute_MemoizesNull()
    {
        // Arrange
        var cache = new MemoCache();
        var calls = 0;

        // Act
        cache.GetOrCompute<string?>("none", () => { calls++; return null; });
        var again = cache.GetOrCompute<string?>("none", () => { calls++; return "late"; });

        // Assert
        again.Should().BeNull();
        calls.Should().Be(1);
    }

    [Fact]
    public void Clear_RecomputesEveryKey()
    {
        // Arrange
        var cache = new MemoCache();
        var calls = 0;
        cache.GetOrCompute("a", () => ++calls);

        // Act
        cache.Clear();
        var recomputed = cache.GetOrCompute("a", () => ++calls);

        // Assert
        recomputed.Should().Be(2);
    }
}
