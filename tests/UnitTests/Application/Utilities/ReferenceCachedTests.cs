using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ReferenceCachedTests
{
    [Fact]
    public void Get_BuildsOncePerSource()
    {
        // Arrange
        var cache = new ReferenceCached<Source, int>();
        var source = new Source("a");
        var builds = 0;

        // Act
        var first = cache.Get(source, _ => ++builds);
        var second = cache.Get(source, _ => ++builds);

        // Assert
        first.Should().Be(1);
        second.Should().Be(1);
    }

    [Fact]
    public void Get_RebuildsForAnEqualSourceThatIsAnotherObject()
    {
        // Arrange
        var cache = new ReferenceCached<Source, int>();
        var builds = 0;
        cache.Get(new Source("a"), _ => ++builds);

        // Act
        var value = cache.Get(new Source("a"), _ => ++builds);

        // Assert
        value.Should().Be(2);
    }

    [Fact]
    public void Get_ComparesATupleObjectsByReferenceAndValuesByValue()
    {
        // Arrange
        var cache = new ReferenceCached<(Source Source, int Count, bool Shown), int>();
        var source = new Source("a");
        var builds = 0;
        cache.Get((source, 3, true), _ => ++builds);

        // Act
        var kept = cache.Get((source, 3, true), _ => ++builds);
        var afterAnotherCount = cache.Get((source, 4, true), _ => ++builds);
        var afterAnotherObject = cache.Get((new Source("a"), 4, true), _ => ++builds);

        // Assert
        kept.Should().Be(1);
        afterAnotherCount.Should().Be(2);
        afterAnotherObject.Should().Be(3);
    }

    [Fact]
    public void Get_ComparesStringsByValue_EvenInsideANestedTuple()
    {
        // Arrange
        var cache = new ReferenceCached<(Source Source, (string Tab, string? SubTab) Open), int>();
        var source = new Source("a");
        var builds = 0;
        cache.Get((source, ("text", null)), _ => ++builds);

        // Act
        var kept = cache.Get((source, (new string("text".ToCharArray()), null)), _ => ++builds);
        var afterAnotherSubTab = cache.Get((source, ("text", "words")), _ => ++builds);

        // Assert
        kept.Should().Be(1);
        afterAnotherSubTab.Should().Be(2);
    }

    [Fact]
    public void Get_KeepsAValueBuiltWithoutAnObject()
    {
        // Arrange
        var cache = new ReferenceCached<(Source? Source, int Count), string?>();
        var builds = 0;
        cache.Get((null, 1), _ => { builds++; return null; });

        // Act
        var value = cache.Get((null, 1), _ => { builds++; return "late"; });

        // Assert
        value.Should().BeNull();
        builds.Should().Be(1);
    }

    private sealed record Source(string Name);
}
