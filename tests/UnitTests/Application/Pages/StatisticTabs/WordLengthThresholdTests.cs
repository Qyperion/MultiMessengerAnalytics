using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class WordLengthThresholdTests
{
    [Fact]
    public void HighlightsTopWord_IsTheFirstWordOfTheWordsTabRanking()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Alice" },
            new() { Id = "u2", FirstName = "Bob" },
        };
        var messages = new List<Message>
        {
            Message("m1", "u1", "ok ok ok net net weekend"),
            Message("m2", "u2", "ok ok net weekend"),
        };
        var highlights = Analyses.Highlights(messages, users);
        var cloudMinWordLength = new WordCloudSettings().MinWordLength;

        // Act
        var wordsTabFirst = new WordsStatistics(new MessagesCache(messages)).WordsCounts
            .First(word => word.Word.Length >= cloudMinWordLength);

        // Assert
        highlights.TopWords[0].Word.Should().Be("net").And.Be(wordsTabFirst.Word);
    }

    [Fact]
    public void TopWordCaption_NamesTheSharedThreshold()
    {
        // Act
        var caption = TopWordLabel.Caption(5);

        // Assert
        caption.Should().Be($"used 5 times · words of ≥{StatisticsConstants.Words.DefaultMinWordLength} letters");
        StatisticsConstants.Words.DefaultMinWordLength.Should().Be(3);
    }

    private static Message Message(string id, string fromId, string text) =>
        TestMessages.Text(id, fromId, new DateTime(2024, 1, 1, 9, 0, 0), text);
}
