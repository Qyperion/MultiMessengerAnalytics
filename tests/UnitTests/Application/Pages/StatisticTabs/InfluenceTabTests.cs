using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class InfluenceTabTests
{
    private const string Dash = "—";
    private const string CustomEmojiGlyph = "🎨";

    [Fact]
    public void Group_InfluenceBreakdown_HasReactionAndRateColumns_FoldingOthersToDash()
    {
        // Arrange & Act
        var tab = new TestTab(BuildOverflowGroup());

        // Assert
        tab.GetIsGroup().Should().BeTrue();
        var breakdown = tab.GetInfluenceBreakdown();

        breakdown.ColumnTitles.Should().Equal("Reactions", "Top reactions", "Replies", "Members reached", "Per 100 messages");
        breakdown.ColumnHintAt(3).Should().Be(MetricHelp.Hint(MetricKey.MembersReached));

        var others = breakdown.Rows.Should().ContainSingle(r => r.IsOthers).Which;
        ColumnValue(breakdown, others, "Top reactions").Should().Be(Dash);
        ColumnValue(breakdown, others, "Members reached").Should().Be(Dash);
        ColumnValue(breakdown, others, "Per 100 messages").Should().Be(Dash);
    }

    [Fact]
    public void Group_EngagementRate_HiddenBelowMessageFloor_AndMostEfficientIgnoresIt()
    {
        // Arrange
        var tab = new TestTab(BuildRateGroup());

        // Act
        var breakdown = tab.GetInfluenceBreakdown();

        // Assert
        Cell(breakdown, "Hi H", "Per 100 messages").Should().Be(NumberFormat.Decimal2(100.0 * 2 / 51));
        Cell(breakdown, "Lo L", "Per 100 messages").Should().Be(Dash);
        Cell(breakdown, "Few F", "Per 100 messages").Should().Be(Dash);

        // Lo's and Few's raw rates (1 per message) are the highest, but the noise floor excludes them.
        tab.GetMostEfficientMemberName().Should().Be("Hi H");
        tab.GetMostEfficientMemberRate().Should().Be($"{Cell(breakdown, "Hi H", "Per 100 messages")} per 100 messages");
    }

    [Fact]
    public void Group_WhereNobodyReceivedAnything_NamesNoMostInfluentialMember()
    {
        // Arrange
        var tab = new TestTab(Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "b", "c"));

        // Act & Assert
        tab.GetTopMemberName().Should().Be(Dash);
        tab.GetMostEfficientMemberName().Should().Be(Dash);
    }

    [Fact]
    public void Group_MembersWithoutAName_AreCalledSo_NotByTheirBareId()
    {
        // Arrange
        var tab = new TestTab(BuildRateGroup(withNames: false));

        // Act & Assert
        tab.GetTopMemberName().Should().Be("No name · few");
        tab.GetMostEfficientMemberName().Should().Be("No name · hi");
    }

    [Fact]
    public void Group_MostEfficientMember_FoldedIntoOthers_StillShowsTheRate()
    {
        // Arrange — eleven members draw more engagement over three times the messages, so the table folds the efficient one.
        var tab = new TestTab(BuildFoldedEfficientGroup());

        // Act
        var breakdown = tab.GetInfluenceBreakdown();

        // Assert
        breakdown.NamedRows.Should().HaveCount(10).And.NotContain(row => row.Name == "Quiet Q");
        tab.GetMostEfficientMemberName().Should().Be("Quiet Q");
        tab.GetMostEfficientMemberRate().Should().Be($"{NumberFormat.Decimal2(4)} per 100 messages");
    }

    [Fact]
    public void Group_WithoutAnEfficientMember_HasNoRate()
    {
        // Arrange — nobody clears the message floor.
        var tab = new TestTab(BuildOverflowGroup());

        // Act & Assert
        tab.GetMostEfficientMemberName().Should().Be(Dash);
        tab.GetMostEfficientMemberRate().Should().BeNull();
    }

    [Fact]
    public void Group_TopReactionsColumn_RendersCustomEmojiAsPlaceholder()
    {
        // Arrange
        var tab = new TestTab(BuildCustomReactionGroup());

        // Act
        var cell = Cell(tab.GetInfluenceBreakdown(), "Cee C", "Top reactions");

        // Assert
        cell.Should().Contain(CustomEmojiGlyph, "custom emoji have no standard glyph");
        cell.Should().NotContain("premium99", "the raw custom-emoji key must never leak into the UI");
    }

    // Twelve members, each with one reacted-to message, so the roster overflows the top-K.
    private static DialogAnalysisResult BuildOverflowGroup()
    {
        var users = Enumerable.Range(1, 12)
            .Select(i => new User { Id = $"u{i}", FirstName = $"U{i}", LastName = "X" })
            .ToList();
        var start = new DateTime(2024, 5, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = users
            .Select((user, i) => TestMessages.Text($"m{i}", user.Id, start.AddMinutes(i), "hi", reactions: [Reaction("👍", 1)]))
            .ToList();
        return Group(messages, users);
    }

    // "Hi" clears the message floor; "Lo" draws engagement on one message, below it; "Mid" qualifies at a lower rate.
    private static DialogAnalysisResult BuildRateGroup(bool withNames = true)
    {
        var users = new List<User>
        {
            new() { Id = "hi", FirstName = "Hi", LastName = "H" },
            new() { Id = "lo", FirstName = "Lo", LastName = "L" },
            new() { Id = "mid", FirstName = "Mid", LastName = "M" },
            new() { Id = "few", FirstName = "Few", LastName = "F" },
        };
        if (!withNames)
            users = [.. users.Select(user => new User { Id = user.Id })];

        var start = new DateTime(2024, 3, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>();
        for (int i = 0; i < StatisticsDisplayConstants.Influence.MinMessagesForEngagementRate; i++)
            messages.Add(TestMessages.Text($"hi{i}", "hi", start.AddMinutes(i), "msg", reactions: i < 2 ? [Reaction("👍", 1)] : null));
        messages.Add(TestMessages.Text("lo0", "lo", start.AddMinutes(20), "rare", reactions: [Reaction("🔥", 1)]));
        // Seven messages, each reacted to: the highest rate, but on a handful of messages.
        for (int i = 0; i < 7; i++)
            messages.Add(TestMessages.Text($"few{i}", "few", start.AddHours(2).AddMinutes(i), "lucky", reactions: [Reaction("👍", 1)]));
        for (int i = 0; i < 5; i++)
            messages.Add(TestMessages.Text($"mid{i}", "mid", start.AddMinutes(30 + i), "hello"));
        messages.Add(TestMessages.Text("hiReply", "hi", start.AddMinutes(40), "re", replyTo: "mid0"));
        return Group(messages, users);
    }

    private static DialogAnalysisResult BuildFoldedEfficientGroup()
    {
        const int floor = StatisticsDisplayConstants.Influence.MinMessagesForEngagementRate;
        var quiet = new User { Id = "quiet", FirstName = "Quiet", LastName = "Q" };
        var busy = Enumerable.Range(1, 11).Select(i => new User { Id = $"b{i}", FirstName = $"Busy{i}", LastName = "B" }).ToList();
        var start = new DateTime(2024, 3, 1, 9, 0, 0, DateTimeKind.Utc);

        IEnumerable<Message> MessagesOf(User user, int count, int reacted) => Enumerable.Range(0, count)
            .Select(i => TestMessages.Text($"{user.Id}-{i}", user.Id, start.AddMinutes(i), "msg", reactions: i < reacted ? [Reaction("👍", 1)] : null));

        return Group(
            [.. busy.SelectMany(user => MessagesOf(user, 3 * floor, reacted: 3)), .. MessagesOf(quiet, floor, reacted: 2)],
            [.. busy, quiet]);
    }

    // "Cee" only ever draws a custom (premium) emoji.
    private static DialogAnalysisResult BuildCustomReactionGroup()
    {
        var users = new List<User>
        {
            new() { Id = "c", FirstName = "Cee", LastName = "C" },
            new() { Id = "d", FirstName = "Dee", LastName = "D" },
            new() { Id = "e", FirstName = "Eee", LastName = "E" },
        };
        var start = new DateTime(2024, 4, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>();
        for (int i = 0; i < 5; i++)
            messages.Add(TestMessages.Text($"c{i}", "c", start.AddMinutes(i), "msg", reactions: i < 3 ? [Custom("premium99", 2)] : null));
        for (int i = 0; i < 5; i++)
            messages.Add(TestMessages.Text($"d{i}", "d", start.AddMinutes(10 + i), "hi", reactions: i < 1 ? [Reaction("👍", 1)] : null));
        messages.Add(TestMessages.Text("e0", "e", start.AddMinutes(20), "yo"));
        return Group(messages, users);
    }

    private static DialogAnalysisResult Group(IReadOnlyList<Message> messages, List<User> users) =>
        new("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

    private static Reaction Reaction(string emoji, int count) => new() { Emoji = emoji, Count = count };

    private static Reaction Custom(string emoji, int count) => new() { Emoji = emoji, Count = count, IsCustomEmoji = true };

    private static string Cell(GroupBreakdown breakdown, string memberName, string columnTitle) =>
        ColumnValue(breakdown, breakdown.Rows.Single(row => row.Name == memberName), columnTitle);

    private static string ColumnValue(GroupBreakdown breakdown, GroupBreakdownRow row, string columnTitle)
    {
        var index = breakdown.ColumnTitles.ToList().IndexOf(columnTitle);
        index.Should().BeGreaterThanOrEqualTo(0, $"column '{columnTitle}' should exist");
        return row.Cells[index];
    }

    private sealed class TestTab : InfluenceTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public bool GetIsGroup() => IsGroup;
        public GroupBreakdown GetInfluenceBreakdown() => InfluenceBreakdown;
        public string GetTopMemberName() => TopMemberName;
        public string GetMostEfficientMemberName() => MostEfficientMemberName;
        public string? GetMostEfficientMemberRate() => MostEfficientMemberRate;
    }
}
