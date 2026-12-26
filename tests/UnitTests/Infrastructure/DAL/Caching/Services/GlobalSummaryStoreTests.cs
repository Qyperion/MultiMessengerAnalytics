using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public sealed class GlobalSummaryStoreTests
{
    private const string OwnerId = "g1";
    private static readonly DateTime SummarizedAtUtc = new(2026, 7, 10, 8, 0, 0, DateTimeKind.Utc);

    private static readonly Lazy<ChatSummary> PrivateSummary = new(() =>
    {
        var (messages, users) = GroupConversation.Build(2);
        var analysis = Analyses.PrivateChat("private-2", "Private subject", messages, users);
        return Summaries.Of(analysis, OwnerId) with { ZonesKey = "Europe/Kyiv", ContentStamp = "3f2a" };
    });

    private static readonly Lazy<ChatSummary> GroupSummary = new(() =>
    {
        var (messages, users) = GroupConversation.Build(10);
        var analysis = new DialogAnalysisResult("group-10", "Group subject", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);
        var summary = Summaries.Of(analysis, OwnerId);
        return summary with { Authors = [.. summary.Authors.Select((author, index) => author with { IsBot = index == 0 })] };
    });

    [Fact]
    public async Task Upsert_ThenGetAcrossNewLiteDbSession_RoundTripsEveryField()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();

        using (var writeCache = TestCaches.Open(database.Open()))
        {
            var writeStore = new GlobalSummaryStore(() => writeCache);
            (await writeStore.Upsert(PrivateSummary.Value, SummarizedAtUtc, cancellationToken)).Should().BeTrue();
            (await writeStore.Upsert(GroupSummary.Value, SummarizedAtUtc, cancellationToken)).Should().BeTrue();
        }

        using var readCache = TestCaches.Open(database.Open());
        var readStore = new GlobalSummaryStore(() => readCache);
        var restoredPrivate = (await readStore.Get(DialogKind.Private, "private-2", cancellationToken))!;
        var restoredGroup = (await readStore.Get(DialogKind.Group, "group-10", cancellationToken))!;

        // Act
        using var _ = new AssertionScope();

        // Assert
        restoredPrivate.SummarizedAtUtc.Should().Be(SummarizedAtUtc);
        restoredPrivate.Summary.Should().BeEquivalentTo(PrivateSummary.Value);
        restoredPrivate.Summary.OwnerDays.Should().NotBeEmpty();
        restoredGroup.SummarizedAtUtc.Should().Be(SummarizedAtUtc);
        restoredGroup.Summary.Should().BeEquivalentTo(GroupSummary.Value);
    }

    [Fact]
    public async Task Upsert_ThenGet_RoundTripsTheOwnerPeerStyleSimilarity()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var summary = PrivateSummary.Value with { DialogId = "styled", OwnerPeerStyleSimilarity = 0.725 };

        using (var writeCache = TestCaches.Open(database.Open()))
            (await new GlobalSummaryStore(() => writeCache).Upsert(summary, SummarizedAtUtc, TestContext.Current.CancellationToken)).Should().BeTrue();

        using var readCache = TestCaches.Open(database.Open());

        // Act
        var restored = await new GlobalSummaryStore(() => readCache).Get(DialogKind.Private, "styled", TestContext.Current.CancellationToken);

        // Assert
        restored!.Summary.OwnerPeerStyleSimilarity.Should().Be(0.725);
    }

    [Fact]
    public async Task Upsert_ThenGet_RoundTripsHowManyCallsKeptTheirLength()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var summary = PrivateSummary.Value with
        {
            DialogId = "timed",
            Owner = PrivateSummary.Value.Owner with { CompletedCallsCount = 4, TimedCallsCount = 3 },
            Others = PrivateSummary.Value.Others with { CompletedCallsCount = 1, TimedCallsCount = 0 },
        };

        using (var writeCache = TestCaches.Open(database.Open()))
            (await new GlobalSummaryStore(() => writeCache).Upsert(summary, SummarizedAtUtc, TestContext.Current.CancellationToken)).Should().BeTrue();

        using var readCache = TestCaches.Open(database.Open());

        // Act
        var restored = (await new GlobalSummaryStore(() => readCache).Get(DialogKind.Private, "timed", TestContext.Current.CancellationToken))!.Summary;

        // Assert
        restored.Owner.TimedCallsCount.Should().Be(3);
        restored.Others.CallsDurationUnknown.Should().BeTrue();
    }

    [Fact]
    public async Task Upsert_WithEmptySides_RestoresEmptyCollectionsNotNulls()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalSummaryStore(() => cache);
        var summary = Summaries.Chat("empty-1") with { Name = "Empty", LastMessageId = "0" };

        await store.Upsert(summary, SummarizedAtUtc, TestContext.Current.CancellationToken);
        var restored = (await store.Get(DialogKind.Private, "empty-1", TestContext.Current.CancellationToken))!.Summary;

        // Act
        using var _ = new AssertionScope();

        // Assert
        restored.Should().BeEquivalentTo(summary);
        restored.Owner.WordCounts.Should().NotBeNull().And.BeEmpty();
        restored.Owner.EmojiCounts.Should().NotBeNull().And.BeEmpty();
        restored.Owner.MessageLengthHistogram.Should().NotBeNull().And.BeEmpty();
        restored.Owner.Languages.Should().NotBeNull().And.BeEmpty();
        restored.Owner.MessagesPerDay.Should().NotBeNull().And.BeEmpty();
        restored.OwnerDays.Should().NotBeNull().And.BeEmpty();
        restored.Owner.HourCounts.Should().HaveCount(24);
        restored.Owner.WeekdayCounts.Should().HaveCount(7);
        restored.Owner.HourWeekdayCounts.Should().HaveCount(168);
    }

    [Fact]
    public async Task Get_WithMissingEntry_ReturnsNull()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalSummaryStore(() => cache);

        // Act
        var restored = await store.Get(DialogKind.Private, "absent", TestContext.Current.CancellationToken);

        // Assert
        restored.Should().BeNull();
    }

    [Fact]
    public async Task Upsert_WithSameRawIdInBothKinds_KeepsIndependentEntries()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalSummaryStore(() => cache);
        var privateSummary = PrivateSummary.Value with { DialogId = "777" };
        var groupSummary = GroupSummary.Value with { DialogId = "777" };

        await store.Upsert(privateSummary, SummarizedAtUtc, cancellationToken);
        await store.Upsert(groupSummary, SummarizedAtUtc, cancellationToken);

        // Act
        using var _ = new AssertionScope();

        // Assert
        (await store.Get(DialogKind.Private, "777", cancellationToken))!.Summary.Name.Should().Be("Private subject");
        (await store.Get(DialogKind.Group, "777", cancellationToken))!.Summary.Name.Should().Be("Group subject");

        (await cache.Delete("777", CacheConstants.DialogSummariesStoreName, cancellationToken)).Should().BeTrue();
        (await store.Get(DialogKind.Private, "777", cancellationToken)).Should().BeNull();
        (await store.Get(DialogKind.Group, "777", cancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task Remove_DropsOnlyTheNamedKindsEntry_AndSaysWhetherThereWasOne()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(PrivateSummary.Value with { DialogId = "777" }, SummarizedAtUtc, cancellationToken);
        await store.Upsert(GroupSummary.Value with { DialogId = "777" }, SummarizedAtUtc, cancellationToken);

        // Act
        var removed = await store.Remove(DialogKind.Private, "777", cancellationToken);
        var removedAgain = await store.Remove(DialogKind.Private, "777", cancellationToken);

        // Assert
        using var _ = new AssertionScope();
        removed.Should().BeTrue();
        removedAgain.Should().BeFalse();
        (await store.Get(DialogKind.Private, "777", cancellationToken)).Should().BeNull();
        (await store.GetAll(DialogKind.Private, cancellationToken)).Should().BeEmpty();
        (await store.Get(DialogKind.Group, "777", cancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task EmptyMarks_RoundTripByKind_ApartFromTheSummaries_AndAreForgottenOneByOne()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalSummaryStore(() => cache);
        var privateMark = new EmptyChatMark(DialogKind.Private, "777", "3", new DateTime(2025, 3, 3, 10, 0, 0), "stamp-1", "Europe/Kyiv");
        var groupMark = new EmptyChatMark(DialogKind.Group, "777", null, null, null, null);

        // Act
        await store.MarkEmpty(privateMark, cancellationToken);
        await store.MarkEmpty(groupMark, cancellationToken);
        var forgotten = await store.ForgetEmpty(DialogKind.Group, "777", cancellationToken);
        var forgottenAgain = await store.ForgetEmpty(DialogKind.Group, "777", cancellationToken);

        // Assert
        using var _ = new AssertionScope();
        (await store.GetEmptyMark(DialogKind.Private, "777", cancellationToken)).Should().Be(privateMark);
        (await store.GetEmptyMarks(DialogKind.Private, cancellationToken)).Should().Equal(privateMark);
        (await store.GetEmptyMark(DialogKind.Group, "777", cancellationToken)).Should().BeNull();
        (await store.GetEmptyMarks(DialogKind.Group, cancellationToken)).Should().BeEmpty();
        (await store.GetAll(DialogKind.Private, cancellationToken)).Should().BeEmpty("the merge reads every summary, and a mark is none");
        forgotten.Should().BeTrue();
        forgottenAgain.Should().BeFalse();
    }

    [Fact]
    public async Task GetAll_ReturnsOnlyRequestedKindOrderedByDialogId()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(PrivateSummary.Value with { DialogId = "b" }, SummarizedAtUtc, cancellationToken);
        await store.Upsert(PrivateSummary.Value with { DialogId = "a" }, SummarizedAtUtc, cancellationToken);
        await store.Upsert(GroupSummary.Value, SummarizedAtUtc, cancellationToken);

        var privateSummaries = await store.GetAll(DialogKind.Private, cancellationToken);
        var groupSummaries = await store.GetAll(DialogKind.Group, cancellationToken);

        // Act
        using var _ = new AssertionScope();

        // Assert
        privateSummaries.Select(stored => stored.Summary.DialogId).Should().Equal("a", "b");
        groupSummaries.Select(stored => stored.Summary.DialogId).Should().Equal("group-10");
    }
}
