using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Network;

public class PairLinkTests
{
    [Fact]
    public void FoldDirected_CountsBothDirectionsOnOneCanonicalLink()
    {
        // Act
        var pairs = PairLink.FoldDirected([new InteractionEdge("b", "a", 3), new InteractionEdge("a", "b", 1)]);

        // Assert
        pairs.Should().Equal(new PairLink("a", "b", 1, 3, 4, 1.0 / 3.0));
    }

    [Fact]
    public void FoldDirected_RanksByTotal_ThenByIds()
    {
        // Act
        var pairs = PairLink.FoldDirected(
        [
            new InteractionEdge("c", "d", 2),
            new InteractionEdge("a", "c", 2),
            new InteractionEdge("b", "c", 5),
            new InteractionEdge("a", "b", 2),
        ]);

        // Assert
        pairs.Select(pair => (pair.UserAId, pair.UserBId)).Should().Equal(("b", "c"), ("a", "b"), ("a", "c"), ("c", "d"));
    }

    [Fact]
    public void FoldDirected_OneSidedPair_HasZeroBalance()
    {
        // Act
        var pair = PairLink.FoldDirected([new InteractionEdge("a", "b", 4)]).Single();

        // Assert
        pair.Should().Be(new PairLink("a", "b", 4, 0, 4, 0.0));
    }

    [Fact]
    public void FoldDirected_SkipsASelfEdge()
    {
        // Act & Assert
        PairLink.FoldDirected([new InteractionEdge("a", "a", 2)]).Should().BeEmpty();
    }
}
