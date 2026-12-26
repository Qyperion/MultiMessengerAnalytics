using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Forwards;

public class ForwardStatisticsTests
{
    private static readonly List<User> Users =
    [
        new() { Id = "u1", FirstName = "Owner" },
        new() { Id = "src", FirstName = "Source", LastName = "Member" },
    ];

    private static readonly DateTime AnchorDate = new(2024, 6, 30, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EmptyCorpus_ProducesEmptyModuleWithoutNulls()
    {
        // Arrange & Act
        var stats = new ForwardStatistics([Plain("1")], Users);

        // Assert
        stats.HasForwards.Should().BeFalse();
        stats.TotalForwardedCount.Should().Be(0);
        stats.WithSourceInfoCount.Should().Be(0);
        stats.TopSources.Should().BeEmpty();
        stats.Age.Should().BeNull();
        stats.ContentMix.Should().BeEmpty();
    }

    [Fact]
    public void TopSources_RankedByCountDescending()
    {
        // Arrange
        var messages = new[]
        {
            Forwarded("1", sourceName: "Channel A"),
            Forwarded("2", sourceName: "Channel A"),
            Forwarded("3", sourceName: "Channel A"),
            Forwarded("4", sourceName: "Channel B"),
            Forwarded("5", sourceName: "Channel B"),
            Forwarded("6", sourceName: "Channel C"),
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        stats.TotalForwardedCount.Should().Be(6);
        stats.WithSourceInfoCount.Should().Be(6);
        stats.TopSources.Select(s => (s.Name, s.Count))
            .Should().ContainInOrder(("Channel A", 3), ("Channel B", 2), ("Channel C", 1));
    }

    [Fact]
    public void ParticipantSource_IsLinkedToMember()
    {
        // Arrange
        var messages = new[] { Forwarded("1", sourceUserId: "src", sourceName: "ignored-when-participant") };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        var source = stats.TopSources.Should().ContainSingle().Subject;
        source.SourceUserId.Should().Be("src");
        source.IsHidden.Should().BeFalse();
        source.Name.Should().Be(Users.Single(u => u.Id == "src").FullName);
    }

    [Fact]
    public void NonParticipantSourceWithAnAccount_IsKeyedByIt()
    {
        // Arrange — two people outside the chat with the same name, and one of them twice.
        var messages = new[]
        {
            Forwarded("1", sourceUserId: "ext-1", sourceName: "Alice"),
            Forwarded("2", sourceUserId: "ext-1", sourceName: "Alice"),
            Forwarded("3", sourceUserId: "ext-2", sourceName: "Alice"),
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        stats.TopSources.Select(s => (s.Name, s.Count, s.SourceUserId))
            .Should().Equal(("Alice", 2, "ext-1"), ("Alice", 1, "ext-2"));
    }

    [Fact]
    public void UnnamedOrigins_FoldIntoHiddenBucket()
    {
        // Arrange
        var messages = new[]
        {
            Forwarded("1"),                                  // no id, no name
            Forwarded("2"),                                  // no id, no name
            Forwarded("3", sourceUserId: "external-42"),     // external id, no name → still hidden
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        var hidden = stats.TopSources.Should().ContainSingle().Subject;
        hidden.IsHidden.Should().BeTrue();
        hidden.Count.Should().Be(3);
        hidden.SourceUserId.Should().BeEmpty();
    }

    [Fact]
    public void AgeDistribution_BucketsAndMedian()
    {
        // Arrange
        var messages = new[]
        {
            Forwarded("1", originalDate: AnchorDate.AddHours(-6)),  // 0.25d  → same day
            Forwarded("2", originalDate: AnchorDate.AddDays(-3)),   // 3d     → week
            Forwarded("3", originalDate: AnchorDate.AddDays(-20)),  // 20d    → month
            Forwarded("4", originalDate: AnchorDate.AddDays(-181)), // 181d   → older
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        Count(stats, ForwardAgeCategory.SameDay).Should().Be(1);
        Count(stats, ForwardAgeCategory.Week).Should().Be(1);
        Count(stats, ForwardAgeCategory.Month).Should().Be(1);
        Count(stats, ForwardAgeCategory.Older).Should().Be(1);
        stats.Age!.MedianDays.Should().BeApproximately(11.5, 1e-6);
    }

    [Fact]
    public void NegativeDelta_IsClampedToSameDayAndCountedAsSkew()
    {
        // Arrange
        var messages = new[]
        {
            Forwarded("1", originalDate: AnchorDate.AddDays(1)),   // original after message → skew
            Forwarded("2", originalDate: AnchorDate.AddHours(-2)), // 2h → same day
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        stats.Age!.ClockSkewCount.Should().Be(1);
        Count(stats, ForwardAgeCategory.SameDay).Should().Be(2);
        stats.Age.MedianDays.Should().BeApproximately(0.0417, 1e-3); // median of {0, 2h}
    }

    [Fact]
    public void ForwardWithoutOriginalDate_CountsAsSourceButNotAge()
    {
        // Arrange & Act
        var messages = new[] { Forwarded("1", sourceName: "Channel A") }; // OriginalDate stays default

        var stats = new ForwardStatistics(messages, Users);

        // Assert
        stats.WithSourceInfoCount.Should().Be(1);
        stats.TopSources.Should().ContainSingle();
        stats.Age.Should().BeNull();
    }

    [Fact]
    public void ASourceWithoutOriginalDates_HasNoAges_EvenIfAMessageCarriesADate()
    {
        // Arrange
        var messages = new[] { Forwarded("1", sourceName: "Channel A", originalDate: AnchorDate.AddDays(-2)) };

        // Act
        var stats = new ForwardStatistics(messages, Users, knowsOriginalDates: false);

        // Assert
        stats.TopSources.Should().ContainSingle();
        stats.Age.Should().BeNull();
    }

    [Fact]
    public void ForwardsWithoutForwardInfo_CountTowardTotalsAndContentButNotSourceOrAge()
    {
        // Arrange
        var messages = new[]
        {
            ForwardedWithoutInfo("1", MediaType.Photo),
            ForwardedWithoutInfo("2"),
            Forwarded("3", sourceName: "Channel A", originalDate: AnchorDate.AddDays(-2)),
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        stats.TotalForwardedCount.Should().Be(3);
        stats.WithSourceInfoCount.Should().Be(1);

        // Sources / age come only from the message carrying ForwardInfo.
        stats.TopSources.Should().ContainSingle().Which.Name.Should().Be("Channel A");
        stats.Age!.Buckets.Sum(b => b.Count).Should().Be(1);

        // Content mix covers every forwarded message, those without ForwardInfo included.
        stats.ContentMix.Sum(slice => slice.Count).Should().Be(3);
    }

    [Fact]
    public void SharedPosts_RankTheirPublishers_AndSayNothingOfAge()
    {
        // Arrange
        Message Shared(string id, MediaType type, string publisher) => new()
        {
            MessageId = id,
            FromId = "u1",
            Date = new DateTime(2025, 3, 1),
            IsForwarded = true,
            ForwardInfo = new ForwardInfo { SourceName = publisher },
            Media = new() { Type = type },
        };
        Message[] messages =
        [
            Shared("1", MediaType.SharedReel, "poster.one"),
            Shared("2", MediaType.SharedReel, "poster.one"),
            Shared("3", MediaType.SharedPost, "poster.two"),
        ];

        // Act
        var statistics = new ForwardStatistics(messages, [new User { Id = "u1", FirstName = "Ann" }]);

        // Assert
        statistics.TotalForwardedCount.Should().Be(3);
        statistics.TopSources.Select(source => (source.Name, source.Count)).Should().Equal(("poster.one", 2), ("poster.two", 1));
        statistics.ContentMix.Should().Equal(new ForwardContentSlice(MediaType.SharedReel, 2), new ForwardContentSlice(MediaType.SharedPost, 1));
        statistics.Age.Should().BeNull();
    }

    [Fact]
    public void ContentMix_GroupsByMediaTypeWithTextFallingUnderNone()
    {
        // Arrange
        var messages = new[]
        {
            Forwarded("1", media: MediaType.Photo),
            Forwarded("2", media: MediaType.Photo),
            Forwarded("3", media: MediaType.None),
        };

        // Act
        var stats = new ForwardStatistics(messages, Users);

        // Assert
        stats.ContentMix.Select(slice => (slice.Type, slice.Count))
            .Should().ContainInOrder((MediaType.Photo, 2), (MediaType.None, 1));
    }

    private static int Count(ForwardStatistics stats, ForwardAgeCategory category) =>
        stats.Age!.Buckets.Single(bucket => bucket.Category == category).Count;

    private static Message Forwarded(
        string id, string sourceUserId = "", string sourceName = "", DateTime? originalDate = null,
        MediaType media = MediaType.None) => new()
        {
            MessageId = id,
            FromId = "u1",
            Date = AnchorDate,
            Text = "forwarded",
            IsForwarded = true,
            Media = new() { Type = media },
            ForwardInfo = new ForwardInfo
            {
                SourceUserId = sourceUserId,
                SourceName = sourceName,
                OriginalDate = originalDate ?? default,
            },
        };

    private static Message ForwardedWithoutInfo(string id, MediaType media = MediaType.None) => new()
    {
        MessageId = id,
        FromId = "u1",
        Date = AnchorDate,
        Text = "forwarded",
        IsForwarded = true,
        Media = new() { Type = media },
    };

    private static Message Plain(string id) =>
        TestMessages.Text(id, "u1", AnchorDate);
}
