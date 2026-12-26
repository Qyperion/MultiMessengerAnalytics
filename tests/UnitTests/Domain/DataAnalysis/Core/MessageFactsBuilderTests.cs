using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Collections.Concurrent;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class MessageFactsBuilderTests
{
    [Fact]
    public void BuildAll_WithCancelledAnalysis_StopsTokenizing()
    {
        // Arrange
        var (messages, _) = TextConversation.Build(5, 5);
        var parallelOptions = AnalysisParallelism.For(new CancellationToken(canceled: true));

        // Act
        var act = () => MessageFactsBuilder.BuildAll(messages, parallelOptions);

        // Assert
        act.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void BuildAll_KeepsTheOrderOfTheMessages()
    {
        // Arrange
        var (messages, _) = TextConversation.Build(40, 40);

        // Act
        var facts = MessageFactsBuilder.BuildAll(messages, AnalysisParallelism.For(CancellationToken.None));

        // Assert
        facts.Select(fact => fact.Message).Should().Equal(messages);
    }

    [Fact]
    public void CreateFact_TextWithoutLinks_SharesTheEmojiOfTheRawText()
    {
        // Arrange
        var message = TestMessages.Text("1", "a", new DateTime(2024, 1, 1), "hello 😀 world 🎉");

        // Act
        var fact = MessageFactsBuilder.CreateFact(message, new ConcurrentDictionary<string, string>());

        // Assert
        fact.Emojis.Should().Equal("😀", "🎉");
        fact.EmojisWithoutLinks.Should().BeSameAs(fact.Emojis);
    }

    [Fact]
    public void CreateFact_EmojiGluedToALink_CountsOnlyInTheRawText()
    {
        // Arrange
        var message = TestMessages.Text("1", "a", new DateTime(2024, 1, 1), "see https://x.io/ℹ️ now ✅");

        // Act
        var fact = MessageFactsBuilder.CreateFact(message, new ConcurrentDictionary<string, string>());

        // Assert
        fact.Emojis.Should().Equal("ℹ️", "✅");
        fact.EmojisWithoutLinks.Should().Equal("✅");
    }
}
