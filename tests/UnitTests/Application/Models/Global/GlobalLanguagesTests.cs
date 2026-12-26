using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalLanguagesTests
{
    private static ChatSummarySide Side(int textMessages, params (string Language, double Fraction)[] languages) => new()
    {
        TextMessagesCount = textMessages,
        Languages = [.. languages.Select(language => new DetectedLang(language.Language, language.Fraction))],
    };

    [Fact]
    public void Listed_CountsEveryChatWithItsTextMessages_ThoseInLanguagesItsSummaryLeavesOutToo()
    {
        // Arrange — uk = 0.5 * 100 + 0.9 * 300 = 320, ru = 50, en = 0.05 * 300 = 15 of 400; 15 more are in other languages.
        var sides = new[] { Side(100, ("uk", 0.5), ("ru", 0.5)), Side(300, ("uk", 0.9), ("en", 0.05)) };

        // Act
        var languages = GlobalLanguages.Listed(sides);

        // Assert
        using var _ = new AssertionScope();
        languages.Select(slice => slice.Language).Should().Equal("uk", "ru", "en");
        languages.Select(slice => slice.Share).Should().Equal([80, 12.5, 3.75], (actual, expected) => Math.Abs(actual - expected) < 1e-9);
    }

    [Fact]
    public void Listed_LeavesOutALanguageOfAFewMessages()
    {
        // Arrange — "co" is 1.5 % of 300 text messages: four and a half messages' worth.
        var sides = new[] { Side(300, ("ru", 0.885), ("uk", 0.1), ("co", 0.015)) };

        // Act
        var languages = GlobalLanguages.Listed(sides);

        // Assert
        using var _ = new AssertionScope();
        languages.Select(slice => slice.Language).Should().Equal("ru", "uk");
        languages[1].Share.Should().BeApproximately(10, 1e-9);
    }

    [Fact]
    public void Split_FoldsTheLanguagesItDoesNotName_IntoOtherUndetermined()
    {
        // Arrange — "co" is too few messages to name; "en" is named but past the slices asked for.
        var sides = new[] { Side(1000, ("ru", 0.6), ("uk", 0.3), ("en", 0.09), ("co", 0.004)) };

        // Act
        var split = GlobalLanguages.Split(sides, named: 2);

        // Assert
        using var _ = new AssertionScope();
        split.Select(slice => slice.Language).Should().Equal("ru", "uk", DetectedLanguageRows.OtherName);
        split.Select(slice => slice.Share).Should().Equal([60, 30, 10], (actual, expected) => Math.Abs(actual - expected) < 1e-9);
    }

    [Fact]
    public void Split_HasNoOtherSlice_WhenTheNamedLanguagesCoverTheDetectedText()
    {
        // Arrange
        var sides = new[] { Side(200, ("ru", 0.7), ("uk", 0.3)) };

        // Act
        var split = GlobalLanguages.Split(sides, named: 12);

        // Assert
        split.Select(slice => slice.Language).Should().Equal("ru", "uk");
    }

    [Fact]
    public void Listed_BreaksTiesByName_AndSkipsSidesWithoutText()
    {
        // Arrange
        var sides = new[] { Side(100, ("uk", 0.5), ("en", 0.5)), Side(0, ("ru", 1)) };

        // Act
        var languages = GlobalLanguages.Listed(sides);

        // Assert
        languages.Select(slice => slice.Language).Should().Equal("en", "uk");
    }

    [Fact]
    public void ASideWithoutADetectedLanguage_IsOutOfTheWhole()
    {
        // Arrange
        var sides = new[] { Side(0), Side(20) };

        // Act & Assert
        using var _ = new AssertionScope();
        GlobalLanguages.Listed(sides).Should().BeEmpty();
        GlobalLanguages.Split(sides, named: 12).Should().BeEmpty();
        GlobalLanguages.Listed([.. sides, Side(80, ("uk", 1))]).Should().ContainSingle().Which.Share.Should().Be(100);
    }
}
