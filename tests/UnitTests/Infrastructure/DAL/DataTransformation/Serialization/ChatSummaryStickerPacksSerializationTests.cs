using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Serialization;

public class ChatSummaryStickerPacksSerializationTests
{
    private readonly ProtoBufSerializationService _serializer = new();

    private StoredChatSummary RoundTrip(ChatSummary summary)
    {
        var bytes = _serializer.Serialize(CachedChatSummary.FromSummary(summary, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        return ((CachedChatSummary)_serializer.Deserialize(bytes, typeof(CachedChatSummary))).ToStored();
    }

    [Fact]
    public void TheOwnersStickerPacks_SurviveTheCache_WithACoverThatHasNoEmoji()
    {
        // Arrange
        ChatSummaryStickerPack[] packs =
        [
            new() { SetId = 100, AccessHash = -7, Count = 5, CoverStickerId = 900, CoverAltEmoji = "🐼", CoverMessageId = "41" },
            new() { SetId = 200, AccessHash = 8, Count = 1, CoverStickerId = 901, CoverAltEmoji = string.Empty, CoverMessageId = "42" },
        ];
        var summary = Summaries.Chat("1") with { OwnerStickerPacks = packs };

        // Act
        var restored = RoundTrip(summary).Summary;

        // Assert
        restored.OwnerStickerPacks.Should().BeEquivalentTo(packs, options => options.WithStrictOrdering());
    }

    [Fact]
    public void ASummaryWithoutStickerPacks_ComesBackWithAnEmptyList()
    {
        // Act
        var restored = RoundTrip(Summaries.Chat("1")).Summary;

        // Assert
        restored.OwnerStickerPacks.Should().BeEmpty();
    }
}
