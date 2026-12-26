using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class ReplyStatisticsTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void ChainLength_WithoutAReply_ReadsADash_WithNoUnit()
    {
        // Arrange & Act
        var tab = new Probe(Analysis(TestMessages.Text("1", "a", Start), TestMessages.Text("2", "b", Start.AddMinutes(1))));

        // Assert
        tab.ChainText.Should().Be("—");
        tab.ChainUnit.Should().BeNull();
    }

    [Fact]
    public void ChainLength_WithAReply_ReadsTheAverageInMessages()
    {
        // Arrange & Act
        var tab = new Probe(Analysis(TestMessages.Text("1", "a", Start), TestMessages.Text("2", "b", Start.AddMinutes(1), replyTo: "1")));

        // Assert
        tab.ChainText.Should().Be(NumberFormat.Average(tab.AverageChainLength));
        tab.ChainUnit.Should().Be("messages");
    }

    [Fact]
    public void AReplyWhoseOriginalIsNotShown_HasNoChain_AndNoTimeToChart()
    {
        // Arrange
        var statistics = Analysis(TestMessages.Text("1", "a", Start), TestMessages.Text("2", "b", Start.AddMinutes(1), replyTo: "0"));

        // Act
        var tab = new Probe(statistics);
        var inAPeriod = new Probe(statistics) { PageShownPeriod = new ShownPeriod(AnalysisPeriod.OfYear(2024), new DateOnly(2026, 12, 24)) };
        var withoutReplies = new Probe(Analysis(TestMessages.Text("1", "a", Start)));

        // Assert
        tab.ChainText.Should().Be("—");
        tab.ChainUnit.Should().BeNull();
        tab.LongestChain.Should().BeNull();
        tab.NoTimesText.Should().Be("No reply answers a message of the loaded history, so there is no response time to chart.");
        inAPeriod.NoTimesText.Should().Be("No reply answers a message in 2024, so there is no response time to chart.");
        withoutReplies.NoTimesText.Should().Be("No explicit replies, so there is no response time to chart.");
    }

    [Fact]
    public void ExplicitRepliesNote_OfAPairOfGroupMembers_SaysOnlyTheirRepliesToEachOtherCount()
    {
        // Arrange
        var statistics = Analysis(TestMessages.Text("1", "a", Start));

        // Act
        var chat = new Probe(statistics).Note;
        var pair = new Probe(statistics) { IsPairOfGroupMembers = true }.Note;

        // Assert
        chat.Should().Contain("replies to one's own messages included");
        pair.Should().Contain("of these two to each other").And.NotContain("one's own messages");
    }

    [Fact]
    public void TurnsAnswered_ExplainsATurn_WithTheSessionPauseOfTheChat()
    {
        // Arrange
        var configuration = new StatisticsConfiguration { SessionPauseThreshold = TimeSpan.FromMinutes(45) };

        // Act
        var tab = new Probe(
            new DialogAnalysisResult("d", "Dialog", [TestMessages.Text("1", "a", Start)], Users, configuration, DialogKind.Private));

        // Assert
        tab.LatencyRows.Single(row => row.StatName == "Turns answered").Tooltip
            .Should().Contain("a pause of at least 45 min").And.StartWith("Someone answers a turn");
    }

    [Fact]
    public void EveryRowReadInTime_IsADuration_SoItsRatioFollowsTheRuleOfDurations()
    {
        // Arrange & Act
        var tab = new Probe(Analysis(TestMessages.Text("1", "a", Start), TestMessages.Text("2", "b", Start.AddMinutes(1))));

        // Assert
        tab.LatencyRows.Where(row => row.IsDuration).Select(row => row.StatName)
            .Should().Equal("Median response", "Average response", "Fastest response", "90th percentile");
        tab.ReplyRows.Where(row => row.IsDuration).Select(row => row.StatName)
            .Should().Equal("Average response time", "Median response time", "Fastest response", "Slowest response");
    }

    [Fact]
    public void Group_TurnsColumn_ExplainsATurn()
    {
        // Arrange
        var members = Enumerable.Range(1, 3).Select(i => new User { Id = $"u{i}", FirstName = $"U{i}" }).ToList();
        var messages = Enumerable.Range(0, 30)
            .Select(i => TestMessages.Text($"{i}", $"u{i % 3 + 1}", Start.AddMinutes(i)))
            .ToArray();

        // Act
        var tab = new Probe(new DialogAnalysisResult("g", "Group", messages, members, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        var breakdown = tab.LatencyTable;
        breakdown.HasRows.Should().BeTrue();
        breakdown.ColumnHintAt(0).Should().StartWith("Someone answers a turn");
        breakdown.ColumnHintAt(1).Should().BeNull();
    }

    [Fact]
    public void LatencyIntro_PointsAtKillersAndRevivers_OnlyWhereTheChatShowsThatTab()
    {
        // Arrange — the owner is "a", so the chat whose id is "a" is the chat with oneself.
        Message[] messages = [TestMessages.Text("1", "a", Start), TestMessages.Text("2", "b", Start.AddMinutes(1))];
        var chat = Analyses.PrivateChat("b", "Dialog", messages, Users);
        var savedMessages = Analyses.PrivateChat("a", "Saved Messages", messages, Users);

        // Act
        var shown = new Probe(chat) { TabLinks = LinksOf(chat) };
        var hidden = new Probe(savedMessages) { TabLinks = LinksOf(savedMessages) };

        // Assert
        shown.Intro.Should().Contain("see Conversations → Killers & revivers for those.");
        hidden.Intro.Should().NotContain("Killers & revivers").And.Contain("don't count. Aggregates");
    }

    [Fact]
    public void NonReplyMessages_PointAtInitiative_OnlyWhereTheChatShowsThatTab()
    {
        // Arrange
        Message[] messages = [TestMessages.Text("1", "a", Start), TestMessages.Text("2", "b", Start.AddMinutes(1))];
        var chat = Analyses.PrivateChat("b", "Dialog", messages, Users);
        var bot = Analyses.PrivateChat("b", "Bot", messages, [Users[0], new User { Id = "b", FirstName = "B", IsBot = true }]);

        // Act
        string? HintOf(DialogAnalysisResult statistics) => new Probe(statistics) { TabLinks = LinksOf(statistics) }
            .ReplyRows.Single(row => row.StatName == "Non-reply messages").Tooltip;

        // Assert
        bot.IsBotDialog.Should().BeTrue();
        HintOf(chat).Should().EndWith("Not the same as conversation starters — see Conversations → Initiative for that.");
        HintOf(bot).Should().EndWith("Not the same as conversation starters.");
    }

    private static StatTabLinks LinksOf(DialogAnalysisResult statistics) =>
        new(statistics.TargetDialogId, DialogStatTabs.VisibleFor(statistics, "a", showDebug: false), AnalysisPeriod.AllTime);

    private static readonly User[] Users = [new User { Id = "a", FirstName = "A" }, new User { Id = "b", FirstName = "B" }];

    private static DialogAnalysisResult Analysis(params Message[] messages) =>
        Analyses.PrivateChat("d", "Dialog", messages, Users);

    private sealed class Probe : ReplyStatisticsTabComponent
    {
        public Probe(DialogAnalysisResult statistics)
        {
            AppState = new ScopedAppState();
            Statistics = statistics;
        }

        public string ChainText => AvgChainLengthText(AllUsersStatistics.Replies);
        public string? ChainUnit => AvgChainLengthUnit(AllUsersStatistics.Replies);
        public string? LongestChain => LongestChainCaption(AllUsersStatistics.Replies);
        public string NoTimesText => NoResponseTimesText(AllUsersStatistics.Replies);
        public double AverageChainLength => AllUsersStatistics.Replies.AverageReplyChainLength ?? 0;
        public TableStatItem[] LatencyRows => LatencyStats;
        public TableStatItem[] ReplyRows => TableStats;
        public GroupBreakdown LatencyTable => LatencyBreakdown;
        public string Intro => LatencyIntro;
        public string Note => ExplicitRepliesNote;
    }
}
