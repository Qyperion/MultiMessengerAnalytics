using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class QuestionsTabTests
{
    [Fact]
    public void Group_AnsweredMetric_ReadsReplyGraph_NotTimeWindow()
    {
        // Arrange & Act
        var stats = BuildDivergentGroup();
        var tab = new TestTab(stats);

        // Assert
        stats.Questions.AnsweredPercentage.Should().Be(100);
        stats.Questions.ReplyAnsweredPercentage.Should().Be(50);

        tab.GetIsGroup().Should().BeTrue();
        tab.GetAnsweredPercentageText().Should().Be(NumberFormat.PercentValue(50));
    }

    [Fact]
    public void Group_AnswersGivenColumn_CreditsTheReplier_NotTheNextSpeaker()
    {
        // Arrange
        var tab = new TestTab(BuildDivergentGroup());

        // Act
        var answersByName = tab.GetAnswersGiven();

        // u3 replied to the question (reply graph); u2 only spoke next (time window).

        // Assert
        answersByName["Cara C"].Should().Be(1);
        answersByName["Bob B"].Should().Be(0);
    }

    [Fact]
    public void Group_AnsweredCardTitle_DropsTheApproximateQualifier()
    {
        // Arrange & Act
        var tab = new TestTab(BuildDivergentGroup());

        // Assert
        tab.GetAnsweredCardTitle().Should().Be("Answered");
        tab.GetAnsweredCardTitle().Should().NotContain("approx");
        tab.GetAnswersGivenExplanation().Should().Contain("direct reply");
    }

    [Theory]
    [InlineData(true, "Who asks & who answers")]
    [InlineData(false, "Questions by member")]
    public void Group_NamesWhoAnswers_OnlyWhereTheSourceTellsReplies(bool tellsReplies, string title)
    {
        // Act
        var tab = new TestTab(BuildDivergentGroup().ToldOnly(
            tellsReplies ? ProviderSets.AllData : ProviderSets.AllData & ~ProviderData.ReplyLinks));

        // Assert
        tab.GetUsersCardTitle().Should().Be(title);
    }

    [Fact]
    public void Private_AnsweredMetric_KeepsTimeWindow_AndOriginalTitle()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.GetIsGroup().Should().BeFalse();
        tab.GetAnsweredPercentageText().Should().Be(NumberFormat.PercentValue(stats.Questions.AnsweredPercentage));
        tab.GetAnsweredCardTitle().Should().Be("Answered by the other person");
    }

    [Fact]
    public void MonthlyChart_IsHalfWidthBesideTheTableInAPrivateChat_AndFullWidthUnderItInAGroup()
    {
        // Arrange & Act
        var privateTab = new TestTab(Analyses.Private());
        var groupTab = new TestTab(BuildDivergentGroup());

        // Assert
        privateTab.GetMonthlyChartHeight().Should().Be(ChartHeights.Half);
        groupTab.GetMonthlyChartHeight().Should().Be(ChartHeights.FullWidth);
    }

    // u1 asks two questions; u2 speaks next after both (time window), u3 replies to the first only (reply graph).
    private static DialogAnalysisResult BuildDivergentGroup()
    {
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Ann", LastName = "A" },
            new() { Id = "u2", FirstName = "Bob", LastName = "B" },
            new() { Id = "u3", FirstName = "Cara", LastName = "C" },
        };
        var start = new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("q1", "u1", start, "ready?"),
            TestMessages.Text("m2", "u2", start.AddMinutes(1), "hello"),
            TestMessages.Text("r3", "u3", start.AddMinutes(2), "yes", replyTo: "q1"),
            TestMessages.Text("q4", "u1", start.AddMinutes(10), "again?"),
            TestMessages.Text("m5", "u2", start.AddMinutes(11), "sure"),
        };
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    [Fact]
    public void MonthlyChart_RunsOnToTheLastMessagesMonth_WithNoQuestionsThere()
    {
        // Arrange — questions in January and February, the chat goes on into April without one; someone joins in July.
        var users = TestUsers.AliceAndBob();
        var messages = new List<Message>
        {
            TestMessages.Text("q1", "u1", new DateTime(2024, 1, 5, 10, 0, 0), "ready?"),
            TestMessages.Text("q2", "u2", new DateTime(2024, 2, 5, 10, 0, 0), "now?"),
            TestMessages.Text("m3", "u1", new DateTime(2024, 4, 5, 10, 0, 0), "done"),
            TestMessages.Service("s4", new DateTime(2024, 7, 5, 10, 0, 0)),
        };
        var tab = new TestTab(Analyses.PrivateChat("p", "Private", messages, users));

        // Act
        var months = tab.GetMonthlyQuestions();

        // Assert
        months.Select(month => month.Value).Should().Equal(1, 1, 0, 0);
    }

    [Fact]
    public void QuestionRate_OfAPersonWhoWroteNoText_IsADash()
    {
        // Arrange
        List<Message> messages =
        [
            TestMessages.Text("q1", "u1", new DateTime(2024, 1, 5, 10, 0, 0), "ready?"),
            new() { MessageId = "p2", FromId = "u2", Date = new DateTime(2024, 1, 5, 10, 1, 0), Media = new Media { Type = MediaType.Photo } },
        ];

        // Act
        var tab = new TestTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Assert
        tab.GetRates().Should().Equal(NumberFormat.PercentValue(100), "—");
    }

    private sealed class TestTab : QuestionsTabComponent
    {
        public TestTab(DialogAnalysisResult stats) => Statistics = stats;

        public bool GetIsGroup() => IsGroup;
        public string GetAnsweredPercentageText() => AnsweredPercentageText;
        public string GetAnsweredCardTitle() => AnsweredCardTitle;
        public string GetUsersCardTitle() => UsersCardTitle;
        public string GetAnswersGivenExplanation() => AnswersGivenExplanation;
        public IReadOnlyList<string> GetRates() => [.. UserRows.Select(row => row.QuestionsPercentageText)];
        public int GetMonthlyChartHeight() => MonthlyChartHeight;
        public IReadOnlyList<DateViewModel> GetMonthlyQuestions() => MonthlyQuestions;
        public IReadOnlyDictionary<string, int> GetAnswersGiven() =>
            UserRows.ToDictionary(row => row.Username, row => row.AnswersGiven);
    }
}
