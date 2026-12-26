using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class MemberHighlightTests
{
    [Fact]
    public void BuildBreakdown_FillsUserId_OnNamedAndTailRows_ButNotOnOthers()
    {
        // Arrange
        var context = new GroupPresentationContext(Analyses.Group(14));

        // Act
        var breakdown = context.BuildBreakdown(
            "messages",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Messages", members => members.Count.ToString())],
            topK: 10);

        // Assert
        breakdown.TailRows.Should().NotBeEmpty("14 members past a top-10 cap leaves a folded tail");
        breakdown.NamedRows.Should().OnlyContain(row => !string.IsNullOrEmpty(row.UserId));
        breakdown.TailRows.Should().OnlyContain(row => !string.IsNullOrEmpty(row.UserId));
        breakdown.Rows.Single(row => row.IsOthers).UserId.Should().BeNull("the aggregate row points at no single member");
    }

    [Fact]
    public void RowClassFor_MarksTheMatchingRow_Only()
    {
        // Act & Assert
        MemberHighlight.RowClassFor("u-alice", "u-alice").Should().Be("member-highlight");
        MemberHighlight.RowClassFor("u-alice", "u-bob").Should().BeNull();
        MemberHighlight.RowClassFor("u-alice", null).Should().BeNull("the aggregate \"Others\" row carries no id to match");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void RowClassFor_WithNoOneSearched_MarksNoRow_EvenOneWithoutAnId(string? highlightedId)
    {
        // Act & Assert
        MemberHighlight.RowClassFor(highlightedId, highlightedId).Should().BeNull();
        MemberHighlight.RowClassFor(highlightedId, "u-alice").Should().BeNull();
    }

    [Fact]
    public void BreakdownTable_DetectsAHighlightHidingInTheTail()
    {
        // Arrange
        var others = new GroupBreakdownRow(2, "Others (2)", 5, ["5"], IsOthers: true);
        var tail = new List<GroupBreakdownRow>
        {
            new(2, "Carol", 3, ["3"], IsOthers: false, UserId: "u-carol"),
            new(3, "Dave", 2, ["2"], IsOthers: false, UserId: "u-dave"),
        };

        // Act
        var breakdown = new GroupBreakdown(["Messages"], [others]) { TailRows = tail };

        // Assert
        new TestBreakdownTable(breakdown, "u-carol").IsInTail().Should().BeTrue();
        new TestBreakdownTable(breakdown, "u-top").IsInTail().Should().BeFalse();
        new TestBreakdownTable(breakdown, null).IsInTail().Should().BeFalse();
    }

    [Theory]
    [InlineData(typeof(MembersTab), "Active members")]
    [InlineData(typeof(KillerReviverTab), "Net reviver score")]
    public async Task ATableOfEveryMember_TintsTheRowOfThePickedOne(Type tab, string cardTitle)
    {
        // Arrange
        var stats = Analyses.Group(14);
        var picked = stats.Users[^1];
        var views = new CardViews();
        views.Set(CardViews.KeyOf(new MembersTab(), "ActiveMembersView"), MembersTabComponent.RosterView.Table);
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var markup = await host.RenderAsync(
            tab,
            new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = stats },
            [Cascade.Of(CascadeNames.HighlightedMemberId, picked.Id), Cascade.Of(CascadeNames.CardViews, views)]);

        // Assert
        var tinted = markup[markup.IndexOf(cardTitle, StringComparison.Ordinal)..].Split("<tr").Skip(1)
            .Select(row => row.Split("</tr>")[0])
            .Where(row => row.Contains(MemberHighlight.RowClass));
        tinted.Should().NotBeEmpty().And.OnlyContain(row => row.Contains(picked.FullName));
    }

    [Fact]
    public void Matrix_HighlightsTheMatchingRowAndColumn()
    {
        // Arrange & Act
        var matrix = new TestMatrix(BuildMatrix("a", "b", "c"), "b");

        // Assert
        matrix.RowClassOf("b").Should().Be("member-highlight-row");
        matrix.RowClassOf("a").Should().BeNull();
        matrix.ColumnClassOf(1).Should().Be("member-highlight-col", "column 1 is member b");
        matrix.ColumnClassOf(0).Should().BeNull();
    }

    [Fact]
    public void Matrix_HighlightAndHoverCompose_OnTheSameColumn()
    {
        // Arrange
        var matrix = new TestMatrix(BuildMatrix("a", "b", "c"), "b");

        // Act
        matrix.Hover(1);

        // Assert
        matrix.ColumnClassOf(1).Should().Be("col-hover member-highlight-col", "the searched column stays lit while hovered");
    }

    [Fact]
    public void Matrix_WithNoHighlight_IsInert()
    {
        // Arrange & Act
        var matrix = new TestMatrix(BuildMatrix("a", "b"));

        // Assert
        matrix.RowClassOf("a").Should().BeNull();
        matrix.ColumnClassOf(0).Should().BeNull();
    }

    [Fact]
    public void OverviewLeaderboard_RevealsAMemberPastTheTopK_AndHighlightsTheRow()
    {
        // Arrange
        var tab = new TestOverviewTab(Analyses.Group(14));
        var leaderboard = new TestLeaderboard(tab.Rows, tab.Limit);
        var tailMember = tab.Rows[12];      // rank 13 — past the top-10 cap
        var topMember = tab.Rows[2];        // rank 3 — already visible

        // Act & Assert
        leaderboard.Highlight(topMember.UserId!);
        leaderboard.Expanded.Should().BeFalse("a top-K member is already on screen");
        leaderboard.ClassFor(topMember).Should().Be("member-highlight");

        leaderboard.Highlight(tailMember.UserId!);
        leaderboard.Expanded.Should().BeTrue("a folded member must be revealed to be seen");
    }

    private static MemberMatrixModel BuildMatrix(params string[] ids)
    {
        var names = ids.Select(id => id.ToUpperInvariant()).ToList();
        var rows = ids.Select(id => new MemberMatrixRow(id, id.ToUpperInvariant(), [MatrixCell.Diagonal])).ToList();
        return new MemberMatrixModel(ids, names, rows);
    }

    private sealed class TestBreakdownTable : GroupBreakdownTableComponent
    {
        public TestBreakdownTable(GroupBreakdown breakdown, string? highlight = null)
        {
            Breakdown = breakdown;
            HighlightedMemberId = highlight;
        }

        public bool IsInTail() => HighlightIsInTail();
    }

    private sealed class TestMatrix : MemberMatrixComponent
    {
        public TestMatrix(MemberMatrixModel model, string? highlight = null)
        {
            Model = model;
            HighlightedMemberId = highlight;
        }

        public string? RowClassOf(string memberId) => RowClass(Model.Rows.Single(row => row.MemberId == memberId));
        public string? ColumnClassOf(int columnIndex) => ColumnClass(columnIndex);
        public void Hover(int? column) => HoveredColumn = column;
    }

    private sealed class TestOverviewTab : CountStatisticsTabComponent
    {
        public TestOverviewTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public IReadOnlyList<LeaderboardRow> Rows => Leaderboard;
        public int Limit => TopK;
    }

    // The leaderboard's fold, set up as OverviewGroupSection sets it up.
    private sealed class TestLeaderboard : CappedRowsComponent<LeaderboardRow>
    {
        public TestLeaderboard(IReadOnlyList<LeaderboardRow> rows, int limit)
        {
            Items = rows;
            Limit = limit;
            InvolvesMember = (row, memberId) => row.UserId == memberId;
        }

        public bool Expanded => ShowAll;

        public string? ClassFor(LeaderboardRow row) => View.ClassFor(row);

        public void Highlight(string memberId)
        {
            HighlightedMemberId = memberId;
            OnParametersSet();
        }
    }
}
