using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class StyleSimilarityTests
{
    // Raw dimension values of two real private chats (November 2026), in fingerprint order, from the sample the spreads
    // were measured on; the expected scores were computed independently from the same formula.
    private static readonly double?[] CloseChatOwner = [118.90, 47.56, 3.15, 0.964, 0.6245, 0.159, 0.515, 0.0643];
    private static readonly double?[] CloseChatPeer = [48.57, 28.71, 4.74, 0.766, 0.6092, 0.0840, 0.709, 0.0940];
    private static readonly double?[] DistantChatOwner = [62.04, 36.13, 3.85, 1.15, 0.6553, 0, 0, 0];
    private static readonly double?[] DistantChatPeer = [39.08, 24.34, 7.13, 0.577, 0.6376, 1.39, 12.50, 0];

    private static readonly double?[] Ones = [1, 1, 1, 1, 1, 1, 1, 1];

    [Fact]
    public void IdenticalFingerprints_ScoreOne_WithEveryDimensionClose()
    {
        // Arrange
        var fingerprint = FingerprintWith(CloseChatOwner);

        // Act
        var similarity = StyleSimilarity.Between(fingerprint, FingerprintWith(CloseChatOwner))!;

        // Assert
        similarity.Score.Should().Be(1.0);
        similarity.CloseDimensionsCount.Should().Be(8);
        similarity.DimensionScores.Should().OnlyContain(dimension => dimension.Score == 1.0 && dimension.IsClose);
    }

    [Theory]
    [InlineData(0.5, 0.75)]
    [InlineData(1.5, 0.25)]
    [InlineData(2.0, 0.0)]
    [InlineData(3.0, 0.0)]
    public void DimensionScore_FallsLinearlyToZeroAtTwoTypicalSpreads(double spreadsApart, double expectedScore)
    {
        // Arrange
        var baseline = FingerprintWith(Ones);
        var first = baseline.Dimensions[0];
        double shifted = Math.Exp(Math.Log(1 + first.LogOffset) + spreadsApart * first.TypicalLogSpread) - first.LogOffset;
        var other = FingerprintWith([shifted, .. Ones[1..]]);

        // Act
        var similarity = StyleSimilarity.Between(baseline, other)!;

        // Assert
        similarity.DimensionScores[0].Score.Should().BeApproximately(expectedScore, 1e-9);
        similarity.DimensionScores.Skip(1).Should().OnlyContain(dimension => dimension.Score == 1.0);
        similarity.Score.Should().BeApproximately((expectedScore + 7) / 8, 1e-9);
    }

    [Fact]
    public void BothSidesAtZero_ScoreOne()
    {
        // Arrange
        double?[] zeros = [0, 0, 0, 0, 0, 0, 0, 0];

        // Act
        var similarity = StyleSimilarity.Between(FingerprintWith(zeros), FingerprintWith(zeros))!;

        // Assert
        similarity.Score.Should().Be(1.0);
    }

    [Fact]
    public void Similarity_IsSymmetric()
    {
        // Arrange
        var owner = FingerprintWith(DistantChatOwner);
        var peer = FingerprintWith(DistantChatPeer);

        // Act
        var forward = StyleSimilarity.Between(owner, peer)!;
        var backward = StyleSimilarity.Between(peer, owner)!;

        // Assert
        backward.Score.Should().Be(forward.Score);
        backward.DimensionScores.Select(dimension => dimension.Score)
            .Should().Equal(forward.DimensionScores.Select(dimension => dimension.Score));
    }

    [Fact]
    public void MeasuredCloseChat_MatchesTheReferenceScore()
    {
        // Act
        var similarity = StyleSimilarity.Between(FingerprintWith(CloseChatOwner), FingerprintWith(CloseChatPeer))!;

        // Assert
        similarity.Score.Should().BeApproximately(0.774, 0.001);
        similarity.CloseDimensionsCount.Should().Be(5);
        similarity.DimensionScores.OrderBy(dimension => dimension.Score).Take(2).Select(dimension => dimension.Dimension)
            .Should().Equal(StyleDimension.MeanSentenceLength, StyleDimension.MeanMessageLength);
    }

    [Fact]
    public void MeasuredDistantChat_MatchesTheReferenceScore()
    {
        // Act
        var similarity = StyleSimilarity.Between(FingerprintWith(DistantChatOwner), FingerprintWith(DistantChatPeer))!;

        // Assert
        similarity.Score.Should().BeApproximately(0.541, 0.001);
        similarity.CloseDimensionsCount.Should().Be(3);
    }

    [Fact]
    public void ADimensionEitherSideHasNoValueFor_IsLeftOut_OfTheScoreAndTheCloseCount()
    {
        // Arrange
        double?[] peerWithoutRichness = [.. CloseChatPeer[..4], null, .. CloseChatPeer[5..]];

        // Act
        var forward = StyleSimilarity.Between(FingerprintWith(CloseChatOwner), FingerprintWith(peerWithoutRichness))!;
        var backward = StyleSimilarity.Between(FingerprintWith(peerWithoutRichness), FingerprintWith(CloseChatOwner))!;

        // Assert
        forward.DimensionScores.Should().HaveCount(7)
            .And.NotContain(dimension => dimension.Dimension == StyleDimension.VocabularyRichness);
        forward.Score.Should().BeApproximately(0.757, 0.001);
        forward.CloseDimensionsCount.Should().Be(4);
        backward.Score.Should().Be(forward.Score);
    }

    [Fact]
    public void FingerprintsWithNoDimensionBothSidesHave_HaveNoSimilarity()
    {
        // Arrange
        double?[] nothing = [null, null, null, null, null, null, null, null];

        // Act & Assert
        StyleSimilarity.Between(FingerprintWith(nothing), FingerprintWith(CloseChatPeer)).Should().BeNull();
    }

    [Fact]
    public void DimensionScores_CarryLabelsAndBothRawValues()
    {
        // Act
        var similarity = StyleSimilarity.Between(FingerprintWith(CloseChatOwner), FingerprintWith(CloseChatPeer))!;

        // Assert
        var first = similarity.DimensionScores[0];
        first.Dimension.Should().Be(StyleDimension.MeanMessageLength);
        first.DisplayLabel.Should().Be("Average message length");
        first.RawValueA.Should().Be(CloseChatOwner[0]);
        first.RawValueB.Should().Be(CloseChatPeer[0]);
    }

    [Fact]
    public void DifferentDimensionCounts_HaveNoSimilarity()
    {
        // Arrange
        var full = FingerprintWith(CloseChatOwner);
        var truncated = FingerprintWith(CloseChatPeer[..4]);

        // Act & Assert
        StyleSimilarity.Between(full, truncated).Should().BeNull();
        StyleSimilarity.Between(truncated, full).Should().BeNull();
    }

    [Fact]
    public void FingerprintsWithoutDimensions_HaveNoSimilarity()
    {
        // Arrange
        var empty = FingerprintWith([]);

        // Act & Assert
        StyleSimilarity.Between(empty, FingerprintWith([])).Should().BeNull();
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public void Participants_AreComparedOnlyWithAHundredTextMessagesEach(int peerTextMessages, bool expectSimilarity)
    {
        // Arrange
        var (messages, users) = TextConversation.Build(150, peerTextMessages);
        var analysis = Analyses.PrivateChat("private", "Private", messages, users);
        var owner = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u1");
        var peer = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u2");

        // Act
        var forward = StyleSimilarity.Between(owner, peer);
        var backward = StyleSimilarity.Between(peer, owner);

        // Assert
        peer.CountStatistics.TextMessagesCount.Should().Be(peerTextMessages);
        (forward is not null).Should().Be(expectSimilarity);
        (backward is not null).Should().Be(expectSimilarity);
    }

    [Fact]
    public void APeerWhoNeverWritesASentence_IsComparedWithoutSentenceLength()
    {
        // Arrange — the peer answers "ok" a hundred times: text, but no sentence.
        var start = new DateTime(2024, 1, 1, 9, 0, 0);
        var messages = Enumerable.Range(0, StatisticsConstants.Stylometry.MinTextMessagesPerSide)
            .SelectMany(round => new[]
            {
                TestMessages.Text($"a{round}", "u1", start.AddMinutes(4 * round), "Sure, see you at the station at noon."),
                TestMessages.Text($"b{round}", "u2", start.AddMinutes(4 * round + 1), "ok"),
            })
            .ToList();
        var analysis = Analyses.PrivateChat("private", "Private", messages, TestUsers.AliceAndBob());
        var owner = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u1");
        var peer = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u2");

        // Act
        var similarity = StyleSimilarity.Between(owner, peer)!;

        // Assert
        similarity.DimensionScores.Select(score => score.Dimension).Should().NotContain(StyleDimension.MeanSentenceLength)
            .And.Contain(StyleDimension.Uppercase);
    }

    [Fact]
    public void CorruptedRawValues_ScoreAsZeroInsteadOfNaN()
    {
        // Arrange
        var corrupted = FingerprintWith([double.NaN, -5, double.PositiveInfinity, 0, 0, 0, 0, 0]);
        var zeros = FingerprintWith([0, 0, 0, 0, 0, 0, 0, 0]);

        // Act
        var similarity = StyleSimilarity.Between(corrupted, zeros)!;

        // Assert
        similarity.Score.Should().Be(1.0);
        similarity.DimensionScores.Should().OnlyContain(dimension => double.IsFinite(dimension.Score));
    }

    private static StylometricFingerprint FingerprintWith(double?[] rawValues) => StyleFingerprints.With(rawValues);
}
