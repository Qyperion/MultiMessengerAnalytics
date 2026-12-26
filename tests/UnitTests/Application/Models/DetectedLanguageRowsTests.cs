using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class DetectedLanguageRowsTests
{
    private static DetectedLanguageColumn Column(int textMessages, params (string Language, double Fraction)[] languages) =>
        new([.. languages.Select(language => new DetectedLang(language.Language, language.Fraction))], textMessages);

    [Fact]
    public void Of_ALanguageOfAFewMessages_GoesToOther_AndTheColumnStillAddsUpToTheWhole()
    {
        // Arrange — French and Nyanja are two messages' worth each of 200.
        var column = Column(200, ("English", 0.98), ("French", 0.01), ("Nyanja", 0.01));

        // Act
        var rows = DetectedLanguageRows.Of([column]);

        // Assert
        using var _ = new AssertionScope();
        rows.Shown.Should().Equal("English");
        rows.HasOther.Should().BeTrue();
        rows.OtherFraction(column.Languages).Should().BeApproximately(0.02, 1e-9);
        (0.98 + rows.OtherFraction(column.Languages)).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void Of_ALanguageUnderOnePercent_GoesToOther_HoweverManyMessagesItIs()
    {
        // Arrange — Bulgarian is fifteen messages' worth, but of 22 000.
        var column = Column(22_000, ("Russian", 0.78), ("Ukrainian", 0.2193), ("Bulgarian", 0.0007));

        // Act
        var rows = DetectedLanguageRows.Of([column]);

        // Assert
        using var _ = new AssertionScope();
        rows.Shown.Should().Equal("Russian", "Ukrainian");
        rows.OtherFraction(column.Languages).Should().BeApproximately(0.0007, 1e-9);
    }

    [Fact]
    public void Of_AChatTooShortToTell_HasOnlyTheOtherRow()
    {
        // Arrange — the Ukrainian of fifteen short messages is nine messages' worth.
        var column = Column(15, ("Ukrainian", 0.59), ("French", 0.29), ("German", 0.12));

        // Act
        var rows = DetectedLanguageRows.Of([column]);

        // Assert
        using var _ = new AssertionScope();
        rows.Shown.Should().BeEmpty();
        rows.OtherFraction(column.Languages).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void Of_ALanguageListedInOneColumn_KeepsItsRow_AndLeavesOtherOnlyToTheColumnsWithALeftOutLanguage()
    {
        // Arrange
        var bot = Column(251, ("English", 0.95), ("French", 0.05));
        var owner = Column(182, ("English", 1.0));

        // Act
        var rows = DetectedLanguageRows.Of([bot, owner]);

        // Assert
        using var _ = new AssertionScope();
        rows.Shown.Should().Equal("English", "French");
        rows.HasOther.Should().BeFalse();
        rows.OtherFraction(owner.Languages).Should().BeNull();
    }

    [Fact]
    public void Of_ALanguageAtBothFloors_KeepsItsRow()
    {
        // Act
        var rows = DetectedLanguageRows.Of([Column(1_000, ("Ukrainian", 0.99), ("English", 0.01))]);

        // Assert
        rows.Shown.Should().Equal("Ukrainian", "English");
    }

    [Fact]
    public void Of_KeepsTheOrderOfFirstAppearance()
    {
        // Act
        var rows = DetectedLanguageRows.Of([Column(100, ("Russian", 0.6), ("Ukrainian", 0.4)), Column(100, ("Ukrainian", 0.7), ("Russian", 0.3))]);

        // Assert
        rows.Shown.Should().Equal("Russian", "Ukrainian");
    }
}
