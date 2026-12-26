using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalFreshnessTests
{
    private static readonly IReadOnlyDictionary<string, ScoutedSignal> NoScout =
        new Dictionary<string, ScoutedSignal>();

    private static StoredChatSummary Stored(string dialogId, DialogKind kind = DialogKind.Private) => new()
    {
        Summary = Summaries.Chat(dialogId, kind: kind),
        SummarizedAtUtc = new DateTime(2026, 1, 1),
    };

    private const string Zone = "UTC";

    private static SummaryBasis Basis(string settingsHash) => new(settingsHash, Zone);

    private static GlobalFreshness.StalenessClassifier Verdicts(IReadOnlyDictionary<string, SummaryStaleness> byId) =>
        (summary, _, _, _, _) => byId.GetValueOrDefault(summary.DialogId, SummaryStaleness.Fresh);

    [Fact]
    public void NoSummaries_IsEmptyAndReportsNoCoverage()
    {
        // Arrange & Act
        var freshness = GlobalFreshness.Compute([], NoScout, Basis("hash"), Verdicts(new Dictionary<string, SummaryStaleness>()));

        // Assert
        freshness.HasSummaries.Should().BeFalse();
        freshness.HasStale.Should().BeFalse();
        freshness.NeedsDownload.Should().BeEmpty();
        freshness.NeedsRecompute.Should().BeEmpty();
    }

    [Fact]
    public void AllFresh_HasSummariesButNothingStale()
    {
        // Arrange
        var stored = new[] { Stored("a"), Stored("b") };

        // Act
        var freshness = GlobalFreshness.Compute(stored, NoScout, Basis("hash"), Verdicts(new Dictionary<string, SummaryStaleness>()));

        // Assert
        freshness.HasSummaries.Should().BeTrue();
        freshness.SummaryCount.Should().Be(2);
        freshness.HasStale.Should().BeFalse();
    }

    [Fact]
    public void NewMessages_RouteToDownload_SettingsChanges_RouteToRecompute()
    {
        // Arrange
        var stored = new[] { Stored("dl"), Stored("rc"), Stored("fresh") };
        var verdicts = new Dictionary<string, SummaryStaleness>
        {
            ["dl"] = SummaryStaleness.NeedsDownload,
            ["rc"] = SummaryStaleness.NeedsRecompute,
        };

        // Act
        var freshness = GlobalFreshness.Compute(stored, NoScout, Basis("hash"), Verdicts(verdicts));

        // Assert
        freshness.HasStale.Should().BeTrue();
        freshness.NeedsDownloadCount.Should().Be(1);
        freshness.NeedsRecomputeCount.Should().Be(1);
        freshness.NeedsDownload.Single().Id.Id.Should().Be("dl");
        freshness.NeedsRecompute.Single().Id.Id.Should().Be("rc");
    }

    [Fact]
    public void Selections_AreKindQualified()
    {
        // Arrange
        var stored = new[]
        {
            Stored("p", DialogKind.Private),
            Stored("g", DialogKind.Group),
        };
        var verdicts = new Dictionary<string, SummaryStaleness>
        {
            ["p"] = SummaryStaleness.NeedsDownload,
            ["g"] = SummaryStaleness.NeedsDownload,
        };

        // Act
        var freshness = GlobalFreshness.Compute(stored, NoScout, Basis("hash"), Verdicts(verdicts));

        // Assert
        freshness.NeedsDownload.Should().ContainSingle(s => s.Id.Id == "p" && s.Kind == ConversationKind.Private);
        freshness.NeedsDownload.Should().ContainSingle(s => s.Id.Id == "g" && s.Kind == ConversationKind.Group);
    }

    [Fact]
    public void ScoutedSignal_IsPassedToTheClassifierPerChat()
    {
        // Arrange
        var stored = new[] { Stored("a") };
        var scouted = new Dictionary<string, ScoutedSignal>
        {
            ["a"] = new ScoutedSignal("m99", new DateTime(2026, 6, 1), "stamp"),
        };

        string? seenId = null;
        DateTime? seenDate = null;
        string? seenStamp = null;
        GlobalFreshness.StalenessClassifier capturing = (_, _, lastMessageId, lastMessageDate, contentStamp) =>
        {
            seenId = lastMessageId;
            seenDate = lastMessageDate;
            seenStamp = contentStamp;
            return SummaryStaleness.Fresh;
        };

        // Act
        GlobalFreshness.Compute(stored, scouted, Basis("hash"), capturing);

        // Assert
        seenId.Should().Be("m99");
        seenDate.Should().Be(new DateTime(2026, 6, 1));
        seenStamp.Should().Be("stamp");
    }

    [Fact]
    public void MissingScoutedSignal_PassesNullsToTheClassifier()
    {
        // Arrange
        var stored = new[] { Stored("a") };

        string? seenId = "sentinel";
        GlobalFreshness.StalenessClassifier capturing = (_, _, lastMessageId, _, _) =>
        {
            seenId = lastMessageId;
            return SummaryStaleness.Fresh;
        };

        // Act
        GlobalFreshness.Compute(stored, NoScout, Basis("hash"), capturing);

        // Assert
        seenId.Should().BeNull("an unscouted chat has no cheap freshness signal");
    }

    [Fact]
    public void RecomputeLoop_ClosesEndToEnd_WithTheRealStalenessRule()
    {
        // Arrange
        GlobalFreshness.StalenessClassifier rule = ChatSummaryStaleness.Classify;

        // Act
        var underOldSettings = new[] { StoredWithHash("old-hash") };

        // Assert
        GlobalFreshness.Compute(underOldSettings, NoScout, Basis("old-hash"), rule).HasStale.Should().BeFalse();

        // A new settings hash needs a recompute, not a download: the corpus is complete.
        var afterSettingsChange = GlobalFreshness.Compute(underOldSettings, NoScout, Basis("new-hash"), rule);
        afterSettingsChange.NeedsRecomputeCount.Should().Be(1);
        afterSettingsChange.NeedsDownloadCount.Should().Be(0);

        var afterRecompute = new[] { StoredWithHash("new-hash") };
        GlobalFreshness.Compute(afterRecompute, NoScout, Basis("new-hash"), rule).HasStale.Should().BeFalse();
    }

    private static StoredChatSummary StoredWithHash(string settingsHash) => new()
    {
        Summary = Summaries.Chat("a") with { SettingsHash = settingsHash, ZonesKey = Zone },
        SummarizedAtUtc = new DateTime(2026, 1, 1),
    };
}
