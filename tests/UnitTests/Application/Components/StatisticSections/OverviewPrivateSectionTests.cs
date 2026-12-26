using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.StatisticSections;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.StatisticSections;

public class OverviewPrivateSectionTests
{
    [Theory]
    [InlineData(DistributionScaleMode.Absolute)]
    [InlineData(DistributionScaleMode.Percent)]
    public void MessageLengthDistribution_DrawsTheTwoMembers_WithoutAnAllLine(DistributionScaleMode scale)
    {
        // Arrange
        var section = new Section(Analyses.Private(), scale);

        // Act
        var series = section.Series;

        // Assert
        series.Should().HaveCount(2);
        series.Should().OnlyContain(line => line.UserId != null);
        series.Select(line => line.SeriesName).Should().NotContain(ChartStatistics.AllSeriesName);
    }

    [Theory]
    [InlineData(DistributionScaleMode.Absolute)]
    [InlineData(DistributionScaleMode.Percent)]
    public void MessageLengthDistribution_MirrorsTheTwoMembers_OverTheSameRanges(DistributionScaleMode scale)
    {
        // Arrange
        var section = new Section(Analyses.Private(), scale);

        // Act
        var bars = section.Mirrored;

        // Assert
        var series = section.Series;
        bars.Should().NotBeNull();
        bars!.Left.Points.Select(point => point.Category).Should().Equal(series[0].Points.Select(point => point.X));
        bars.Right.Points.Select(point => point.Value).Should().Equal(series[1].Points.Select(point => point.Y));
        bars.Rows.Should().Be(series[0].Points.Count);
        bars.Peak.Should().Be(series.SelectMany(line => line.Points).Max(point => point.Y));
        section.Mirrored.Should().BeSameAs(bars, "a new instance would redraw the chart on every render");
    }

    [Theory]
    [InlineData("u1,u2", "u1,u2,")]
    [InlineData("u1", "u1")]
    public void Tables_PutThePeopleBeforeTheWholeChat_AndLeaveItOutBesideOnePerson(string authors, string columns)
    {
        // Arrange
        var messages = authors.Split(',').Select((author, index) => TestMessages.Text($"{index}", author, new DateTime(2024, 1, 1, 12, index, 0)));
        var section = new Section(Analyses.PrivateChat("p", "Private", [.. messages], TestUsers.AliceAndBob()), DistributionScaleMode.Absolute);

        // Act & Assert
        section.ColumnMembers.Should().Equal(columns.Split(','));
    }

    [Fact]
    public void MessageLengthDistribution_NamesItsRangesInTheRegionalFormat()
    {
        // Arrange — the longest message makes the last range end past a thousand chars.
        using var _ = CultureScope.Invariant();
        var users = MessagesBuilder.Authors();
        var messages = Enumerable.Range(0, 40)
            .Select(index => new Message
            {
                FromId = users[index % 2].Id,
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2024, 1, 1, 12, 0, 0).AddMinutes(index),
                Text = new string('a', index == 39 ? 1500 : index % 10 + 1),
            })
            .ToList();
        var section = new Section(Analyses.PrivateChat("p", "Private", messages, users), DistributionScaleMode.Absolute);

        // Act
        var labels = section.Series[0].Points.Select(point => point.X).ToList();

        // Assert
        labels[^1].Should().EndWith("–1,500");
        section.Mirrored!.Left.Points.Select(point => point.Category).Should().Equal(labels);
    }

    [Fact]
    public void MessageLengthDistribution_OfASingleAuthor_KeepsTheLines()
    {
        // Arrange
        var section = new Section(Analyses.OneMessagePerAuthor(DialogKind.Private, "1"), DistributionScaleMode.Absolute);

        // Act
        var bars = section.Mirrored;

        // Assert
        bars.Should().BeNull();
    }

    [Theory]
    [InlineData("", 2)]
    [InlineData("hello", 0)]
    public async Task ChartsOfCharacters_InAChatWithoutAWord_SayThereIsNoneToDraw(string caption, int notes)
    {
        // Arrange
        Message[] messages = [Photo("1", "u1", caption), Photo("2", "u2", caption)];
        var statistics = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var markup = await host.RenderAsync(
            typeof(CountStatisticsTab), new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = statistics }, []);

        // Assert
        Regex.Count(markup, "No text messages in this chat").Should().Be(notes);
    }

    private static Message Photo(string id, string author, string caption)
    {
        var photo = TestMessages.Text(id, author, new DateTime(2024, 1, 1, 12, 0, 0), caption);
        photo.Media = new() { Type = MediaType.Photo };
        return photo;
    }

    private sealed class Section : OverviewPrivateSectionComponent
    {
        public Section(DialogAnalysisResult statistics, DistributionScaleMode scale)
        {
            Statistics = statistics;
            LengthDistributionScale = scale;
        }

        public IReadOnlyList<ChartSeries> Series => LengthDistributionSeries;

        public MirroredBars? Mirrored => MirroredLengthDistribution;

        /// <summary>Empty for the whole chat.</summary>
        public IReadOnlyList<string> ColumnMembers => [.. TableUsersStatistics.Select(user => user.User?.Id ?? string.Empty)];
    }
}
