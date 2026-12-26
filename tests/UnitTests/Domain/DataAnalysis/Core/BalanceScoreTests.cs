using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class BalanceScoreTests
{
    [Fact]
    public void EvenSplit_ScoresOne()
    {
        BalanceScore.FromSharePercentages([25, 25, 25, 25], userCount: 4).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void OneUserTakingEverything_ScoresZero()
    {
        BalanceScore.FromSharePercentages([100, 0, 0], userCount: 3).Should().BeApproximately(0, 1e-9);
    }

    [Fact]
    public void TwoUsers_ScoreOneMinusTheShareGap()
    {
        BalanceScore.FromSharePercentages([70, 30], userCount: 2).Should().BeApproximately(0.6, 1e-9);
    }

    [Fact]
    public void ThreeUsers_NormalizeTheDistanceByItsMaximum()
    {
        BalanceScore.FromSharePercentages([50, 30, 20], userCount: 3).Should().BeApproximately(0.75, 1e-9);
    }

    [Fact]
    public void FewerThanTwoUsers_ScoreZero()
    {
        BalanceScore.FromSharePercentages([100], userCount: 1).Should().Be(0);
    }
}
