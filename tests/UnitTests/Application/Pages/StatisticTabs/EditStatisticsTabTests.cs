using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class EditStatisticsTabTests
{
    [Fact]
    public void Note_SaysTheEditsAreALowerBound_OnlyWhenTheProviderCannotDateEditsExactly()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var export = new EditsTab(stats, ProviderData.Edits | ProviderData.EditDates);
        var live = new EditsTab(stats, ProviderSets.AllData);
        var withoutEdits = new EditsTab(stats, ProviderData.None);

        // Assert
        export.Note.Should().Be(ProviderSets.NoteFor(ProviderData.ExactEdits));
        live.Note.Should().BeNull();
        withoutEdits.Note.Should().BeNull("how exact the edit dates are means nothing without edits");
    }

    [Fact]
    public void EditsWithoutTimes_KeepTheirCounts_AndLeaveTheTimesOutWithOneNote()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var undated = new EditsTab(stats, ProviderData.Edits);
        var dated = new EditsTab(stats, ProviderData.Edits | ProviderData.EditDates);

        // Assert
        undated.Note.Should().Be(ProviderSets.NoteFor(ProviderData.EditDates), "an edit with no date says nothing of how exactly it is dated");
        undated.Rows.Should().Equal("Total messages", "Edited messages", "Edit %");
        dated.Rows.Should().Contain("Average time to edit");
        undated.Edits!.EditedMessagesCount.Should().Be(dated.Edits!.EditedMessagesCount);
        undated.Edits.AverageTimeToEditMinutes.Should().BeNull();
        undated.Edits.QuickEditsCount.Should().Be(0);
    }

    private sealed class EditsTab : EditStatisticsTabComponent
    {
        public EditsTab(DialogAnalysisResult stats, ProviderData? data)
        {
            Statistics = stats.ToldOnly(data ?? ProviderSets.AllData);
            AppState = ProviderAppState.Telling(data ?? ProviderSets.AllData);
        }

        public string? Note => EditTimesNote;

        public IEnumerable<string> Rows => TableStats.Select(row => row.StatName);

        public EditStatistics? Edits => EditStats;
    }
}
