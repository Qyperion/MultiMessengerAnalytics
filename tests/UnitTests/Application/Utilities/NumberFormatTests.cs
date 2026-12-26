using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class NumberFormatTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Theory]
    [InlineData(0.008, "0.80%")]
    [InlineData(0.013, "1.30%")]
    [InlineData(0.0036, "0.36%")]
    [InlineData(0.0001, "0.01%")]
    [InlineData(0.4125, "41.25%")]
    [InlineData(2.424, "242.40%")]
    [InlineData(-0.4021, "−40.21%")]
    public void Percent_ShowsTwoDecimalsAtEveryMagnitude(double fraction, string expected)
    {
        // Act & Assert
        NumberFormat.Percent(fraction).Should().Be(expected);
    }

    [Fact]
    public void Percent_Zero_ReturnsZeroWithSign()
    {
        // Act & Assert
        NumberFormat.Percent(0).Should().Be("0%");
    }

    [Theory]
    [InlineData(0, "0%")]
    [InlineData(0.804, "80%")]
    [InlineData(0.806, "81%")]
    [InlineData(12.4, "1,240%")]
    public void WholePercent_RoundsAFraction(double fraction, string expected) =>
        NumberFormat.WholePercent(fraction).Should().Be(expected);

    [Theory]
    [InlineData(12.5, "12.50%")]
    [InlineData(15.0, "15.00%")]
    public void PercentValue_TreatsInputAsPercent(double percentValue, string expected)
    {
        // Act & Assert
        NumberFormat.PercentValue(percentValue).Should().Be(expected);
    }

    [Theory]
    [InlineData(0.00077, "<0.01%")]
    [InlineData(0.0099, "<0.01%")]
    [InlineData(-0.00561, "−<0.01%")]
    [InlineData(0.01, "0.01%")]
    [InlineData(17.52, "17.52%")]
    [InlineData(0, "0%")]
    public void PercentValue_FloorsATinyNonzeroPercentage_InsteadOfScientificNotation(double percentValue, string expected)
    {
        // Act & Assert
        NumberFormat.PercentValue(percentValue).Should().Be(expected);
    }

    [Theory]
    [InlineData(0.0000561, "<0.01%")]
    [InlineData(-0.0000561, "−<0.01%")]
    public void Percent_TinyFraction_IsFlooredInsteadOfScientific(double fraction, string expected)
    {
        // Act & Assert
        NumberFormat.Percent(fraction).Should().Be(expected);
    }

    [Theory]
    [InlineData(79.3125, "79.31")]
    [InlineData(2.3, "2.30")]
    [InlineData(0.25, "0.25")]
    [InlineData(0.01, "0.01")]
    [InlineData(0.004, "<0.01")]
    [InlineData(-0.004, "−<0.01")]
    [InlineData(0, "0")]
    public void Average_ShowsTwoDecimals_AndFloorsATinyNonzeroMean(double value, string expected)
    {
        // Act & Assert
        NumberFormat.Average(value).Should().Be(expected);
    }

    [Fact]
    public void Average_NegativeZero_HasNoSign()
    {
        // Act & Assert
        NumberFormat.Average(-0.0).Should().Be("0");
    }

    [Theory]
    [InlineData(10, 4, "2.50×")]
    [InlineData(1, 3, "0.33×")]
    [InlineData(0, 4, "0×")]
    [InlineData(4, 0, "∞×")]
    [InlineData(0, 0, "1.00×")]
    public void Times_StatesHowManyTimesTheNumeratorIsOfTheDenominator(double numerator, double denominator, string expected)
    {
        // Act & Assert
        NumberFormat.Times(numerator, denominator).Should().Be(expected);
    }

    [Theory]
    [InlineData(4, "4×")]
    [InlineData(1.5, "1.5×")]
    public void Factor_ShowsARuleMultiplierWithoutForcedDecimals(double factor, string expected)
    {
        // Act & Assert
        NumberFormat.Factor(factor).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, "1st")]
    [InlineData(2, "2nd")]
    [InlineData(3, "3rd")]
    [InlineData(4, "4th")]
    [InlineData(11, "11th")]
    [InlineData(12, "12th")]
    [InlineData(13, "13th")]
    [InlineData(21, "21st")]
    [InlineData(102, "102nd")]
    [InlineData(111, "111th")]
    public void Ordinal_PicksTheEnglishSuffix(int value, string expected)
    {
        // Act & Assert
        NumberFormat.Ordinal(value).Should().Be(expected);
    }

    [Theory]
    [InlineData(1234L, "1,234")]
    [InlineData(0L, "0")]
    public void Integer_UsesGroupSeparator(long value, string expected)
    {
        // Act & Assert
        NumberFormat.Integer(value).Should().Be(expected);
    }

    [Theory]
    [InlineData(2.49, "2")]
    [InlineData(2.5, "2")]
    [InlineData(2.51, "3")]
    [InlineData(3.5, "4")]
    [InlineData(-2.49, "−2")]
    [InlineData(-2.5, "−2")]
    [InlineData(-2.51, "−3")]
    [InlineData(-3.5, "−4")]
    public void Integer_RoundsDoubleMidpointsToEven(double value, string expected) =>
        NumberFormat.Integer(value).Should().Be(expected);

    [Theory]
    [InlineData(75.0, "75")]
    [InlineData(75.5, "75.5")]
    [InlineData(1234.0, "1,234")]
    [InlineData(0.0, "0")]
    public void Median_ShowsAHalfButNoForcedZeros(double value, string expected)
    {
        // Act & Assert
        NumberFormat.Median(value).Should().Be(expected);
    }

    [Fact]
    public void Decimal2_FormatsWithTwoDecimals()
    {
        // Act & Assert
        NumberFormat.Decimal2(78.6).Should().Be("78.60");
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1000, "1K")]
    [InlineData(1234, "1.2K")]
    [InlineData(2000, "2K")]
    [InlineData(15000, "15K")]
    [InlineData(5_600_000, "5.6M")]
    [InlineData(2_000_000_000, "2B")]
    public void Compact_ScalesLargeCountsWithSuffix(double value, string expected)
    {
        // Act & Assert
        NumberFormat.Compact(value).Should().Be(expected);
    }

    [Fact]
    public void Compact_FollowsCurrentCulture()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        // Act & Assert
        NumberFormat.Compact(1234).Should().Be("1,2K");
    }

    [Theory]
    [InlineData("de-DE", "1.234")]
    public void Integer_FollowsCurrentCulture(string cultureName, string expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);

        // Act & Assert
        NumberFormat.Integer(1234L).Should().Be(expected);
    }

    [Theory]
    [InlineData(1L, "1 reaction")]
    [InlineData(0L, "0 reactions")]
    [InlineData(1234L, "1,234 reactions")]
    public void Quantity_PicksSingularOnlyForOne(long value, string expected)
    {
        // Act & Assert
        NumberFormat.Quantity(value, "reaction").Should().Be(expected);
    }

    [Fact]
    public void Quantity_IrregularNoun_UsesGivenPlural()
    {
        // Act & Assert
        NumberFormat.Quantity(2, "reply", "replies").Should().Be("2 replies");
        NumberFormat.Quantity(1, "reply", "replies").Should().Be("1 reply");
    }

    [Theory]
    [InlineData(0, "zero")]
    [InlineData(5, "five")]
    [InlineData(11, "eleven")]
    [InlineData(12, "12")]
    [InlineData(1500, "1,500")]
    public void InWords_WritesSmallCountsAsWords(int value, string expected) =>
        NumberFormat.InWords(value).Should().Be(expected);

    [Theory]
    [InlineData(3, "Three")]
    [InlineData(5, "Five")]
    [InlineData(12, "12")]
    public void InWordsCapitalized_StartsASentence(int value, string expected) =>
        NumberFormat.InWordsCapitalized(value).Should().Be(expected);

    [Theory]
    [InlineData(1L, "call")]
    [InlineData(0L, "calls")]
    [InlineData(2L, "calls")]
    public void Noun_AgreesWithTheCount_WithoutPrintingIt(long value, string expected)
    {
        // Act & Assert
        NumberFormat.Noun(value, "call").Should().Be(expected);
    }

    [Theory]
    [InlineData(1234L, "+1,234")]
    [InlineData(-8262L, "−8,262")]
    [InlineData(0L, "0")]
    public void SignedInteger_AlwaysShowsTheDirection(long value, string expected)
    {
        // Act & Assert
        NumberFormat.SignedInteger(value).Should().Be(expected);
    }

    [Theory]
    [InlineData(242.38, "+242.38%")]
    [InlineData(-40.21, "−40.21%")]
    [InlineData(-0.004, "−<0.01%")]
    [InlineData(0.0, "0%")]
    public void SignedPercentValue_AlwaysShowsTheDirection(double percentValue, string expected)
    {
        // Act & Assert
        NumberFormat.SignedPercentValue(percentValue).Should().Be(expected);
    }

    [Theory]
    [InlineData(5.554, "+5.55 pp")]
    [InlineData(-0.55, "−0.55 pp")]
    [InlineData(-0.004, "−<0.01 pp")]
    [InlineData(0.0, "0 pp")]
    public void SignedPercentagePoints_AlwaysShowsTheDirection(double points, string expected)
    {
        // Act & Assert
        NumberFormat.SignedPercentagePoints(points).Should().Be(expected);
    }

    [Fact]
    public void SignedInteger_FollowsCurrentCulture()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        // Act & Assert
        NumberFormat.SignedInteger(-14545).Should().Be("−14.545");
    }

    [Fact]
    public void Decimal2_FollowsCurrentCulture()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        // Act & Assert
        NumberFormat.Decimal2(78.6).Should().Be("78,60");
    }

    [Theory]
    [InlineData(2.54, "2.5")]
    [InlineData(3.0, "3")]
    [InlineData(1234.56, "1,234.6")]
    [InlineData(-2.5, "−2.5")]
    [InlineData(-0.04, "0")]
    public void UpToOneDecimal_DropsATrailingZero(double value, string expected)
    {
        // Act & Assert
        NumberFormat.UpToOneDecimal(value).Should().Be(expected);
    }

    [Fact]
    public void Zero_CarriesNoDecimals()
    {
        // Act & Assert
        NumberFormat.Decimal1(0).Should().Be("0");
        NumberFormat.Decimal2(0).Should().Be("0");
        NumberFormat.Decimal3(-0.0).Should().Be("0");
        NumberFormat.Times(0).Should().Be("0×");
        NumberFormat.Integer(-0.0).Should().Be("0");
    }

    [Fact]
    public void NegativeValueThatRoundsToZero_LosesItsMinus()
    {
        // Act & Assert
        NumberFormat.Decimal2(-0.001).Should().Be("0.00");
        NumberFormat.Decimal1(-0.04).Should().Be("0.0");
        NumberFormat.Integer(-0.4).Should().Be("0");
    }

    [Fact]
    public void NegativeNumbers_TakeTheTypographicMinus()
    {
        // Act & Assert
        NumberFormat.Integer(-1234L).Should().Be("−1,234");
        NumberFormat.Integer(-3.6).Should().Be("−4");
        NumberFormat.Average(-2.3).Should().Be("−2.30");
        NumberFormat.Decimal1(-0.5).Should().Be("−0.5");
        NumberFormat.Decimal3(-0.236).Should().Be("−0.236");
        NumberFormat.Compact(-5_600_000).Should().Be("−5.6M");
        NumberFormat.Times(-2.5).Should().Be("−2.50×");
    }

    [Fact]
    public void NegativeNumbers_TakeTheTypographicMinus_AndKeepTheCultureSeparators()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        // Act & Assert
        NumberFormat.Average(-1234.5).Should().Be("−1.234,50");
        NumberFormat.Percent(-0.4021).Should().Be("−40,21%");
        NumberFormat.Average(-0.004).Should().Be("−<0,01");
    }

    [Theory]
    [InlineData(84.8854, "8,488.54%")]
    [InlineData(-25.2143, "−2,521.43%")]
    public void Percent_GroupsTheThousands(double fraction, string expected)
    {
        // Act & Assert
        NumberFormat.Percent(fraction).Should().Be(expected);
    }

    [Theory]
    [InlineData(285, 5111, "285–5,111")]
    [InlineData(12, 12, "12")]
    public void IntegerRange_GroupsTheThousandsOfBothEnds(long from, long to, string expected)
    {
        // Act & Assert
        NumberFormat.IntegerRange(from, to).Should().Be(expected);
    }

    [Theory]
    [InlineData(18_000, "18K", "18.0K")]
    [InlineData(27_700, "27.7K", "27.7K")]
    [InlineData(8_000_000, "8M", "8.0M")]
    [InlineData(101, "101", "101")]
    public void CompactInColumn_KeepsOneDecimalFromAThousandOn(double value, string compact, string inColumn)
    {
        // Act & Assert
        (NumberFormat.Compact(value), NumberFormat.CompactInColumn(value)).Should().Be((compact, inColumn));
    }

    [Fact]
    public void TypographicMinus_LeavesTheCurrentCultureUntouched()
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.CurrentCulture = culture;

        // Act
        NumberFormat.Integer(-1L);

        // Assert
        CultureInfo.CurrentCulture.Should().BeSameAs(culture);
        culture.NumberFormat.NegativeSign.Should().Be("-");
    }
}
