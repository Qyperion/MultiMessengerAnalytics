using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Serialization;

public class ChatSummaryForwardSourcesSerializationTests
{
    private readonly ProtoBufSerializationService _serializer = new();

    [Fact]
    public void TheOwnersForwardSources_KeepTheirAccounts_AndASourceWithoutOneStaysWithout()
    {
        // Arrange
        ChatSummaryForwardSource[] sources =
        [
            new() { Name = "Bob", Count = 3, SourceUserId = "bob" },
            new() { Name = "News", Count = 2 },
            new() { Name = "Hidden", IsHidden = true, Count = 1 },
        ];
        var summary = Summaries.Chat("1") with { OwnerForwardSources = sources };

        // Act
        var bytes = _serializer.Serialize(CachedChatSummary.FromSummary(summary, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        var restored = ((CachedChatSummary)_serializer.Deserialize(bytes, typeof(CachedChatSummary))).ToStored().Summary;

        // Assert
        restored.OwnerForwardSources.Should().BeEquivalentTo(sources, options => options.WithStrictOrdering());
    }
}
