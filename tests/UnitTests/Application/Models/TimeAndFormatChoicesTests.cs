using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class TimeAndFormatChoicesTests
{
    private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");

    [Fact]
    public void RegionalFormats_WithoutAChosenFormat_NameTheSystemOneInTheDefaultOption()
    {
        // Arrange & Act
        var choices = new TimeAndFormatChoices(TimeZoneInfo.Utc, null, 4, Ukrainian);

        // Assert
        choices.RegionalFormats[0].Should().Be(
            new RegionalFormatOption($"{RegionalFormatOption.SystemDefaultName} — {Ukrainian.DisplayName}", string.Empty));
        choices.RegionalFormats.Skip(1).Should().Equal(RegionalFormatOption.All.Skip(1));
    }

    [Fact]
    public void RegionalFormats_WithAChosenFormat_LeaveTheDefaultOptionUnnamed()
    {
        // The circuit then runs in the chosen format, so the system one is not known.

        // Arrange & Act
        var choices = new TimeAndFormatChoices(TimeZoneInfo.Utc, "de-DE", 4, CultureInfo.GetCultureInfo("de-DE"));

        // Assert
        choices.RegionalFormats[0].DisplayName.Should().Be(RegionalFormatOption.SystemDefaultName);
    }

    [Fact]
    public void RegionalFormatPreview_ForTheSystemFormat_WritesInTheCircuitCulture()
    {
        // Arrange & Act
        var choices = new TimeAndFormatChoices(TimeZoneInfo.Utc, "de-DE", 4, Ukrainian) { CultureName = string.Empty };

        // Assert
        choices.RegionalFormatPreview.Should().Be(RegionalFormatOption.Preview(Ukrainian));
    }

    [Theory]
    [InlineData("uk-UA", @"^1\s234\s567,89 · 31\.01\.2026 · 17:45$")]
    [InlineData("en-US", @"^1,234,567\.89 · 1/31/2026 · 5:45\sPM$")]
    public void RegionalFormatPreview_ShowsANumberADateAndTheClock(string culture, string expected)
    {
        // Arrange & Act
        var choices = new TimeAndFormatChoices(TimeZoneInfo.Utc, null, 4, Ukrainian) { CultureName = culture };

        // Assert
        choices.RegionalFormatPreview.Should().MatchRegex(expected);
    }

    [Fact]
    public void ExampleTimes_AreWrittenInThePickedFormat_BesideEnglishDays()
    {
        // Arrange
        var choices = new TimeAndFormatChoices(TimeZoneInfo.Utc, null, 4, Ukrainian);

        // Act
        string now = choices.NowInTimeZone, moment = choices.DayStartMoment;
        choices.CultureName = "en-US";
        string pickedNow = choices.NowInTimeZone, pickedMoment = choices.DayStartMoment;

        // Assert
        now.Should().MatchRegex(@"^\d{1,2}:\d{2}, [A-Z][a-z]+day, \d{1,2} [A-Z][a-z]+ \d{4}$");
        moment.Should().MatchRegex(@"^0?1:30 on [A-Z][a-z]+day, \d{1,2} [A-Z][a-z]+$");
        pickedNow.Should().MatchRegex(@"^\d{1,2}:\d{2}\s[AP]M, [A-Z][a-z]+day, ");
        pickedMoment.Should().MatchRegex(@"^1:30\sAM on [A-Z][a-z]+day, ");
        choices.DayStartDay.Should().MatchRegex(@"^[A-Z][a-z]+day, \d{1,2} [A-Z][a-z]+$");
    }

    [Fact]
    public void IsDetectedTimeZone_FollowsThePickedZone()
    {
        // Arrange
        var other = UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id);
        var choices = new TimeAndFormatChoices(TimeZoneInfo.Utc, null, 4, Ukrainian)
        {
            DetectedTimeZoneId = TimeZoneInfo.Utc.Id,
        };

        // Act
        var whileDetected = choices.IsDetectedTimeZone;
        choices.TimeZoneId = other.TimeZoneId;

        // Assert
        whileDetected.Should().BeTrue();
        choices.IsDetectedTimeZone.Should().BeFalse();
    }

    [Fact]
    public void TimeZone_ForAnIdThisMachineDoesNotKnow_StaysInTheStartZone()
    {
        // Arrange & Act
        var start = TimeZoneInfo.FindSystemTimeZoneById(UserTimeZone.All.First(zone => zone.TimeZoneId != TimeZoneInfo.Utc.Id).TimeZoneId);
        var choices = new TimeAndFormatChoices(start, null, 4, Ukrainian) { TimeZoneId = "Nowhere/Unknown" };

        // Assert
        choices.TimeZone.Should().Be(start);
    }
}
