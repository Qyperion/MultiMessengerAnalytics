using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalPresentationContextTests
{
    private static ChatSummary Chat(string dialogId, int allMessagesCount, DialogKind kind = DialogKind.Private) =>
        Summaries.Chat(dialogId, allMessagesCount, kind) with { Name = $"Chat {dialogId}" };

    private static GlobalPresentationContext Context(params ChatSummary[] summaries) => new(Summaries.Result(summaries));

    [Fact]
    public void RankedChats_AreBusiestFirst()
    {
        // Arrange & Act
        var context = Context(Chat("small", 10), Chat("big", 100), Chat("mid", 40));

        // Assert
        context.RankedChats.Select(row => row.Summary.DialogId).Should().Equal("big", "mid", "small");
    }

    [Fact]
    public void ChatColorMap_GivesVividToBusiestAndFoldsTheTailToOthers()
    {
        // Arrange
        var summaries = Enumerable.Range(0, UserColorsPalette.TopColorCount + 1)
            .Select(i => Chat(string.Create(CultureInfo.InvariantCulture, $"chat{i:00}"), allMessagesCount: 1000 - i))
            .ToArray();
        var context = Context(summaries);

        var ranked = context.RankedChats;

        // Act
        var colors = ranked.Select(context.ColorFor).ToList();

        // Assert
        var vivid = colors.Take(UserColorsPalette.TopColorCount).ToList();
        vivid.Should().OnlyHaveUniqueItems();
        vivid.Should().NotContain(UserColorsPalette.Others);
        colors[^1].Should().Be(UserColorsPalette.Others);
    }

    [Fact]
    public void ChatColorMap_LeavesBlueAndGreenToTheMeAndPartnersScopes()
    {
        // Arrange
        var summaries = Enumerable.Range(0, UserColorsPalette.TopColorCount + 1)
            .Select(i => Chat(string.Create(CultureInfo.InvariantCulture, $"chat{i:00}"), allMessagesCount: 1000 - i))
            .ToArray();
        var context = Context(summaries);

        // Act
        var colors = context.RankedChats.Select(context.ColorFor).ToList();

        // Assert
        colors.Should().NotContain([UserColorsPalette.Primary, UserColorsPalette.Secondary]);
        colors[0].Should().Be(UserColorsPalette.Series[2], "the busiest chat takes the first hue past the scope pair");
    }

    [Fact]
    public void ChatColorMap_IsKindQualified_SoEqualRawIdsNeverCollide()
    {
        // Arrange
        var context = Context(Chat("5", 30, DialogKind.Private), Chat("5", 90, DialogKind.Group));

        var privateRow = context.RankedChats.Single(row => row.Summary.DialogKind == DialogKind.Private);

        // Act
        var groupRow = context.RankedChats.Single(row => row.Summary.DialogKind == DialogKind.Group);

        // Assert
        GlobalPresentationContext.ChatKey(privateRow).Should().NotBe(GlobalPresentationContext.ChatKey(groupRow));
        context.ColorFor(groupRow).Should().Be(UserColorsPalette.Series[2], "the busier chat ranks first");
        context.ColorFor(privateRow).Should().Be(UserColorsPalette.Series[3]);
    }

    [Fact]
    public void BuildChatBreakdown_FoldsTopKPlusOthers_WithContinuingTailRanks()
    {
        // Arrange
        var context = Context(Chat("a", 50), Chat("b", 40), Chat("c", 30), Chat("d", 20), Chat("e", 10));

        // Act
        var breakdown = context.BuildChatBreakdown(
            "messages",
            rankMetric: row => row.Summary.All.MessagesCount,
            columns: [new ChatBreakdownColumn("Messages", MessagesSum)],
            topK: 2);

        // Assert
        breakdown.NamedRows.Select(row => row.Name).Should().Equal("Chat a", "Chat b");
        breakdown.NamedRows.Select(row => row.BarValue).Should().Equal(50, 40);

        var others = breakdown.Rows.Single(row => row.IsOthers);
        others.Name.Should().Be("Others (3)");
        others.BarValue.Should().Be(60);            // 30 + 20 + 10
        others.Cells[0].Should().Be("60");

        breakdown.TailRows.Select(row => row.Rank).Should().Equal(3, 4, 5);
        breakdown.TailRows.Select(row => row.Name).Should().Equal("Chat c", "Chat d", "Chat e");
    }

    [Fact]
    public void BuildChatBreakdown_CarriesTheKindQualifiedChatKeyForHighlighting()
    {
        // Arrange
        var context = Context(Chat("a", 50, DialogKind.Group));

        // Act
        var breakdown = context.BuildChatBreakdown(
            "messages",
            rankMetric: row => row.Summary.All.MessagesCount,
            columns: [new ChatBreakdownColumn("Messages", MessagesSum)]);

        // Assert
        breakdown.NamedRows.Single().UserId.Should().Be($"{(int)DialogKind.Group}:a");
    }

    [Fact]
    public void BuildChatBreakdown_DropsChatsWithANonPositiveMetric()
    {
        // Arrange
        var context = Context(Chat("a", 50), Chat("silent", 0));

        // Act
        var breakdown = context.BuildChatBreakdown(
            "messages",
            rankMetric: row => row.Summary.All.MessagesCount,
            columns: [new ChatBreakdownColumn("Messages", MessagesSum)]);

        // Assert
        breakdown.NamedRows.Select(row => row.Name).Should().Equal("Chat a");
    }

    [Fact]
    public void Memoization_ReturnsTheSameInstanceForTheSameKey()
    {
        // Arrange & Act
        var context = Context(Chat("a", 50), Chat("b", 40));

        // Assert
        context.ChatColorMap.Should().BeSameAs(context.ChatColorMap);

        var first = context.BuildChatBreakdown("k", row => row.Summary.All.MessagesCount, [new ChatBreakdownColumn("Messages", MessagesSum)]);
        var second = context.BuildChatBreakdown("k", row => row.Summary.All.MessagesCount, [new ChatBreakdownColumn("Messages", MessagesSum)]);
        first.Should().BeSameAs(second);
    }

    private static string MessagesSum(IReadOnlyList<ChatComparisonRow> rows) =>
        rows.Sum(row => row.Summary.All.MessagesCount).ToString(CultureInfo.InvariantCulture);
}
