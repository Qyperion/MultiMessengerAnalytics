using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

public class WritingAnalysisTests
{
    [Fact]
    public void CacheConstructor_EmptyCache_UsesSharedEmptyInstances()
    {
        // Arrange
        var emptyCache = new MessagesCache(Array.Empty<Message>());

        // Act
        var writing = Analyze(emptyCache);

        // Assert — empty input yields the never-null Empty singletons, not null.
        writing.MessagesPattern.Should().BeSameAs(MessagesPattern.Empty);
        writing.LanguageStatistics.Should().BeSameAs(LanguageStatistics.Empty);
    }

    [Fact]
    public void CacheConstructor_NoTextMessages_UsesSharedEmptyInstances()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "1",
                Date = new DateTime(2024, 1, 1, 10, 0, 0),
                Media = new() { Type = MediaType.Photo },
            },
        };

        // Act
        var writing = Analyze(new MessagesCache(messages));

        // Assert — a scope without text yields the Empty singletons, the same as an empty one.
        writing.MessagesPattern.Should().BeSameAs(MessagesPattern.Empty);
        writing.LanguageStatistics.Should().BeSameAs(LanguageStatistics.Empty);
    }

    [Fact]
    public void CacheConstructor_MessagesWithText_BuildsBothSubAnalyses()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "1",
                Date = new DateTime(2024, 1, 1, 10, 0, 0),
                Text = "This is a deliberately long English smoke-test sentence for detection.",
            },
        };

        // Act
        var writing = Analyze(new MessagesCache(messages));

        // Assert
        writing.MessagesPattern.Should().NotBeNull();
        writing.LanguageStatistics.Should().NotBeNull();
        writing.MessagesPattern.TotalCharsCaseInfo.Should().NotBeNull();
    }

    // The namespace of this test ends in WritingAnalysis and hides the type of the same name.
    private static MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis.WritingAnalysis Analyze(MessagesCache cache) =>
        new(cache);
}
