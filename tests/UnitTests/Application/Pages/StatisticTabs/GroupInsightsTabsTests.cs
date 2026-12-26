using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class GroupInsightsTabsTests
{
    private const int GroupTopK = GroupPresentationContext.DefaultTopK;

    [Fact]
    public void InteractionNetworkTab_BuildsSquareReplyMatrix_AndDirectedBreakdown()
    {
        // Arrange & Act
        var tab = new NetworkTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.HasReplies.Should().BeTrue();

        tab.Matrix.HasRows.Should().BeTrue();
        tab.Matrix.ColumnNames.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        tab.Matrix.ColumnMemberIds.Should().HaveCount(tab.Matrix.ColumnNames.Count);
        tab.Matrix.Rows.Should().HaveCount(tab.Matrix.ColumnNames.Count);
        tab.Matrix.Rows.Should().OnlyContain(row => row.Cells.Count == tab.Matrix.ColumnNames.Count);
        tab.Matrix.Rows.Should().OnlyContain(row => !string.IsNullOrEmpty(row.MemberId));
        for (int i = 0; i < tab.Matrix.Rows.Count; i++)
            tab.Matrix.Rows[i].Cells[i].IsDiagonal.Should().BeTrue();

        tab.Matrix.Rows.Should().OnlyContain(row => row.RowTotal != null);

        AssertWellFormedBreakdown(tab.ReplyDegree);
    }

    [Fact]
    public void InteractionNetworkTab_ReplyMatrixRowTotal_IsEveryReplyTheMemberSent_ToTheOmittedMembersToo()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);

        // Act
        var matrix = new NetworkTab(stats).Matrix;

        // Assert
        var sent = stats.InteractionNetwork.RepliesSentByUserId;
        matrix.Rows.Should().OnlyContain(row => row.RowTotal == NumberFormat.Integer(sent.GetValueOrDefault(row.MemberId)));
        matrix.Rows.Should().Contain(row => row.Cells.Sum(cell => cell.Value) < sent.GetValueOrDefault(row.MemberId),
            "some replies go to members the matrix leaves out");
    }

    [Fact]
    public void InteractionNetworkTab_PointsOnlyAtTheSubTabsTheGroupShows()
    {
        // Arrange & Act
        var both = NetworkTab.OnPage(Analyses.Group(14, mentions: true, reactors: true));
        var mentionsOnly = NetworkTab.OnPage(Analyses.Group(14, mentions: true));
        var reactionsOnly = NetworkTab.OnPage(Analyses.Group(14, reactors: true));
        var neither = NetworkTab.OnPage(Analyses.Group(14));
        var simple = NetworkTab.OnPage(Analyses.Group(14, mentions: true, reactors: true), UserSettings.SimpleView);

        // Assert
        both.Intro.Should().EndWith("excluded. @mentions are on the Mentions sub-tab, reactions on the Reactions sub-tab.");
        mentionsOnly.Intro.Should().EndWith("excluded. @mentions are on the Mentions sub-tab.");
        reactionsOnly.Intro.Should().EndWith("excluded. Reactions are on the Reactions sub-tab.");
        neither.Intro.Should().EndWith("self-replies are excluded.");
        simple.Intro.Should().Be(neither.Intro, "the simple view has one row of tabs and no sub-tabs");
    }

    [Fact]
    public void InfluenceTab_RanksMembersByReceivedEngagement()
    {
        // Arrange
        var tab = new InfluenceTabView(Analyses.Group(14, mentions: true));

        // Act
        AssertWellFormedBreakdown(tab.Breakdown);

        // Assert
        tab.TopMemberName.Should().NotBeNullOrWhiteSpace();
        tab.TotalReceivedReplies.Should().BeGreaterThanOrEqualTo(0);
    }

    private static void AssertWellFormedBreakdown(GroupBreakdown breakdown)
    {
        breakdown.HasRows.Should().BeTrue();
        breakdown.ColumnTitles.Should().NotBeEmpty();
        breakdown.NamedRows.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        breakdown.NamedRows.Select(r => r.BarValue).Should().BeInDescendingOrder();
        breakdown.Rows.Select(r => r.Rank).Should().Equal(Enumerable.Range(1, breakdown.Rows.Count));
        breakdown.Rows.Should().OnlyContain(r => r.Cells.Count == breakdown.ColumnTitles.Count);
    }

    private sealed class NetworkTab : InteractionNetworkTabComponent
    {
        public NetworkTab(DialogAnalysisResult stats, UserSettings settings = UserSettings.None)
        {
            AppState = new ScopedAppState { Settings = settings };
            Statistics = stats;
        }

        public static NetworkTab OnPage(DialogAnalysisResult stats, UserSettings settings = UserSettings.None) => new(stats, settings)
        {
            TabLinks = new StatTabLinks(
                stats.TargetDialogId, DialogStatTabs.VisibleFor(stats, ownerUserId: null, showDebug: false), AnalysisPeriod.AllTime),
        };

        public string Intro => IntroMessage;
        public bool HasReplies => HasReplyEdges;
        public MemberMatrixModel Matrix => ReplyMatrix;
        public GroupBreakdown ReplyDegree => ReplyDegreeBreakdown;
    }

    private sealed class InfluenceTabView : InfluenceTabComponent
    {
        public InfluenceTabView(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public GroupBreakdown Breakdown => InfluenceBreakdown;
        public new string TopMemberName => base.TopMemberName;
        public new int TotalReceivedReplies => base.TotalReceivedReplies;
    }
}
