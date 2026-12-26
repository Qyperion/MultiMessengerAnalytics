using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class TablePaginationTests
{
    [Fact]
    public void TotalLabel_CountsRows_ByDefault()
    {
        // Arrange
        var pager = new PagerProbe();

        // Act & Assert
        pager.Label(from: 11, to: 20, total: 100).Should().Be("11–20 of 100 rows");
    }

    [Theory]
    [InlineData(229, "1–10 of 229 hosts")]
    [InlineData(1, "1–1 of 1 host")]
    public void TotalLabel_AgreesTheUnitWithTheTotal(int total, string expected)
    {
        // Arrange
        var pager = new PagerProbe(unit: "host");

        // Act & Assert
        pager.Label(from: 1, to: Math.Min(10, total), total: total).Should().Be(expected);
    }

    [Fact]
    public void TotalLabel_TakesAnIrregularPlural()
    {
        // Arrange
        var pager = new PagerProbe(unit: "entry", unitPlural: "entries");

        // Act & Assert
        pager.Label(from: 1, to: 10, total: 42).Should().Be("1–10 of 42 entries");
    }

    [Theory]
    [InlineData(TablePaginationComponent.SizeChoiceAbove, false)]
    [InlineData(TablePaginationComponent.SizeChoiceAbove + 1, true)]
    public void SizeChoice_ShowsOnlyPastTheBoundary(int total, bool shown)
    {
        // Arrange & Act
        var pager = new PagerProbe(total: total);

        // Assert
        pager.OffersSizes.Should().Be(shown);
    }

    [Fact]
    public void SizeChoice_StaysHidden_WhenTheTableFixesItsPageSize()
    {
        // Arrange & Act
        var pager = new PagerProbe(total: 3_698, offersPageSizes: false);

        // Assert
        pager.OffersSizes.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 10, false)]
    [InlineData(2, 10, false)]
    [InlineData(10, 10, false)]
    [InlineData(11, 10, true)]
    public void Pager_ShowsOnlyWhenTheRowsSpillPastOnePage(int total, int pageSize, bool shown)
    {
        // Arrange & Act
        var pager = new PagerProbe(total: total, pageSize: pageSize);

        // Assert
        pager.Shown.Should().Be(shown);
    }

    [Fact]
    public void Pager_Stays_WhileTheSizeChoiceCanTakeASmallerPageBack()
    {
        // Arrange & Act
        var pager = new PagerProbe(total: TablePaginationComponent.SizeChoiceAbove + 10, pageSize: 100);

        // Assert
        pager.Shown.Should().BeTrue();
    }

    [Theory]
    [InlineData(16, 4, true)]
    [InlineData(5, 4, true)]
    [InlineData(16, 2, false)]
    [InlineData(0, 4, false)]
    public async Task RowsGrownFewerThanThePageShown_TurnTheTableToItsFirstPage(int total, int page, bool turned)
    {
        // Arrange
        List<int> pages = [];
        var pager = new PagerProbe(
            total: total, current: page, onChange: EventCallback.Factory.Create<PaginationEventArgs>(this, args => pages.Add(args.Page)));

        // Act
        await pager.TakeParametersAsync();

        // Assert
        pages.Should().Equal(turned ? [1] : []);
    }

    private sealed class PagerProbe : TablePaginationComponent
    {
        public Task TakeParametersAsync() => OnParametersSetAsync();

        public PagerProbe(
            int total = 0, int pageSize = 10, string unit = "row", string? unitPlural = null, bool offersPageSizes = true,
            int current = 1, EventCallback<PaginationEventArgs> onChange = default)
        {
            Current = current;
            OnChange = onChange;
            Total = total;
            PageSize = pageSize;
            Unit = unit;
            UnitPlural = unitPlural;
            OffersPageSizes = offersPageSizes;
        }

        public bool OffersSizes => ShowSizeChanger;

        public bool Shown => IsShown;

        public string Label(int from, int to, int total) => TotalLabel(new PaginationTotalContext(total, (from, to)));
    }
}
