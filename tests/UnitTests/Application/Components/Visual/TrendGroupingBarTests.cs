using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class TrendGroupingBarTests
{
    [Fact]
    public void WithoutAGuard_EveryStepCanBePicked()
    {
        // Arrange
        var bar = new Bar();

        // Act & Assert
        bar.Groupings.Should().Equal(Enum.GetValues<ActivityChartGrouping>());
        bar.Groupings.Where(bar.Disabled).Should().BeEmpty();
        bar.HasHint.Should().BeFalse();
    }

    [Fact]
    public void AGuardedStep_IsDisabled_AndTheBarExplainsWhy()
    {
        // Arrange
        var bar = new Bar(isDisabled: grouping => grouping == ActivityChartGrouping.Day);

        // Act & Assert
        bar.Disabled(ActivityChartGrouping.Day).Should().BeTrue();
        bar.Disabled(ActivityChartGrouping.Month).Should().BeFalse();
        bar.HasHint.Should().BeTrue();
    }

    [Fact]
    public void AGuardedStepTheBarDoesNotOffer_NeedsNoHint()
    {
        // Arrange
        var bar = new Bar(
            isDisabled: grouping => grouping == ActivityChartGrouping.Day,
            groupings: [ActivityChartGrouping.Month, ActivityChartGrouping.Year]);

        // Act & Assert
        bar.HasHint.Should().BeFalse();
    }

    private sealed class Bar : TrendGroupingBarComponent<ActivityChartGrouping>
    {
        public Bar(Func<ActivityChartGrouping, bool>? isDisabled = null, IReadOnlyList<ActivityChartGrouping>? groupings = null)
        {
            IsDisabled = isDisabled;
            if (groupings is not null)
                Groupings = groupings;
        }

        public bool Disabled(ActivityChartGrouping grouping) => IsGroupingDisabled(grouping);

        public bool HasHint => AnyGroupingDisabled;
    }
}
