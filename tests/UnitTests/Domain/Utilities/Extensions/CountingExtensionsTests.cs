using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Utilities.Extensions;

public class CountingExtensionsTests
{
    [Fact]
    public void Increment_StartsAMissingKeyFromZero_AndKeepsFirstSeenOrder()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        counts.Increment("b");
        counts.Increment("a");
        counts.Increment("b");

        counts.Should().Equal(new Dictionary<string, int> { ["b"] = 2, ["a"] = 1 });
        counts.Keys.Should().ContainInOrder("b", "a");
    }

    [Fact]
    public void Increment_By_AddsTheAmount_ToAnIntOrALongTally()
    {
        var lengths = new Dictionary<int, int>();
        var chars = new Dictionary<(int Year, int Month), long>();

        lengths.Increment(5, 3);
        lengths.Increment(5, 4);
        chars.Increment((2024, 1), 10);
        chars.Increment((2024, 1), int.MaxValue);

        lengths[5].Should().Be(7);
        chars[(2024, 1)].Should().Be(10L + int.MaxValue);
    }

    [Fact]
    public void IncrementIfPresent_CountsOnlySeededKeys()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal) { ["a"] = 0 };

        counts.IncrementIfPresent("a");
        counts.IncrementIfPresent("stranger");
        counts.IncrementIfPresent("a");

        counts.Should().Equal(new Dictionary<string, int> { ["a"] = 2 });
    }
}
