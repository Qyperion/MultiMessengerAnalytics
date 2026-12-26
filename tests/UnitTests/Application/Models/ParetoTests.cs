using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ParetoTests
{
    [Fact]
    public void Of_OrdersTheBarsBiggestFirst_AndAddsTheirSharesUp()
    {
        // Act
        var pareto = Pareto.Of([Item("Cy", 10), Item("Ann", 60), Item("Bob", 30)]);

        // Assert
        pareto.Bars.Select(bar => bar.Name).Should().Equal("Ann", "Bob", "Cy");
        pareto.Bars.Select(bar => bar.CumulativeShare).Should().Equal(60, 90, 100);
        pareto.Total.Should().Be(100);
    }

    [Theory]
    [InlineData(new double[] { 60, 30, 10 }, 2)]
    [InlineData(new double[] { 80, 15, 5 }, 1)]
    [InlineData(new double[] { 79, 1, 20 }, 2)]
    [InlineData(new double[] { 25, 25, 25, 25 }, 4)]
    public void Of_CountsTheBarsItTakesToReachTheMajorityShare(double[] values, int expectedCount)
    {
        // Act
        var pareto = Pareto.Of(values.Select((value, index) => Item($"M{index}", value)));

        // Assert
        pareto.MajorityCount.Should().Be(expectedCount);
        pareto.MajorityBar.Should().BeSameAs(pareto.Bars[expectedCount - 1]);
    }

    [Fact]
    public void Of_AllEqual_KeepsTheGivenOrder_AndClosesOnTheWhole()
    {
        // Act
        var pareto = Pareto.Of([Item("Ann", 1), Item("Bob", 1), Item("Cy", 1)]);

        // Assert
        pareto.Bars.Select(bar => bar.Name).Should().Equal("Ann", "Bob", "Cy");
        pareto.Bars[^1].CumulativeShare.Should().Be(100);
        pareto.MajorityCount.Should().Be(3);
    }

    [Fact]
    public void Of_LeavesOutContributorsOfNothing()
    {
        // Act
        var pareto = Pareto.Of([Item("Ann", 5), Item("Bob", 0), Item("Cy", 3)]);

        // Assert
        pareto.Bars.Select(bar => bar.Name).Should().Equal("Ann", "Cy");
    }

    [Fact]
    public void Of_OneContributor_IsTheWholeAlone_WithoutASpread()
    {
        // Act
        var pareto = Pareto.Of([Item("Ann", 42)]);

        // Assert
        pareto.HasSpread.Should().BeFalse();
        pareto.Bars.Should().ContainSingle().Which.CumulativeShare.Should().Be(100);
        pareto.MajorityCount.Should().Be(1);
    }

    [Fact]
    public void Of_Nothing_IsEmpty()
    {
        // Act
        var pareto = Pareto.Of([Item("Ann", 0)]);

        // Assert
        pareto.Should().BeSameAs(Pareto.Empty);
        pareto.MajorityBar.Should().BeNull();
        pareto.HasSpread.Should().BeFalse();
    }

    [Fact]
    public void Of_NumbersANameThatRepeats_SoEveryBarHasItsOwnPlaceOnTheAxis()
    {
        // Act
        var pareto = Pareto.Of([Item("Sasha", 5), Item("Ann", 4), Item("Sasha", 3), Item("Sasha", 1)]);

        // Assert
        pareto.Bars.Select(bar => bar.Name).Should().Equal("Sasha", "Ann", "Sasha (2)", "Sasha (3)");
    }

    [Fact]
    public void FoldTail_StacksTheBarsPastTheKeptShareIntoOneLastBar()
    {
        // Arrange — 40, 30, 20 reach 90 %; ten bars of 1 follow.
        var pareto = Pareto.Of([Item("A", 40), Item("B", 30), Item("C", 20), .. Enumerable.Range(1, 10).Select(index => Item($"T{index}", 1))]);

        // Act
        var folded = pareto.FoldTail(keptShare: 92, mostBars: 6, count => $"Others ({count})", "#bfbfbf");

        // Assert — the bar that crosses 92 % is the fifth.
        folded.Bars.Select(bar => bar.Name).Should().Equal("A", "B", "C", "T1", "T2", "Others (8)");
        folded.Bars[^1].Should().Be(new ParetoBar("Others (8)", 8, "#bfbfbf", 100, IsRest: true));
        folded.Bars.SkipLast(1).Should().OnlyContain(bar => !bar.IsRest);
        folded.ContributorCount.Should().Be(13);
        folded.Total.Should().Be(100);
        folded.MajorityCount.Should().Be(3);
        folded.MajorityBar!.Name.Should().Be("C");
        folded.NamedShare.Should().Be(92);
    }

    [Fact]
    public void FoldTail_KeepsNoMoreBarsThanAChartCanName_ButNeverCutsTheMajorityBar()
    {
        // Arrange — twenty equal bars: 95 % takes nineteen of them, 80 % takes sixteen.
        var pareto = Pareto.Of(Enumerable.Range(1, 20).Select(index => Item($"M{index}", 5)));

        // Act
        var capped = pareto.FoldTail(keptShare: 95, mostBars: 17, count => $"Others ({count})", "#bfbfbf");
        var majorityFirst = pareto.FoldTail(keptShare: 95, mostBars: 10, count => $"Others ({count})", "#bfbfbf");

        // Assert
        capped.Bars.Should().HaveCount(18).And.Contain(bar => bar.Name == "Others (3)");
        majorityFirst.Bars.Should().HaveCount(17).And.Contain(bar => bar.Name == "Others (4)");
        majorityFirst.MajorityBar.Should().BeSameAs(majorityFirst.Bars[15]);
        capped.NamedShare.Should().Be(85, "the chart ran out of names before the kept share");
        majorityFirst.NamedShare.Should().Be(80);
    }

    [Fact]
    public void FoldTail_LeavesAChartWhole_WhenItsBarsFitOrTheTailIsOneBar()
    {
        // Arrange
        var few = Pareto.Of([Item("A", 60), Item("B", 30), Item("C", 10)]);
        var oneBeyond = Pareto.Of([Item("A", 50), Item("B", 30), Item("C", 19), Item("D", 1)]);

        // Act & Assert
        few.FoldTail(95, mostBars: 3, count => $"Others ({count})", "#bfbfbf").Should().BeSameAs(few);
        oneBeyond.FoldTail(95, mostBars: 3, count => $"Others ({count})", "#bfbfbf").Should().BeSameAs(oneBeyond);
        few.ContributorCount.Should().Be(3);
        few.NamedShare.Should().BeNull("every bar has a name");
    }

    [Fact]
    public void MajorityLabel_CountsEveryContributor_AndAgreesTheVerbWithTheMajority()
    {
        // Arrange
        var one = Pareto.Of([Item("A", 90), Item("B", 10)]);
        var folded = Pareto.Of(Enumerable.Range(1, 20).Select(index => Item($"M{index}", 5)))
            .FoldTail(keptShare: 95, mostBars: 10, count => $"Others ({count})", "#bfbfbf");

        // Act & Assert
        one.MajorityLabel("member", "writes", "write").Should().Be("1 of 2 members writes 80%");
        folded.MajorityLabel("chat", "holds", "hold").Should().Be("16 of 20 chats hold 80%");
    }

    [Fact]
    public void Reading_NamesTheMajorityShare()
    {
        Pareto.Reading("chat", "my messaging").Should().Contain("where the line reaches 80% — the fewer chats it takes")
            .And.EndWith("the more a few carry my messaging.");
    }

    private static ParetoItem Item(string name, double value) => new(name, value, "#1890ff");
}
