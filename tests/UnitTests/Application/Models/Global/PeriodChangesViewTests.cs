using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class PeriodChangesViewTests
{
    // A summary named like its id reads as having no name.
    private const string NamePrefix = "Chat ";

    private static readonly DateTime LastActiveDay = new(2024, 6, 30);

    private static ChatSummary Chat(string id, int before, int now, bool startsInWindow = false)
    {
        var days = new List<(DateTime Day, int Count)>();
        if (!startsInWindow)
            days.Add((new DateTime(2024, 1, 1), 1));
        if (before > 0)
            days.Add((new DateTime(2024, 5, 10), before));
        if (now > 0)
            days.Add((new DateTime(2024, 6, 10), now));
        return Summaries.FromDays(id, days) with { Name = NamePrefix + id };
    }

    private static PeriodChangesView View(params ChatSummary[] chats)
    {
        var anchor = Summaries.FromDays("anchor", [(new DateTime(2024, 1, 1), 1), (LastActiveDay, 1)]) with { Name = NamePrefix + "anchor" };
        return PeriodChangesView.Of(Summaries.Result([.. chats, anchor]), new HashSet<string>(StringComparer.Ordinal), 30)!;
    }

    [Fact]
    public void Rows_ListEachChatOnce_FromTheBiggestGrowthToTheBiggestFall()
    {
        // Act
        var view = View(
            Chat("rise", 20, 60),
            Chat("new", 0, 30, startsInWindow: true),
            Chat("fall", 40, 25),
            Chat("silent", 30, 0));

        // Assert
        view.Rows.Select(row => (row.Name[NamePrefix.Length..], row.Delta)).Should().Equal(
            ("rise", 40), ("new", 30), ("anchor", 1), ("fall", -15), ("silent", -30));
    }

    [Fact]
    public void Notes_TellNewTopAndSilentChats_AndAGrowerAloneHasNone()
    {
        // Act
        var rows = View(
                Chat("rise", 20, 60),
                Chat("new", 0, 30, startsInWindow: true),
                Chat("silent", 30, 0))
            .Rows.ToDictionary(row => row.Name[NamePrefix.Length..]);

        // Assert
        rows["rise"].Notes.Should().BeEmpty();
        rows["new"].Notes.Should().Equal(PeriodChangesView.NewNote, PeriodChangesView.JoinedTopNote);
        rows["silent"].Notes.Should().Equal(PeriodChangesView.LeftTopNote, PeriodChangesView.WentSilentNote);
    }

    [Fact]
    public void AScopeThatBeganInsideTheWindowBefore_IsComparedInNoPercent_AndSaysWhenItBegan()
    {
        // Arrange — ten messages every day for 400 days.
        var steady = Summaries.FromDays(
            "steady", Enumerable.Range(0, 400).Select(day => (LastActiveDay.AddDays(-day), 10))) with
        { Name = NamePrefix + "steady" };
        var result = Summaries.Result(steady);
        using var culture = CultureScope.Invariant();

        // Act
        var year = PeriodChangesView.Of(result, new HashSet<string>(StringComparer.Ordinal), 365)!;
        var month = PeriodChangesView.Of(result, new HashSet<string>(StringComparer.Ordinal), 30)!;

        // Assert
        (year.Changes.MessagesBefore, year.Changes.MessagesNow, year.Changes.MessagesChangePercentage).Should().Be((350, 3_650, null));
        var row = year.Rows.Should().ContainSingle().Subject;
        row.ChangePercentage.Should().BeNull();
        row.Notes.Should().BeEmpty("the note of the whole scope tells it once");
        year.PartialWindowNote.Should().Be(
            $"The first chat began on {DateFormat.Day(LastActiveDay.AddDays(-399))}, so the window before holds only 35 of its 365 days " +
            "and nothing is compared in percent.");
        month.Changes.MessagesChangePercentage.Should().Be(0);
        month.PartialWindowNote.Should().BeNull();
    }

    [Fact]
    public void AChatThatBeganInsideTheWindowBefore_OfAnOlderScope_HasNoPercent_AndSaysWhenItBegan()
    {
        // Arrange — the scope's anchor began months earlier; one more chat begins right with the window before.
        var windowBefore = LastActiveDay.AddDays(-59);
        var young = Summaries.FromDays("young", [(windowBefore.AddDays(1), 25), (LastActiveDay, 100)]) with { Name = NamePrefix + "young" };
        var whole = Summaries.FromDays("whole", [(windowBefore, 25), (LastActiveDay, 100)]) with { Name = NamePrefix + "whole" };

        // Act
        var view = View(young, whole);

        // Assert
        var rows = view.Rows.ToDictionary(row => row.Name[NamePrefix.Length..]);
        rows["young"].ChangePercentage.Should().BeNull();
        rows["young"].Notes.Should().Equal(PeriodChangesView.BeganNote(windowBefore.AddDays(1)));
        rows["whole"].ChangePercentage.Should().Be(300);
        rows["whole"].Notes.Should().BeEmpty();
        view.Changes.MessagesChangePercentage.Should().NotBeNull("the scope itself is older");
        view.PartialWindowNote.Should().BeNull();
    }

    [Fact]
    public void AScopeThatBeganInTheWindowItself_IsAllNew_WithoutTheNote()
    {
        // Act
        var view = PeriodChangesView.Of(
            Summaries.Result(Summaries.FromDays("new", [(LastActiveDay.AddDays(-3), 5), (LastActiveDay, 5)])),
            new HashSet<string>(StringComparer.Ordinal), 30)!;

        // Assert
        view.Changes.MessagesChangePercentage.Should().BeNull();
        view.PartialWindowNote.Should().BeNull();
    }

    [Fact]
    public void ThePercentage_ComesFromTheWindowBefore_AndANewChatHasNone()
    {
        // Act
        var rows = View(Chat("rise", 20, 25), Chat("new", 0, 30, startsInWindow: true)).Rows.ToDictionary(row => row.Name[NamePrefix.Length..]);

        // Assert
        rows["rise"].ChangePercentage.Should().Be(25);
        rows["new"].ChangePercentage.Should().BeNull();
        rows["rise"].Trend.Should().HaveCount(20);
    }
}
