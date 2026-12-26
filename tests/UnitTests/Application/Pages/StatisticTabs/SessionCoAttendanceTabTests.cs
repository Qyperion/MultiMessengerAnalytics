using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class SessionCoAttendanceTabTests
{
    private const int GroupTopK = GroupPresentationContext.DefaultTopK;
    private const string Dash = "—";

    [Fact]
    public void Group_BuildsSquareSymmetricMatrix_AndFocusedCompanionBreakdown()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.Group.Should().BeTrue();
        tab.ShowsCoAttendance.Should().BeTrue();

        var matrix = tab.Matrix;
        matrix.HasRows.Should().BeTrue();
        matrix.ColumnNames.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        matrix.ColumnMemberIds.Should().HaveCount(matrix.ColumnNames.Count);
        matrix.Rows.Should().HaveCount(matrix.ColumnNames.Count);
        matrix.Rows.Should().OnlyContain(row => row.Cells.Count == matrix.ColumnNames.Count);

        for (int i = 0; i < matrix.Rows.Count; i++)
        {
            matrix.Rows[i].Cells[i].IsDiagonal.Should().BeTrue();
            matrix.Rows[i].Cells[i].Display.Should().Be(Dash);
            for (int j = 0; j < matrix.Rows.Count; j++)
                matrix.Rows[i].Cells[j].Should().Be(matrix.Rows[j].Cells[i]);
        }

        tab.OmitsMembers.Should().BeTrue();

        var breakdown = tab.Companions;
        breakdown.HasRows.Should().BeTrue();
        breakdown.ColumnTitles.Should().Equal("Shared sessions");
        breakdown.ColumnHintAt(0).Should().StartWith("Sessions in which both members wrote");
        breakdown.NamedRows.Select(row => row.BarValue).Should().BeInDescendingOrder();
        breakdown.Rows.Select(row => row.Rank).Should().Equal(Enumerable.Range(1, breakdown.Rows.Count));
        breakdown.Rows.Should().OnlyContain(row => row.Cells.Count == breakdown.ColumnTitles.Count);
        tab.FocalName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Group_SessionParticipation_RanksByAttendance()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.ShowsParticipation.Should().BeTrue();
        tab.Participation.ColumnTitles.Should().Equal("Sessions attended", "Attendance %", "Messages");
        tab.Participation.NamedRows.Select(row => row.BarValue).Should().BeInDescendingOrder();
        tab.Participation.Rows.Select(row => row.Rank).Should().Equal(Enumerable.Range(1, tab.Participation.Rows.Count));
        tab.Participation.Rows.Should().OnlyContain(row => row.Cells.Count == tab.Participation.ColumnTitles.Count);
    }

    [Fact]
    public void Group_TheOthersRow_LeavesSessionCountsBlank_AsASessionHasSeveralMembers()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14, mentions: true));

        // Assert
        var participation = tab.Participation.Rows[^1];
        participation.IsOthers.Should().BeTrue();
        participation.Cells[0].Should().Be(Dash);
        participation.Cells[1].Should().Be(Dash);
        participation.Cells[2].Should().NotBe(Dash);

        tab.Companions.Rows.Where(row => row.IsOthers).Should().OnlyContain(row => row.Cells[0] == Dash);
    }

    [Fact]
    public void Group_DrawsTheCompanionNetwork_WithOneEdgePerPairOfNamedAndWeightedMembers()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);

        // Act
        var tab = new TestTab(stats);

        // Assert
        var pairs = stats.SessionCoAttendance.Pairs;
        tab.Edges.Should().HaveSameCount(pairs);
        tab.Edges.Select(edge => (edge.FromUserId, edge.ToUserId)).Should().OnlyHaveUniqueItems();
        tab.Edges.Should().OnlyContain(edge =>
            string.CompareOrdinal(edge.FromUserId, edge.ToUserId) < 0
            && edge.Count == stats.SessionCoAttendance.SharedSessions(edge.FromUserId, edge.ToUserId));
        var endpoints = tab.Edges.SelectMany(edge => new[] { edge.FromUserId, edge.ToUserId }).Distinct().ToList();
        tab.Names.Keys.Should().Contain(endpoints);
        tab.Weights.Keys.Should().Contain(endpoints);
        tab.Edges.Should().BeSameAs(tab.Edges, "a new list would redraw the chart on every render");
    }

    [Fact]
    public void CompanionChordReading_SaysWhoseSessionsAnArcCounts()
    {
        // Act
        string ofEveryone = TestTab.ChordReading(leavesMembersOut: false);
        string ofTheTop = TestTab.ChordReading(leavesMembersOut: true);

        // Assert
        ofEveryone.Should().Contain("shared with the others");
        ofTheTop.Should().Contain("shared with the members shown");
    }

    private sealed class TestTab : SessionCompanionsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public bool Group => IsGroup;
        public IReadOnlyList<InteractionEdge> Edges => CompanionEdges;
        public IReadOnlyDictionary<string, string> Names => MemberNamesById;
        public IReadOnlyDictionary<string, int> Weights => MessagesCountByMemberId;
        public bool ShowsCoAttendance => HasCoAttendance;
        public bool OmitsMembers => CompanionMatrixCaption is not null;
        public MemberMatrixModel Matrix => CompanionMatrix;
        public GroupBreakdown Companions => CompanionBreakdown;
        public string FocalName => CompanionFocalName;
        public static string ChordReading(bool leavesMembersOut) => CompanionChordReading(leavesMembersOut);
        public bool ShowsParticipation => HasSessionParticipation;
        public GroupBreakdown Participation => SessionParticipation;
    }
}
