using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class BalanceTabTests
{
    [Fact]
    public void Group_Concentration_ParetoCoversEveryPostingMember_BusiestFirst_AndNamesTheMajority()
    {
        // Arrange & Act
        var stats = Analyses.Group(14, mentions: true);
        var tab = new TestTab(stats);

        // Assert
        tab.Group.Should().BeTrue();
        tab.Gini.Should().NotBeNullOrWhiteSpace();

        var pareto = tab.Pareto;
        pareto.Bars.Should().HaveCount(stats.UsersStatistics.Count(user => user.User is not null && user.CountStatistics.MessagesCount > 0));
        pareto.Bars.Select(bar => bar.Value).Should().BeInDescendingOrder();
        pareto.Bars.Select(bar => bar.CumulativeShare).Should().BeInAscendingOrder();
        pareto.Bars[^1].CumulativeShare.Should().Be(100);
        pareto.Total.Should().Be(pareto.Bars.Sum(bar => bar.Value));
        tab.Majority.Should().StartWith($"{pareto.MajorityCount} of {pareto.Bars.Count} members ").And.EndWith(" 80%");
    }

    [Fact]
    public void Group_Concentration_ColorsOnlyAsManyBarsAsThePaletteHolds()
    {
        // Arrange & Act
        var pareto = new TestTab(Analyses.Group(14, mentions: true)).Pareto;

        // Assert
        pareto.Bars.Take(UserColorsPalette.TopColorCount).Select(bar => bar.Color).Should().OnlyHaveUniqueItems();
        pareto.Bars.Skip(UserColorsPalette.TopColorCount).Should().OnlyContain(bar => bar.Color == UserColorsPalette.Others);
    }

    [Fact]
    public void Private_HeadlineFigures_GiveEachParticipantsShare()
    {
        // Act
        var figures = new TestTab(Analyses.Private()).Figures;

        // Assert
        var shares = figures.Where(figure => figure.Title.StartsWith("Share · ", StringComparison.Ordinal)).ToList();
        shares.Should().HaveCount(2);
        shares.Should().OnlyContain(figure => figure.Caption != null && figure.Caption.Contains(" of ", StringComparison.Ordinal));
    }

    [Fact]
    public void Score_IsTheShareGapUnrounded_SoItsTwoDecimalsMatchTheShares()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(3, 4);
        var stats = new DialogAnalysisResult("p", "Private", messages, users, new StatisticsConfiguration(), DialogKind.Private);

        // Act
        var score = new TestTab(stats).Score;

        // Assert
        score.Should().BeApproximately(100.0 * 6 / 7, 1e-9);
    }

    [Fact]
    public async Task Group_WhereOneMemberAloneWrote_HasNoEvennessAndNoConcentration_AndSaysWhy()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "a", "a");

        // Act
        var tab = new TestTab(stats);
        await using var host = new TabRenderHost(new ScopedAppState());
        string markup = WebUtility.HtmlDecode(await host.RenderAsync(
            typeof(BalanceTab), new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = stats }, []));

        // Assert
        tab.Score.Should().BeNull();
        tab.Gini.Should().Be("—");
        tab.OnlyAuthorNote.Should().EndWith(" wrote in this chat, so there are no shares to compare.");
        markup.Should().Contain(tab.OnlyAuthorNote).And.Contain("Evenness: —").And.NotContain("one member sends everything");
    }

    [Fact]
    public void Private_WhereOneSideAloneWrote_ScoresZero_AsItsNoteReads()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "a", "a");

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.Score.Should().Be(0);
        tab.OnlyAuthorNote.Should().BeNull();
    }

    [Fact]
    public void Group_HeadlineFigures_StartWithTheBusiestMemberAndTheTopThree()
    {
        // Act
        var figures = new TestTab(Analyses.Group(14, mentions: true)).Figures;

        // Assert
        figures.Select(figure => figure.Title).Take(2).Should().Equal("Busiest member", "Top 3 members");
        figures[0].Caption.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Group_EvenYearCaption_TiesTheBusiestShareToTheYearsTotal()
    {
        // Act
        var figures = new TestTab(BuildTwoYearChat(["a", "b", "c"], DialogKind.Group)).Figures;

        // Assert
        var leastEven = figures.Single(figure => figure.Title == "Least even year");
        leastEven.Caption.Should().MatchRegex("^busiest member .+% of .+ messages$");
        figures.Where(figure => figure.Title.EndsWith("even year", StringComparison.Ordinal))
            .Should().HaveCount(2).And.OnlyContain(figure => figure.Hint == MetricHelp.Hint(MetricKey.ContributionEvenYear));
    }

    [Fact]
    public void Private_EvenYearHint_SpeaksOfTheBalanceScoreAlone()
    {
        // Act
        var figures = new TestTab(BuildTwoYearChat(["a", "b"], DialogKind.Private)).Figures;

        // Assert
        figures.Where(figure => figure.Title.EndsWith("even year", StringComparison.Ordinal))
            .Should().HaveCount(2).And.OnlyContain(figure => figure.Hint == MetricHelp.Hint(MetricKey.EvenYear));
        MetricHelp.Hint(MetricKey.EvenYear).Should().NotContain("evenness");
    }

    [Fact]
    public void ScoreHint_IsTheGlossaryEntryOfTheScoreShown()
    {
        // Act & Assert
        new TestTab(Analyses.Group(14, mentions: true)).Hint.Should().Be(MetricHelp.Hint(MetricKey.ContributionEvenness));
        new TestTab(Analyses.Private()).Hint.Should().Be(MetricHelp.Hint(MetricKey.BalanceScore));
    }

    [Fact]
    public void Private_Concentration_SectionHidden()
    {
        // Act & Assert
        new TestTab(Analyses.Private()).Group.Should().BeFalse();
    }

    [Fact]
    public void ShareOverTime_IsALinkToTrendsRelationship_ButAPairOfMembersKeepsItsOwnChart()
    {
        // Arrange
        var chat = Analyses.Private();
        var group = Analyses.Group(14, mentions: true);

        // Act
        var chatTab = new TestTab(chat) { TabLinks = LinksOf(chat) };
        var groupTab = new TestTab(group) { TabLinks = LinksOf(group) };
        var pairTab = new TestTab(chat) { TabLinks = LinksOf(group), IsPairOfGroupMembers = true };

        // Assert
        chatTab.Link.Should().NotBeNull();
        chatTab.Link!.Path.Should().Be("Trends → Relationship");
        chatTab.Chart.Should().BeFalse();
        groupTab.Link.Should().NotBeNull();
        groupTab.Chart.Should().BeFalse();
        pairTab.Link.Should().BeNull();
        pairTab.Chart.Should().BeTrue();
    }

    [Fact]
    public void ShareChart_RunsFromTheFirstMonthWithAnAuthoredMessage_AndLeavesAQuietMonthEmpty()
    {
        // Arrange — a service message opens the chat in December; January u1 3 : u2 1, February silent, March 1 : 1.
        List<Message> messages =
        [
            TestMessages.Service("s", new DateTime(2023, 12, 20, 9, 0, 0)),
            TestMessages.Text("1", "u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            TestMessages.Text("2", "u1", new DateTime(2024, 1, 6, 9, 0, 0)),
            TestMessages.Text("3", "u1", new DateTime(2024, 1, 7, 9, 0, 0)),
            TestMessages.Text("4", "u2", new DateTime(2024, 1, 8, 9, 0, 0)),
            TestMessages.Text("5", "u1", new DateTime(2024, 3, 5, 9, 0, 0)),
            TestMessages.Text("6", "u2", new DateTime(2024, 3, 6, 9, 0, 0)),
        ];
        var stats = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());

        // Act
        var chart = new TestTab(stats).Shares;

        // Assert
        chart.Series.Should().HaveCount(2);
        chart.Series[0].Points.Select(point => point.Month).Should().Equal(
            PeriodLabel.Month(new DateTime(2024, 1, 1)), PeriodLabel.Month(new DateTime(2024, 2, 1)), PeriodLabel.Month(new DateTime(2024, 3, 1)));
        chart.Series.Select(series => series.Points.Select(point => point.Share).ToList())
            .Should().BeEquivalentTo([new double?[] { 75, null, 50 }, [25, null, 50]], options => options.WithStrictOrdering());
    }

    [Fact]
    public void Private_ShareChart_KeepsALinePerParticipant_WithoutOthers()
    {
        // Act
        var chart = new TestTab(Analyses.Private()).Shares;

        // Assert
        chart.Series.Should().HaveCount(2);
        chart.Series.Should().NotContain(series => series.Name.StartsWith("Others", StringComparison.Ordinal));
    }

    // Two years over the compared-year floor: an even first year, a lopsided second.
    private static DialogAnalysisResult BuildTwoYearChat(string[] ids, DialogKind kind)
    {
        var users = ids.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();
        var messages = new List<Message>();
        foreach (var year in new[] { 2023, 2024 })
        {
            var start = new DateTime(year, 3, 1, 9, 0, 0);
            for (int i = 0; i < StatisticsConstants.Reciprocity.MinMessagesPerComparedYear + 20; i++)
            {
                var author = year == 2023 ? ids[i % ids.Length] : ids[i % 4 == 0 ? 1 : 0];
                messages.Add(new Message { MessageId = $"m{messages.Count + 1}", FromId = author, Date = start.AddMinutes(7 * i), Text = "see you soon" });
            }
        }

        return new DialogAnalysisResult("g", "Chat", messages, users, new StatisticsConfiguration(), kind);
    }

    private static StatTabLinks LinksOf(DialogAnalysisResult statistics) =>
        new(statistics.TargetDialogId, DialogStatTabs.VisibleFor(statistics, ownerUserId: null, showDebug: false), AnalysisPeriod.AllTime);

    private sealed class TestTab : BalanceTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            Statistics = stats;
            AppState = new ScopedAppState();
        }

        public bool Group => IsGroup;
        public Pareto Pareto => ContributionPareto;
        public string Majority => MajorityLabel;
        public string Gini => GiniText;
        public IReadOnlyList<HeadlineFigure> Figures => HeadlineFigures;
        public string Hint => ScoreHint;
        public double? Score => BalancePercent;
        public string? OnlyAuthorNote => OnlyAuthorText;
        public MemberShareChart Shares => ShareChart;
        public StatTabLink? Link => ShareTrendLink;
        public bool Chart => ShowsShareChart;
    }
}
