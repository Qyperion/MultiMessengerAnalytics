using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class MonologueTabTests
{
    private const int TopK = GroupPresentationContext.DefaultTopK;

    [Fact]
    public void Private_DistributionSeriesAndBars_TakeEachParticipantsColor()
    {
        // Arrange
        var probe = new MonologueProbe(Analyses.Private());

        // Act
        probe.Init();

        // Assert
        var expected = probe.Contributing.Select(result => probe.ColorMap[result.UserId]).ToList();
        expected.Should().Contain([UserColorsPalette.Primary, UserColorsPalette.Secondary]);
        probe.BucketColors.Should().Equal(expected);
        probe.Bars.Select(probe.BarColor).Should().Equal(probe.Bars.Select(model => probe.ColorMap[model.UserId]));
    }

    [Fact]
    public void Group_DistributionSeries_KeepMemberColors_NeverGrayAShownMember_AndPaintTheFoldedTailNeutral()
    {
        // Arrange
        var probe = new MonologueProbe(Analyses.Group(50, serviceMessages: true));

        // Act
        probe.Init();

        // Assert
        var ranked = probe.Contributing
            .OrderByDescending(result => result.MonologuesCount)
            .ThenByDescending(result => result.LongestMonologueLength)
            .ToList();
        ranked.Count.Should().BeGreaterThan(TopK, "the fixture must fold a tail");

        var shown = ranked.Take(TopK).ToList();
        probe.BucketColors.Should().Equal(UserColorsPalette
            .ShownMemberColors(probe.ColorMap, [.. shown.Select(result => (string?)result.UserId)])
            .Append(UserColorsPalette.Others));
        probe.BucketColors.Take(TopK).Should().NotContain(UserColorsPalette.Others).And.OnlyHaveUniqueItems();
        shown.Where(result => probe.ColorMap[result.UserId] != UserColorsPalette.Others)
            .Select(result => probe.BucketColors[shown.IndexOf(result)])
            .Should().Equal(shown
                .Where(result => probe.ColorMap[result.UserId] != UserColorsPalette.Others)
                .Select(result => probe.ColorMap[result.UserId]));
    }

    [Fact]
    public void LengthDistribution_LabelsItsValuesInEveryScale()
    {
        // Arrange
        var probe = new MonologueProbe(Analyses.Private());
        probe.Init();

        // Act & Assert
        probe.StackTotalsShown.Should().BeTrue();
        probe.StackTotalsFormatter.Should().Be(ApexFormatterJs.DataLabel);
        probe.BarsLabeled.Should().BeFalse();

        probe.Scale(DistributionScaleMode.Percent);
        probe.StackTotalsShown.Should().BeTrue("a column's share of all monologues differs from column to column");
        probe.StackTotalsFormatter.Should().Be(ApexFormatterJs.PercentFixedFloored(2));
        probe.BarsLabeled.Should().BeFalse();

        probe.Scale(DistributionScaleMode.Log);
        probe.StackTotalsShown.Should().BeFalse("a log scale draws the members side by side");
        probe.BarsLabeled.Should().BeTrue();

        probe.Scale(DistributionScaleMode.Absolute);
        probe.StackTotalsShown.Should().BeTrue();
        probe.BarsLabeled.Should().BeFalse();
    }

    private sealed class MonologueProbe : MonologueTabComponent
    {
        public MonologueProbe(DialogAnalysisResult statistics)
        {
            AppState = new ScopedAppState();
            Statistics = statistics;
        }

        public bool StackTotalsShown => BucketChartOptions.PlotOptions.Bar.DataLabels.Total.Enabled == true;

        public string StackTotalsFormatter => BucketChartOptions.PlotOptions.Bar.DataLabels.Total.Formatter;

        public bool BarsLabeled => BucketBarsLabeled;

        public void Scale(DistributionScaleMode mode)
        {
            BucketScaleMode = mode;
            ApplyBucketScale();
        }

        public void Init() => OnParametersSet();

        public IReadOnlyDictionary<string, string> ColorMap => GetUserColorMap();

        public IReadOnlyList<MonologueUserResult> Contributing =>
            Monologue.UsersResults.Where(result => result.MonologuesCount > 0).ToList();

        public IReadOnlyList<string> BucketColors => BucketChartOptions.Colors;

        public IReadOnlyList<MonologueUserViewModel> Bars => UserViewModels;

        public string BarColor(MonologueUserViewModel model) => UserColor(model);
    }
}
