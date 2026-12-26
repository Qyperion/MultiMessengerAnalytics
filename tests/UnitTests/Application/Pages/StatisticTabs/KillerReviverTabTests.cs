using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class KillerReviverTabTests
{
    [Fact]
    public void Revivers_WearTheOpenedSide_AndKillersTheClosedSide_WithLabelsReadableOnEither()
    {
        // Arrange
        var tab = new TestTab(Analyses.Private());

        // Act
        var options = tab.ChartOptions;

        // Assert
        options.Colors.Should().Equal(SeriesColorsPalette.SecondCategory, SeriesColorsPalette.FirstCategory);
        options.DataLabels.Should().BeOfType<DataLabels>().Which.Style.Should().BeOfType<DataLabelsStyle>()
            .Which.Colors.Should().ContainSingle().Which.Should().StartWith("function");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(30, null)]
    public void KillersAndRevivers_OfAFewPauses_StepTheirAxisByOne(int pauses, int? step)
    {
        // Arrange
        var start = new DateTime(2024, 1, 2, 10, 0, 0);
        var messages = Enumerable.Range(0, pauses + 1).Select(day => TestMessages.Text($"m{day}", "u1", start.AddDays(day))).ToList();
        var tab = new TestTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var options = tab.ChartOptions;

        // Assert
        tab.Roles.Max(role => role.KillerCount).Should().Be(pauses);
        options.Xaxis.StepSize.Should().Be(step);
    }

    [Fact]
    public void NetReviverTable_RanksByTheNetScore()
    {
        // Arrange
        var tab = new TestTab(Analyses.Group(14, mentions: true));

        // Act
        var roles = tab.Roles;

        // Assert
        roles.Select(role => role.Rank).Should().Equal(Enumerable.Range(1, roles.Count));
        roles.Select(role => role.NetReviverScore).Should().BeInDescendingOrder();
    }

    [Fact]
    public void TheNote_NamesWhoTheBarShows_ByWhatTheyWerePickedFor()
    {
        // Arrange
        var fourteen = new TestTab(Analyses.Group(14, mentions: true));
        var eleven = new TestTab(Analyses.Group(11, mentions: true));

        // Act
        int fewestDrawn = fourteen.BarRoles.Min(role => role.KillerCount + role.ReviverCount);
        var leftOut = fourteen.Roles.Where(role => fourteen.BarRoles.All(drawn => drawn.UserId != role.UserId));

        // Assert
        fourteen.Note.Should().Be("The bar shows the 10 members who closed or reopened a session most often; the table lists everyone.");
        leftOut.Should().HaveCount(4).And.OnlyContain(role => role.KillerCount + role.ReviverCount <= fewestDrawn);
        eleven.Note.Should().Be("The bar and the table show all 11 members.");
        eleven.BarRoles.Should().HaveCount(11);
    }

    [Fact]
    public void TheSankeyOfTwo_KeepsTheOrderOfEveryOtherChart_NotTheNetScores()
    {
        // Arrange — Alice wrote first; Bob closes nothing and revives everything, so the net score puts him first.
        var start = new DateTime(2024, 1, 2, 10, 0, 0);
        var messages = Enumerable.Range(0, 4)
            .SelectMany(day => new[]
            {
                TestMessages.Text($"b{day}", "u2", start.AddDays(day)),
                TestMessages.Text($"a{day}", "u1", start.AddDays(day).AddMinutes(1)),
            })
            .Prepend(TestMessages.Text("first", "u1", start.AddMinutes(-1)))
            .ToList();
        var tab = new TestTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var members = tab.SankeyMembers;

        // Assert
        tab.Roles[0].UserId.Should().Be("u2");
        members.Should().Equal("u1", "u2");
    }

    private sealed class TestTab : KillerReviverTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public string Note => ShownMembersText;

        public IReadOnlyList<ConversationRoleViewModel> BarRoles => ConversationRoleChartViewModels;

        public ApexChartOptions<ConversationRoleViewModel> ChartOptions => KillerReviverChartOptions;

        public IReadOnlyList<ConversationRoleViewModel> Roles => ConversationRoleViewModels;

        public IReadOnlyList<string> SankeyMembers => SankeyMemberIds;
    }
}
