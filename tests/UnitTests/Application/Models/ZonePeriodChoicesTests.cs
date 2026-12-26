using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ZonePeriodChoicesTests
{
    private static readonly TimeZoneInfo London = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");
    private static readonly TimeZoneInfo Chicago = TestTimeZones.System(windowsId: "Central Standard Time", ianaId: "America/Chicago");

    private static readonly ZonePeriod YearsInLondon = new(new DateOnly(2019, 9, 1), new DateOnly(2021, 6, 30), London);
    private static readonly ZonePeriod TripToChicago = new(new DateOnly(2023, 7, 10), new DateOnly(2023, 7, 24), Chicago);

    [Fact]
    public void Rows_StartFromTheSavedPeriods()
    {
        // Act
        var choices = new ZonePeriodChoices([YearsInLondon, TripToChicago]);

        // Assert
        choices.Rows.Select(row => row.ToPeriod()).Should().Equal(YearsInLondon, TripToChicago);
        choices.Check().Should().Equal(YearsInLondon, TripToChicago);
    }

    [Fact]
    public void Check_LeavesOutARowStillWithoutItsDaysOrItsZone_AndSavesTheRest()
    {
        // Arrange
        var choices = new ZonePeriodChoices([YearsInLondon]);
        choices.Add();
        choices.Add();
        choices.Rows[1].Days = [new DateTime(2023, 7, 10), new DateTime(2023, 7, 24)];
        choices.Rows[2].TimeZoneId = Chicago.Id;

        // Act
        var periods = choices.Check();

        // Assert
        periods.Should().Equal(YearsInLondon);
        choices.Rows.Should().OnlyContain(row => row.Problem == null);
    }

    [Fact]
    public void Check_ARowThatSharesADayWithAnEarlierOne_SaysWhichAndSavesNothing()
    {
        // Arrange
        using var _ = CultureScope.Use("uk-UA");
        var choices = new ZonePeriodChoices([YearsInLondon, TripToChicago]);
        choices.Add();
        choices.Rows[2].Days = [new DateTime(2021, 6, 30), new DateTime(2021, 8, 31)];
        choices.Rows[2].TimeZoneId = Chicago.Id;

        // Act
        var periods = choices.Check();

        // Assert
        periods.Should().BeNull();
        choices.Rows[0].Problem.Should().BeNull();
        choices.Rows[1].Problem.Should().BeNull();
        choices.Rows[2].Problem.Should().Be("Overlaps 01.09.2019 – 30.06.2021. Not saved until the periods stop overlapping.");
    }

    [Fact]
    public void Check_APeriodNextToAnotherWithoutASharedDay_IsFine()
    {
        // Arrange
        var choices = new ZonePeriodChoices([YearsInLondon]);
        choices.Add();
        choices.Rows[1].Days = [new DateTime(2021, 7, 1), new DateTime(2021, 7, 1)];
        choices.Rows[1].TimeZoneId = Chicago.Id;

        // Act & Assert
        choices.Check().Should().Equal(YearsInLondon, new ZonePeriod(new DateOnly(2021, 7, 1), new DateOnly(2021, 7, 1), Chicago));
    }

    [Fact]
    public void Check_ARowWhoseFirstDayIsLaterThanItsLast_SaysSoAndSavesNothing()
    {
        // Arrange
        var choices = new ZonePeriodChoices([]);
        choices.Add();
        choices.Rows[0].Days = [new DateTime(2023, 7, 24), new DateTime(2023, 7, 10)];
        choices.Rows[0].TimeZoneId = Chicago.Id;

        // Act
        var periods = choices.Check();

        // Assert
        periods.Should().BeNull();
        choices.Rows[0].Problem.Should().StartWith("The first day is later than the last one.");
    }

    [Fact]
    public void Check_AfterTheClashingRowIsRemoved_ClearsTheProblemAndSaves()
    {
        // Arrange
        var choices = new ZonePeriodChoices([YearsInLondon, YearsInLondon with { Zone = Chicago }]);
        choices.Check().Should().BeNull();

        // Act
        choices.Remove(choices.Rows[0]);
        var periods = choices.Check();

        // Assert
        periods.Should().Equal(YearsInLondon with { Zone = Chicago });
        choices.Rows.Should().ContainSingle().Which.Problem.Should().BeNull();
    }

    [Fact]
    public void Check_WithoutRows_SavesNoPeriods()
    {
        // Act & Assert
        new ZonePeriodChoices([]).Check().Should().BeEmpty();
    }
}
