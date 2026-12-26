using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class CappedRowsTests
{
    private const int Limit = StatisticsDisplayConstants.Tables.LongTableShownRows;

    [Fact]
    public void ALongTable_ShowsItsFirstRows_AndTheToggle()
    {
        // Arrange
        var rows = Members(36);

        // Act
        var capped = new TestCappedRows<Row>(rows, Row.Involves);

        // Assert
        capped.Shown.Should().Equal(rows.Take(Limit));
        capped.HasToggle.Should().BeTrue();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(Limit)]
    public void ATableThatFits_ShowsEveryRow_WithoutTheToggle(int count)
    {
        // Arrange
        var rows = Members(count);

        // Act
        var capped = new TestCappedRows<Row>(rows, Row.Involves);

        // Assert
        capped.Shown.Should().Equal(rows);
        capped.HasToggle.Should().BeFalse();
    }

    [Fact]
    public void Expanding_ShowsEveryRow()
    {
        // Arrange
        var rows = Members(36);
        var capped = new TestCappedRows<Row>(rows, Row.Involves)
        {
            // Act
            Expanded = true
        };

        // Assert
        capped.Shown.Should().Equal(rows);
        capped.HasToggle.Should().BeTrue("the link folds the table back");
    }

    [Fact]
    public void TheFoldedRows_StayTheSameListBetweenRenders()
    {
        // Arrange
        var capped = new TestCappedRows<Row>(Members(36), Row.Involves);

        // Act
        var first = capped.Shown;

        // Assert
        capped.Shown.Should().BeSameAs(first, "the table would re-read a new data source on every render");
    }

    [Fact]
    public void AHighlightPastTheFold_ExpandsTheTable_OncePerPick()
    {
        // Arrange
        var capped = new TestCappedRows<Row>(Members(36), Row.Involves);

        // Act & Assert
        capped.Highlight("m20");
        capped.Expanded.Should().BeTrue("a member past the first rows must be revealed to be seen");

        capped.Expanded = false;
        capped.Highlight("m20");
        capped.Expanded.Should().BeFalse("a collapse after the reveal sticks while the pick stays");

        capped.Highlight(null);
        capped.Highlight("m20");
        capped.Expanded.Should().BeTrue("picking the member again reveals the row again");
    }

    [Fact]
    public void AnOwnLimit_FoldsTheTableThere()
    {
        // Arrange
        var rows = Members(14);

        // Act
        var capped = new TestCappedRows<Row>(rows, Row.Involves, limit: 10);
        capped.Highlight("m12");

        // Assert
        capped.Expanded.Should().BeTrue("the member sits past the table's own limit");
        capped.Expanded = false;
        capped.Shown.Should().Equal(rows.Take(10));
        capped.HasToggle.Should().BeTrue();
    }

    [Fact]
    public void AHighlightAlreadyShown_LeavesTheTableFolded()
    {
        // Arrange
        var capped = new TestCappedRows<Row>(Members(36), Row.Involves);

        // Act
        capped.Highlight("m3");

        // Assert
        capped.Expanded.Should().BeFalse();
    }

    [Fact]
    public void APairTable_ExpandsOnlyForAMemberWithNoShownPair()
    {
        // Arrange
        var rows = Enumerable.Range(1, 30).Select(i => new Row($"a{i}", $"b{i}")).ToList();
        rows[2] = new Row("shared", "b3");
        rows[25] = new Row("shared", "b26");
        rows[27] = new Row("late", "b28");

        // Act
        var shownPick = new TestCappedRows<Row>(rows, Row.Involves);
        shownPick.Highlight("shared");
        var hiddenPick = new TestCappedRows<Row>(rows, Row.Involves);
        hiddenPick.Highlight("late");

        // Assert
        shownPick.Expanded.Should().BeFalse("one of the member's pairs is already on screen");
        hiddenPick.Expanded.Should().BeTrue();
    }

    [Fact]
    public void TheSearchedMembersRows_CarryTheHighlightClass()
    {
        // Arrange
        Row[] rows = [new("ann", "bob"), new("bob", "cat"), new("cat", "dan")];
        var capped = new TestCappedRows<Row>(rows, Row.Involves);

        // Act
        capped.Highlight("bob");

        // Assert
        rows.Select(capped.ClassFor).Should().Equal("member-highlight", "member-highlight", null);
        new TestCappedRows<Row>(rows, Row.Involves).ClassFor(rows[0]).Should().BeNull("nothing is picked");
    }

    [Theory]
    [InlineData(false, "Show all 45 pairs")]
    [InlineData(true, "Show top 15")]
    public void TheToggle_NamesWhatItShowsNext(bool expanded, string expected)
    {
        // Arrange & Act
        var toggle = new TestToggle(expanded, totalCount: 45, collapsedCount: 15, noun: "pairs");

        // Assert
        toggle.Text.Should().Be(expected);
    }

    [Fact]
    public void RapidFire_IsCappedInAGroup_AndWholeInAPrivateChat()
    {
        // Arrange & Act
        var group = new WritingTab(Analyses.Group(20)).Capped;
        var privateChat = new WritingTab(Analyses.Private()).Capped;

        // Assert
        group.Should().Be(new CapResult(20, Limit, HasToggle: true));
        privateChat.Should().Be(new CapResult(2, 2, HasToggle: false));
    }

    [Fact]
    public void WhoAsksAndWhoAnswers_IsCappedInAGroup_AndWholeInAPrivateChat()
    {
        // Arrange & Act
        var group = new QuestionsTab(Analyses.Group(20)).Capped;
        var privateChat = new QuestionsTab(Analyses.Private()).Capped;

        // Assert
        group.Should().Be(new CapResult(20, Limit, HasToggle: true));
        privateChat.Should().Be(new CapResult(2, 2, HasToggle: false));
    }

    [Fact]
    public void NewcomerIntegration_IsCappedInALargeGroup()
    {
        // Arrange & Act
        var capped = new DynamicsTab(BuildFadedGroupWithNewcomers(memberCount: 20)).CappedNewcomers;

        // Assert
        capped.Should().Be(new CapResult(20, Limit, HasToggle: true));
    }

    [Fact]
    public void WhoHasGoneQuiet_IsCappedInALargeGroup()
    {
        // Arrange & Act
        var capped = new DynamicsTab(BuildFadedGroupWithNewcomers(memberCount: 20)).CappedQuietMembers;

        // Assert
        capped.Should().Be(new CapResult(19, Limit, HasToggle: true), "everyone but the one late poster has gone dormant");
    }

    [Fact]
    public void StyleSimilarityPairs_AreCappedInAGroup_AndWholeInAPrivateChat()
    {
        // Arrange
        var (groupMessages, groupUsers) = TextConversation.Build(150, 150, 150, 150, 150, 150, 150);
        var (privateMessages, privateUsers) = TextConversation.Build(150, 150);

        // Act
        var group = new StyleTab(new DialogAnalysisResult(
            "g", "Group", groupMessages, groupUsers, new StatisticsConfiguration(), DialogKind.Group)).Capped;
        var privateChat = new StyleTab(Analyses.PrivateChat("p", "Private", privateMessages, privateUsers)).Capped;

        // Assert
        group.Should().Be(new CapResult(21, Limit, HasToggle: true), "seven members make 21 pairs");
        privateChat.Should().Be(new CapResult(1, 1, HasToggle: false));
    }

    private static List<Row> Members(int count) => [.. Enumerable.Range(1, count).Select(i => new Row($"m{i}"))];

    private static CapResult Cap<T>(IReadOnlyList<T> rows)
    {
        var capped = new TestCappedRows<T>(rows, (_, _) => false);
        return new CapResult(rows.Count, capped.Shown.Count, capped.HasToggle);
    }

    private static DialogAnalysisResult BuildFadedGroupWithNewcomers(int memberCount)
    {
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var users = Enumerable.Range(1, memberCount).Select(i => new User { Id = $"u{i}", FirstName = $"Member{i}" }).ToList();
        var messages = users.Select((user, i) => TestMessages.Text($"m{i}", user.Id, start.AddMinutes(10 * i))).ToList();
        messages.Add(TestMessages.Text("late", users[0].Id, start.AddDays(400)));
        var roster = users
            .Select((user, i) => new ChatMember(user.Id, start.AddMinutes(10 * i - 5), null, ChatMemberRank.Member))
            .ToArray();
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster);
    }

    private sealed record Row(string MemberA, string? MemberB = null)
    {
        public static bool Involves(Row row, string memberId) => row.MemberA == memberId || row.MemberB == memberId;
    }

    private sealed record CapResult(int Total, int Shown, bool HasToggle);

    private sealed class TestCappedRows<TItem> : CappedRowsComponent<TItem>
    {
        public TestCappedRows(IReadOnlyList<TItem> rows, Func<TItem, string, bool> involvesMember, int? limit = null)
        {
            Items = rows;
            InvolvesMember = involvesMember;
            if (limit is { } own)
                Limit = own;
        }

        public IReadOnlyList<TItem> Shown => View.Rows;
        public bool HasToggle => HasHiddenRows;

        public bool Expanded
        {
            get => ShowAll;
            set => ShowAll = value;
        }

        public string? ClassFor(TItem row) => View.ClassFor(row);

        public void Highlight(string? memberId)
        {
            HighlightedMemberId = memberId;
            OnParametersSet();
        }
    }

    private sealed class TestToggle : ShowAllToggleComponent
    {
        public TestToggle(bool expanded, int totalCount, int collapsedCount, string noun)
        {
            Expanded = expanded;
            TotalCount = totalCount;
            CollapsedCount = collapsedCount;
            Noun = noun;
        }

        public string Text => Label;
    }

    private sealed class WritingTab : WritingAnalysisTabComponent
    {
        public WritingTab(DialogAnalysisResult stats) => Statistics = stats;

        public CapResult Capped => Cap<RapidFireUserResult>(RapidFire.UsersResults);
    }

    private sealed class QuestionsTab : QuestionsTabComponent
    {
        public QuestionsTab(DialogAnalysisResult stats) => Statistics = stats;

        public CapResult Capped => Cap(UserRows);
    }

    private sealed class DynamicsTab : MemberDynamicsTabComponent
    {
        public DynamicsTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public CapResult CappedNewcomers => Cap(Newcomers);
        public CapResult CappedQuietMembers => Cap(QuietMembers);
    }

    private sealed class StyleTab : StyleFingerprintTabComponent
    {
        public StyleTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public CapResult Capped => Cap(Fingerprints.SimilarityRows);
    }
}
