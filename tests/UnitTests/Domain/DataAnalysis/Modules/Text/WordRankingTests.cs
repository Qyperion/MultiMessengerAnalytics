using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class WordRankingTests
{
    [Fact]
    public void CountWords_SkipsWordsShorterThanTheMinimum()
    {
        // Arrange
        var facts = Facts("ok net weekend ok", "net weekend");

        // Act
        var counts = WordRanking.CountWords(facts, minWordLength: 3);

        // Assert
        counts.Should().BeEquivalentTo(new Dictionary<string, int> { ["net"] = 2, ["weekend"] = 2 });
    }

    [Fact]
    public void CountEmojis_LeavesOutTheEmojiOfLinks()
    {
        // Arrange
        MessageFacts[] facts =
        [
            Fact(emojis: ["🔥", "🔥"], emojisWithoutLinks: ["🔥"]),
            Fact(emojis: ["😀"], emojisWithoutLinks: ["😀"]),
        ];

        // Act
        var counts = WordRanking.CountEmojis(facts);

        // Assert
        counts.Should().BeEquivalentTo(new Dictionary<string, int> { ["🔥"] = 1, ["😀"] = 1 });
    }

    [Fact]
    public void Rank_PutsTheOrdinallySmallerTokenFirstOnATie()
    {
        // Arrange — counted in the order a first-use tie-break would keep.
        var counts = new Dictionary<string, int> { ["plans"] = 2, ["weekend"] = 3, ["coffee"] = 2, ["blazor"] = 2 };

        // Act
        var ranked = WordRanking.Rank(counts).Select(entry => entry.Key);

        // Assert
        ranked.Should().Equal("weekend", "blazor", "coffee", "plans");
    }

    private static IReadOnlyList<MessageFacts> Facts(params string[] texts) =>
        new MessagesCache(texts
            .Select((text, index) => new Message
            {
                MessageId = $"m{index}",
                FromId = "u1",
                Date = new DateTime(2024, 1, 1, 9, index, 0),
                Text = text,
            })
            .ToList())
        .TextFacts;

    private static MessageFacts Fact(string[] emojis, string[] emojisWithoutLinks) => new()
    {
        Message = new Message { MessageId = "m", FromId = "u1" },
        IsText = true,
        TextLength = 1,
        Words = [],
        Emojis = emojis,
        EmojisWithoutLinks = emojisWithoutLinks,
        LinkParseResult = null,
        ReactionsCount = 0,
    };
}
