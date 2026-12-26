using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public sealed class ChatSummaryStalenessTests
{
    private static readonly DateTime LastDate = new(2026, 7, 1, 10, 0, 0);

    [Fact]
    public void Classify_WithMatchingEverything_IsFresh()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: LastDate)
            .Should().Be(SummaryStaleness.Fresh);
    }

    [Fact]
    public void Classify_WithoutScoutingSignal_IsFresh()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: null, scoutedLastMessageDate: null)
            .Should().Be(SummaryStaleness.Fresh);
    }

    [Theory]
    [InlineData("b", "a")]
    [InlineData("b", null)]
    public void Classify_WithTheSameLastMessageButOtherContent_NeedsDownload(string scoutedStamp, string? summaryStamp)
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: LastDate, scoutedContentStamp: scoutedStamp, summaryContentStamp: summaryStamp)
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    [Theory]
    [InlineData("a", "a")]
    [InlineData(null, "a")]
    [InlineData(null, null)]
    public void Classify_WithTheSameContent_OrNoneNamed_IsFresh(string? scoutedStamp, string? summaryStamp)
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: LastDate, scoutedContentStamp: scoutedStamp, summaryContentStamp: summaryStamp)
            .Should().Be(SummaryStaleness.Fresh);
    }

    [Fact]
    public void Classify_WithNewerScoutedMessageId_NeedsDownload()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "101", scoutedLastMessageDate: null)
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    [Fact]
    public void Classify_WithNewerScoutedMessageDate_NeedsDownload()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: null, scoutedLastMessageDate: LastDate.AddMinutes(1))
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    [Fact]
    public void Classify_WithOlderScoutedMessageDate_IsFresh()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: null, scoutedLastMessageDate: LastDate.AddMinutes(-1))
            .Should().Be(SummaryStaleness.Fresh);
    }

    [Fact]
    public void Classify_WithChangedSettingsHash_NeedsRecompute()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: null, currentSettingsHash: "other")
            .Should().Be(SummaryStaleness.NeedsRecompute);
    }

    [Fact]
    public void Classify_WithSummaryDatedInAnotherZone_NeedsRecompute()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: null, summaryTimeZoneId: "UTC", currentTimeZoneId: "Europe/Kyiv")
            .Should().Be(SummaryStaleness.NeedsRecompute);
    }

    [Fact]
    public void Classify_WithTheSameLastMessageShownInAZoneFurtherEast_NeedsRecompute()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: LastDate.AddHours(6), summaryTimeZoneId: "Europe/Kyiv", currentTimeZoneId: "Asia/Tokyo")
            .Should().Be(SummaryStaleness.NeedsRecompute);
    }

    [Fact]
    public void Classify_WithAnotherLastMessageInAnotherZone_NeedsDownload()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "101", scoutedLastMessageDate: LastDate.AddHours(6), summaryTimeZoneId: "Europe/Kyiv", currentTimeZoneId: "Asia/Tokyo")
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    [Fact]
    public void Classify_WithOtherContentInAnotherZone_NeedsDownload()
    {
        // Act & Assert
        StalenessOf(
                scoutedLastMessageId: "100", scoutedLastMessageDate: LastDate.AddHours(6), scoutedContentStamp: "b", summaryContentStamp: "a",
                summaryTimeZoneId: "Europe/Kyiv", currentTimeZoneId: "Asia/Tokyo")
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    [Fact]
    public void Classify_WithSummaryOfNoZone_NeedsRecompute()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: null, summaryTimeZoneId: null, currentTimeZoneId: "Europe/Kyiv")
            .Should().Be(SummaryStaleness.NeedsRecompute);
    }

    [Fact]
    public void Classify_WithOutdatedSchemaVersion_NeedsRecompute()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "100", scoutedLastMessageDate: null, schemaVersion: ChatSummary.CurrentSchemaVersion - 1)
            .Should().Be(SummaryStaleness.NeedsRecompute);
    }

    [Fact]
    public void Classify_WithNewMessagesAndChangedSettings_NeedsDownload()
    {
        // Act & Assert
        StalenessOf(scoutedLastMessageId: "101", scoutedLastMessageDate: null, currentSettingsHash: "other")
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    private static SummaryStaleness StalenessOf(
        string? scoutedLastMessageId,
        DateTime? scoutedLastMessageDate,
        string? scoutedContentStamp = null,
        string? summaryContentStamp = null,
        string currentSettingsHash = "hash",
        int schemaVersion = ChatSummary.CurrentSchemaVersion,
        string? summaryTimeZoneId = "UTC",
        string currentTimeZoneId = "UTC")
    {
        var summary = Summaries.Chat("1", last: LastDate) with
        {
            LastMessageId = "100",
            ContentStamp = summaryContentStamp,
            ZonesKey = summaryTimeZoneId,
            SchemaVersion = schemaVersion,
        };

        return ChatSummaryStaleness.Classify(
            summary, new SummaryBasis(currentSettingsHash, currentTimeZoneId), scoutedLastMessageId, scoutedLastMessageDate, scoutedContentStamp);
    }
}
