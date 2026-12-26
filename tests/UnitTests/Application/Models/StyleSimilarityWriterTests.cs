using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class StyleSimilarityWriterTests
{
    [Theory]
    [InlineData(1.0, "very similar")]
    [InlineData(0.75, "very similar")]
    [InlineData(0.7499, "similar")]
    [InlineData(0.625, "similar")]
    [InlineData(0.6249, "noticeably different")]
    [InlineData(0.50, "noticeably different")]
    [InlineData(0.4999, "very different")]
    [InlineData(0.0, "very different")]
    public void Verdict_ChangesAtEachThreshold(double score, string expected) =>
        StyleSimilarityWriter.VerdictOf(score).Should().Be(expected);

    [Theory]
    [InlineData(0.5, "very similar", "similar")]
    [InlineData(0.75, "similar", "noticeably different")]
    [InlineData(1.0, "noticeably different", "very different")]
    public void Verdict_ChangesAtHalfThreeQuartersAndOneTypicalSpreadOfGapOnEveryDimension(
        double spreads, string justWithin, string justPast)
    {
        // Arrange
        var baseline = StyleFingerprints.With([1, 1, 1, 1, 1, 1, 1, 1]);

        // Act
        var within = StyleSimilarity.Between(baseline, StyleFingerprints.ShiftedBy(baseline, spreads - 1e-6))!;
        var past = StyleSimilarity.Between(baseline, StyleFingerprints.ShiftedBy(baseline, spreads + 1e-6))!;

        // Assert
        StyleSimilarityWriter.VerdictOf(within.Score).Should().Be(justWithin);
        StyleSimilarityWriter.VerdictOf(past.Score).Should().Be(justPast);
    }

    [Fact]
    public void VerdictHint_NamesEveryThresholdAsVerdictOfComparesIt()
    {
        // Arrange
        using var culture = CultureScope.Invariant();

        // Act
        var hint = StyleSimilarityWriter.VerdictHint;

        // Assert
        hint.Should().Be(
            "From 75% very similar, from 62.5% similar, from 50% noticeably different, below that very different.");
    }

    [Fact]
    public void VerdictHint_WritesTheDecimalInTheRegionalFormat()
    {
        // Arrange
        using var culture = CultureScope.Use("uk-UA");

        // Act
        var hint = StyleSimilarityWriter.VerdictHint;

        // Assert
        hint.Should().Contain("from 62,5% similar");
    }

    [Fact]
    public void MethodDetails_NamesTheDimensionCountAndTheClosenessThreshold()
    {
        // Act
        var details = StyleSimilarityWriter.MethodDetails(8);

        // Assert
        details.Should().EndWith("similarity averages the 8 scores, leaving out a dimension either side lacks, and from 75% " +
                                 "a dimension counts as close.");
    }

    [Fact]
    public void Insight_LeadsWithTheVerdictScoreAndCloseDimensionsOfThePair()
    {
        // Arrange
        var pair = PairOf(MembersOf(150, 140));
        var similarity = pair.Similarity;

        // Act
        var insight = StyleSimilarityWriter.Insight(pair);

        // Assert
        insight.Should().StartWith(
            $"User1 and User2 write in a {StyleSimilarityWriter.VerdictOf(similarity.Score)} style: ");
        insight.Should().Contain($"close on {similarity.CloseDimensionsCount} of {similarity.DimensionScores.Count} dimensions.");
    }

    [Fact]
    public void Insight_NamesOnlyTheDimensionThatIsNotClose_LeavingOutTheNextThatIs()
    {
        // Arrange
        var a = StyleFingerprints.With([1, 1, 1, 1, 1, 1, 1, 1]);
        var b = StyleFingerprints.With(
        [
            StyleFingerprints.ShiftedBy(a, 2).Dimensions[0].RawValue, StyleFingerprints.ShiftedBy(a, 0.3).Dimensions[1].RawValue,
            1, 1, 1, 1, 1, 1,
        ]);

        // Act
        var insight = StyleSimilarityWriter.Insight(RowOf(a, b));

        // Assert
        insight.Should().Contain($"They differ most — compared with how much people usually differ — in {Lowered(a.Dimensions[0].DisplayLabel)} (");
        insight.Should().EndWith(", 0% close).");
        insight.Should().NotContain(Lowered(a.Dimensions[1].DisplayLabel));
    }

    [Fact]
    public void Insight_OfSeveralDimensionsThatAreNotClose_NamesTheTwoFurthest()
    {
        // Arrange
        var a = StyleFingerprints.With([1, 1, 1, 1, 1, 1, 1, 1]);
        var b = StyleFingerprints.With(
        [
            StyleFingerprints.ShiftedBy(a, 1).Dimensions[0].RawValue, StyleFingerprints.ShiftedBy(a, 2).Dimensions[1].RawValue,
            StyleFingerprints.ShiftedBy(a, 1.5).Dimensions[2].RawValue, 1, 1, 1, 1, 1,
        ]);

        // Act
        var insight = StyleSimilarityWriter.Insight(RowOf(a, b));

        // Assert
        insight.Should().Contain($" in {Lowered(a.Dimensions[1].DisplayLabel)} (");
        insight.Should().Contain($" and {Lowered(a.Dimensions[2].DisplayLabel)} (");
        insight.Should().NotContain(Lowered(a.Dimensions[0].DisplayLabel));
    }

    [Fact]
    public void NoPairs_NamesEveryoneBelowTheTextThreshold_WithTheirCount()
    {
        // Arrange
        var members = MembersOf(150, 60, 30);

        // Act
        var text = StyleSimilarityWriter.NoPairs(members, "Member", isGroup: false);

        // Assert
        text.Should().Be("Too few text messages to compare styles: each side needs at least 100 (User2 wrote 60 and User3 wrote 30).");
    }

    [Fact]
    public void NoPairs_OfASingleMember_AsksForTwo()
    {
        // Arrange
        var members = MembersOf(150);

        // Act
        var text = StyleSimilarityWriter.NoPairs(members, "Member", isGroup: false);

        // Assert
        text.Should().Be("Need at least two members to compare styles.");
    }

    private static List<FingerprintMember> MembersOf(params int[] textMessagesPerUser)
    {
        var (messages, users) = TextConversation.Build(textMessagesPerUser);
        var stats = Analyses.PrivateChat("d", "Dialog", messages, users);
        return
        [
            .. stats.UsersStatistics
                .Select(user => user.User is { } person
                    ? new FingerprintMember(person.Id, new FingerprintUser(person.FullName, "#000000"), user)
                    : null)
                .OfType<FingerprintMember>(),
        ];
    }

    private static SimilarityRow RowOf(StylometricFingerprint a, StylometricFingerprint b) => new()
    {
        UserAId = "1",
        UserA = "Ann",
        UserBId = "2",
        UserB = "Bob",
        Similarity = StyleSimilarity.Between(a, b) ?? throw new InvalidOperationException("Both fingerprints have every dimension."),
    };

    private static string Lowered(string label) => char.ToLowerInvariant(label[0]) + label[1..];

    private static SimilarityRow PairOf(List<FingerprintMember> members)
    {
        var similarity = StyleSimilarity.Between(members[0].Statistics, members[1].Statistics)
            ?? throw new InvalidOperationException("Both members wrote enough text to compare.");
        return new SimilarityRow
        {
            UserAId = members[0].Id,
            UserA = members[0].User.Name,
            UserBId = members[1].Id,
            UserB = members[1].User.Name,
            Similarity = similarity,
        };
    }
}
