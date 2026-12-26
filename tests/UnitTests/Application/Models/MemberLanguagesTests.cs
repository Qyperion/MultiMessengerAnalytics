using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MemberLanguagesTests
{
    private const double Precision = 1e-9;

    private static IReadOnlyList<DetectedLang> Languages(params (string Language, double Fraction)[] languages) =>
        [.. languages.Select(language => new DetectedLang(language.Language, language.Fraction))];

    [Fact]
    public void WeightedByText_WeighsEachMembersSharesByTheirTextMessages()
    {
        // Arrange — the first member wrote three times the text of the second.
        var members = new[]
        {
            (Languages(("Russian", 0.8), ("Ukrainian", 0.2)), 300),
            (Languages(("Russian", 0.4), ("Ukrainian", 0.6)), 100),
        };

        // Act
        var all = MemberLanguages.WeightedByText(members);

        // Assert
        using var _ = new AssertionScope();
        all.Select(language => language.Language).Should().Equal("Russian", "Ukrainian");
        all[0].Fraction.Should().BeApproximately(0.7, Precision);
        all[1].Fraction.Should().BeApproximately(0.3, Precision);
    }

    [Fact]
    public void WeightedByText_KeepsALanguageOnlyOneMemberHas_AndTheUnknownShareOfBoth()
    {
        // Arrange
        var members = new[]
        {
            (Languages(("English", 0.9835), ("Unknown", 0.0165)), 100),
            (Languages(("English", 0.9555), ("French", 0.0331), ("Unknown", 0.0114)), 300),
        };

        // Act
        var all = MemberLanguages.WeightedByText(members);

        // Assert
        using var _ = new AssertionScope();
        all.Select(language => language.Language).Should().Equal("English", "French", "Unknown");
        all.Single(language => language.Language == "French").Fraction.Should().BeApproximately(0.0331 * 300 / 400, Precision);
        all.Single(language => language.Language == "Unknown").Fraction.Should().BeApproximately((0.0165 * 100 + 0.0114 * 300) / 400, Precision);
        all.Sum(language => language.Fraction).Should().BeApproximately(1, Precision);
    }

    [Fact]
    public void WeightedByText_LeavesOutAMemberWithoutDetectedText_SoTheSharesStillAddUpToOne()
    {
        // Arrange
        var members = new[]
        {
            (Languages(("Ukrainian", 0.75), ("English", 0.25)), 40),
            (Languages(), 500),
        };

        // Act
        var all = MemberLanguages.WeightedByText(members);

        // Assert
        all.Should().Equal(new DetectedLang("Ukrainian", 0.75), new DetectedLang("English", 0.25));
    }

    [Fact]
    public void WeightedByText_OfOneMember_IsThatMembersOwnShares()
    {
        // Arrange
        var own = Languages(("Ukrainian", 0.6), ("English", 0.4));

        // Act
        var all = MemberLanguages.WeightedByText([(own, 12)]);

        // Assert
        all.Select(language => language.Language).Should().Equal("Ukrainian", "English");
        all.Select(language => language.Fraction).Should().Equal(
            own.Select(language => language.Fraction), (actual, expected) => Math.Abs(actual - expected) < Precision);
    }

    [Fact]
    public void WeightedByText_WithNothingDetected_IsEmpty() =>
        MemberLanguages.WeightedByText([(Languages(), 10), (Languages(("English", 1)), 0)]).Should().BeEmpty();
}
