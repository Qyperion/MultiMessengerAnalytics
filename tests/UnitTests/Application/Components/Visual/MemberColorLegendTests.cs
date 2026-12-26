using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class MemberColorLegendTests
{
    [Fact]
    public void BuildLegend_ForGroup_MakesAVividChipPerDistinctColor_AndCountsTheFoldedTail()
    {
        // Arrange
        var stats = Analyses.Group(14);

        // Act
        var realUsers = stats.UsersStatistics.Where(u => u.User != null).ToList();

        // Assert
        realUsers.Count.Should().BeGreaterThan(UserColorsPalette.TopColorCount, "the fixture must have a folded tail");

        var (chips, othersCount, allMessages) = MemberColorLegendComponent.BuildLegend(stats);

        chips.Should().HaveCount(UserColorsPalette.TopColorCount);
        othersCount.Should().Be(realUsers.Count - UserColorsPalette.TopColorCount);
        allMessages.Should().BeGreaterThan(0);

        chips.Select(c => c.Messages).Should().BeInDescendingOrder();
        chips[0].Color.Should().Be(UserColorsPalette.Primary);
        chips.Select(c => c.Color).Should().OnlyHaveUniqueItems();
        chips.Should().NotContain(c => c.Color == UserColorsPalette.Others);
        chips.Should().OnlyContain(c => c.Name.Length > 0);
    }

    [Fact]
    public void BuildLegend_ChipsMatchTheSharedColorMap_ByNameOrderAndColor()
    {
        // Arrange
        var stats = Analyses.Group(14);
        var colorMap = new GroupPresentationContext(stats).UserColorMap;

        var (chips, _, _) = MemberColorLegendComponent.BuildLegend(stats);

        // Act
        var expectedNames = stats.UsersStatistics
            .Where(u => u.User != null)
            .OrderByDescending(u => u.CountStatistics.MessagesCount)
            .Take(UserColorsPalette.TopColorCount)
            .Select(GroupPresentationContext.ResolveMemberName);

        // Assert
        chips.Select(c => c.Name).Should().Equal(expectedNames);

        var expectedColors = colorMap.Values.Where(color => color != UserColorsPalette.Others);
        chips.Select(c => c.Color).Should().BeEquivalentTo(expectedColors);
    }

    [Fact]
    public void BuildLegend_WithoutATail_HasNoOthers()
    {
        // Arrange
        var stats = Analyses.Group(6);

        // Act
        var realUserCount = stats.UsersStatistics.Count(u => u.User != null);

        // Assert
        realUserCount.Should().BeLessThanOrEqualTo(UserColorsPalette.TopColorCount);

        var (chips, othersCount, _) = MemberColorLegendComponent.BuildLegend(stats);

        chips.Should().HaveCount(realUserCount);
        othersCount.Should().Be(0);
    }

    [Fact]
    public void BuildLegend_ForPrivateDialog_KeepsPrimaryAndSecondary_WithNoOthers()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var (chips, othersCount, _) = MemberColorLegendComponent.BuildLegend(stats);

        // Assert
        chips.Should().HaveCount(2);
        othersCount.Should().Be(0);
        chips.Select(c => c.Color).Should().BeEquivalentTo(
            [UserColorsPalette.Primary, UserColorsPalette.Secondary]);
    }

    [Fact]
    public void FoldChips_BeforeTheRowIsMeasured_ShowsEveryChip()
    {
        // Arrange
        var chips = Chips(5);

        // Act
        var (shown, folded) = MemberColorLegendComponent.FoldChips(chips, fittingCount: null);

        // Assert
        shown.Should().Equal(chips);
        folded.Should().BeEmpty();
    }

    [Fact]
    public void FoldChips_KeepsTheBusiestThatFit_AndFoldsTheRestInOrder()
    {
        // Arrange
        var chips = Chips(12);

        // Act
        var (shown, folded) = MemberColorLegendComponent.FoldChips(chips, fittingCount: 8);

        // Assert
        shown.Should().Equal(chips.Take(8));
        folded.Should().Equal(chips.Skip(8));
    }

    [Theory]
    [InlineData(20, 5, 0)]
    [InlineData(-1, 0, 5)]
    public void FoldChips_ClampsACountMeasuredForOtherChips(int fittingCount, int expectedShown, int expectedFolded)
    {
        // Arrange
        var chips = Chips(5);

        // Act
        var (shown, folded) = MemberColorLegendComponent.FoldChips(chips, fittingCount);

        // Assert
        shown.Should().HaveCount(expectedShown);
        folded.Should().HaveCount(expectedFolded);
    }

    [Fact]
    public void FoldLabel_CountsTheFoldedChips() =>
        MemberColorLegendComponent.FoldLabel(4).Should().Be("+4");

    private static IReadOnlyList<MemberColorChip> Chips(int count) =>
        [.. Enumerable.Range(0, count).Select(i => new MemberColorChip($"Member {i}", UserColorsPalette.ColorAt(i), 100 - i))];
}
