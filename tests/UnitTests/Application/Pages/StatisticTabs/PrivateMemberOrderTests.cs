using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

/// <summary>A private chat in which the partner leads every ranking.</summary>
public class PrivateMemberOrderTests
{
    private static readonly string[] OwnerFirst = ["me", "lea"];

    [Fact]
    public void DayStarters_ListTheOwnerFirst_AndStillNameThePartnerTheTopOpener()
    {
        // Arrange & Act
        var tab = new Openers(Chat(DialogKind.Private));

        // Assert
        tab.Rows.Should().Equal(OwnerFirst);
        tab.TopOpener.Should().Be("Lea");
        tab.TopCloser.Should().Be("Lea");
    }

    [Fact]
    public void Monologues_ListTheOwnerFirst_InTheTableAndTheLengthBars()
    {
        // Arrange & Act
        var tab = new Monologues(Chat(DialogKind.Private));

        // Assert
        tab.Rows.Should().Equal(OwnerFirst);
        tab.BarNames.Should().Equal("Mira", "Lea");
        tab.TopName.Should().Be("Lea");
    }

    [Fact]
    public void QuestionsRapidFireAndInitiative_ListTheOwnerFirst()
    {
        // Arrange
        var chat = Chat(DialogKind.Private);

        // Act & Assert
        new Questions(chat).Rows.Should().Equal(OwnerFirst);
        new Writing(chat).RapidFireRowIds.Should().Equal(OwnerFirst);
        new Initiative(chat).Rows.Should().Equal(OwnerFirst);
    }

    [Fact]
    public void AGroup_KeepsItsRankings()
    {
        // Arrange
        var group = Chat(DialogKind.Group);
        string[] ranked = ["lea", "me"];

        // Act & Assert
        new Openers(group).Rows.Should().Equal(ranked);
        new Monologues(group).Rows.Should().Equal(ranked);
        new Questions(group).Rows.Should().Equal(ranked);
        new Writing(group).RapidFireRowIds.Should().Equal(ranked);
        new Initiative(group).Rows.Should().Equal(ranked);
    }

    /// <summary>Lea opens and closes three days of four, asks more and writes in longer and quicker runs.</summary>
    private static DialogAnalysisResult Chat(DialogKind kind)
    {
        var messages = new List<Message>();
        var day = new DateTime(2024, 3, 4, 9, 0, 0);
        for (int i = 0; i < 4; i++, day = day.AddDays(1))
        {
            var (first, second) = i == 0 ? ("me", "lea") : ("lea", "me");
            Run(first, day, first == "lea" ? 9 : 5);
            Run(second, day.AddMinutes(10), 1);
            Run(first, day.AddMinutes(20), 1);
        }

        User[] users = [new() { Id = "me", FirstName = "Mira" }, new() { Id = "lea", FirstName = "Lea" }];
        return new DialogAnalysisResult(
            "p", "Lea", messages, users, new StatisticsConfiguration(), kind, participantOrder: OwnerFirst);

        void Run(string author, DateTime at, int count)
        {
            for (int i = 0; i < count; i++)
                messages.Add(TestMessages.Text($"{messages.Count + 1}", author, at.AddSeconds(i * 2), "why?"));
        }
    }

    private sealed class Openers : DailyOpenerTabComponent
    {
        public Openers(DialogAnalysisResult stats) => (AppState, Statistics) = (new ScopedAppState(), stats);

        public IEnumerable<string> Rows => OpenCloseViewModels.Select(row => row.UserId);
        public string TopOpener => TopOpenerName;
        public string TopCloser => TopCloserName;
    }

    private sealed class Monologues : MonologueTabComponent
    {
        public Monologues(DialogAnalysisResult stats) => (AppState, Statistics) = (new ScopedAppState(), stats);

        public IEnumerable<string> Rows => UserViewModels.Select(row => row.UserId);
        public IReadOnlyList<string> BarNames => BucketUserNames;
        public string TopName => TopMonologuistName;
    }

    private sealed class Questions : QuestionsTabComponent
    {
        public Questions(DialogAnalysisResult stats) => (AppState, Statistics) = (new ScopedAppState(), stats);

        public IEnumerable<string> Rows => UserRows.Select(row => row.UserId);
    }

    private sealed class Writing : WritingAnalysisTabComponent
    {
        public Writing(DialogAnalysisResult stats) => (AppState, Statistics) = (new ScopedAppState(), stats);

        public IEnumerable<string> RapidFireRowIds => RapidFireRows.Select(row => row.UserId);
    }

    private sealed class Initiative : InitiativeTabComponent
    {
        public Initiative(DialogAnalysisResult stats) => (AppState, Statistics) = (new ScopedAppState(), stats);

        public IEnumerable<string?> Rows => InitiativeViewModels.Select(row => row.UserId);
    }
}
