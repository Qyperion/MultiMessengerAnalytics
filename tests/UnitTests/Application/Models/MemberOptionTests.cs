using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MemberOptionTests
{
    private static readonly IReadOnlyList<MemberOption> Ranked = [new("a", "A (9)"), new("b", "B (5)"), new("c", "C (1)")];

    [Fact]
    public void KeptOrFirst_KeepsASelectionStillAmongTheOptions()
    {
        MemberOption.KeptOrFirst(Ranked, "c").Should().Be("c");
    }

    [Fact]
    public void KeptOrFirst_TakesTheBusiest_ForNoSelectionOrAStaleOne()
    {
        MemberOption.KeptOrFirst(Ranked, null).Should().Be("a");
        MemberOption.KeptOrFirst(Ranked, "gone").Should().Be("a");
    }

    [Fact]
    public void KeptOrFirst_SkipsTheOtherSide_OfAPair()
    {
        MemberOption.KeptOrFirst(Ranked, "b", otherThan: "a").Should().Be("b");
        MemberOption.KeptOrFirst(Ranked, "a", otherThan: "a").Should().Be("b");
        MemberOption.KeptOrFirst(Ranked, null, otherThan: "a").Should().Be("b");
    }

    [Fact]
    public void KeptOrFirst_WithoutOptions_LeavesTheSelectionAsItIs()
    {
        MemberOption.KeptOrFirst([], "gone").Should().Be("gone");
        MemberOption.KeptOrFirst([], null).Should().BeNull();
    }
}
