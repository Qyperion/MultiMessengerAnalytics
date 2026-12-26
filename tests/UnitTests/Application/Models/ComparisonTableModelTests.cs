using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ComparisonTableModelTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    private static readonly TableStatItem MessagesRow = new(
        "Messages", stats => stats.CountStatistics.MessagesCount.ToString(CultureInfo.InvariantCulture), "Every message",
        stats => stats.CountStatistics.MessagesCount);

    [Fact]
    public void ForUsers_PrivateChat_ListsTheParticipantsThenTheRatioThenAll()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "a", "a", "b");

        // Act
        var model = ComparisonTableModel.ForUsers([MessagesRow], stats.UsersStatistics);

        // Assert
        model.Columns.Select(column => column.Title).Should().Equal("A", "B", ParticipantRatio.ColumnTitle, ChartStatistics.AllSeriesName);
        model.Columns[2].Kind.Should().Be(ComparisonColumnKind.Ratio);
        model.Columns[2].Hint.Should().NotBeNullOrEmpty();
        model.Rows.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ComparisonRow("Messages", ["3", "1", "3.00×", "4"], "Every message"));
    }

    [Fact]
    public void ForUsers_ParticipantsAlone_HaveNoTotalColumn()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Act
        var model = ComparisonTableModel.ForUsers(
            [MessagesRow], ComparisonColumns.Participants(stats.UsersStatistics));

        // Assert
        model.Columns.Select(column => column.Title).Should().Equal("A", "B", ParticipantRatio.ColumnTitle);
        model.Rows.Single().Cells.Should().HaveCount(model.Columns.Count);
    }

    [Fact]
    public void ForUsers_ThreeParticipants_HaveNoRatioColumn()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "b", "c");

        // Act
        var model = ComparisonTableModel.ForUsers([MessagesRow], stats.UsersStatistics);

        // Assert
        model.Columns.Should().NotContain(column => column.Kind == ComparisonColumnKind.Ratio);
        model.Columns.Select(column => column.Title).Should().Equal("A", "B", "C", ChartStatistics.AllSeriesName);
        model.Rows.Single().Cells.Should().HaveCount(model.Columns.Count);
    }
}
