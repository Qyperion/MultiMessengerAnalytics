using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Debug;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Debug;

public class MessageParseDebugTests
{
    [Fact]
    public void Build_CountsALinkHiddenUnderWords_AsTheLinkCardsDo()
    {
        // Arrange
        var message = TestMessages.Text("1", "a", new DateTime(2024, 1, 1, 12, 0, 0), "see the docs");
        message.Entities = [new TextEntity { Type = TextEntityType.TextUrl, Offset = 8, Length = 4, Url = "https://example.org/docs" }];

        // Act
        var row = MessageParseDebug.Build([message], new StatisticsConfiguration()).Single();

        // Assert
        row.Links.Select(link => link.Url).Should().Equal("https://example.org/docs");
    }

    [Fact]
    public void Build_EndsAMessageWithItsLastVisibleGrapheme_AsTheEndingsDo()
    {
        // Arrange
        var message = TestMessages.Text("1", "a", new DateTime(2024, 1, 1, 12, 0, 0), "ok 👍🏽 ");

        // Act
        var row = MessageParseDebug.Build([message], new StatisticsConfiguration()).Single();

        // Assert
        row.LastChar.Should().Be("👍🏽");
    }
}
