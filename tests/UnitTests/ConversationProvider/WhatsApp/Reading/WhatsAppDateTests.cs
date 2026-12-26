using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Reading;

public class WhatsAppDateTests
{
    private static DateTime At(string time) => DateTime.Parse(time, CultureInfo.InvariantCulture, DateTimeStyles.None);

    private static LineStart StartOf(string line)
    {
        DateLines.TryRead(line, out var start).Should().BeTrue();
        return start;
    }

    /// <summary>The times of lines that each start a message, the order of day and month told by all of them.</summary>
    private static (List<DateTime?> Times, ResolvedOrder Order) TimesOf(bool isWeb, params string[] lines)
    {
        var starts = lines.Select(StartOf).ToList();
        var order = DateOrders.Resolve([.. starts.Select(start => start.Date)], starts[0].Shape, isWeb);
        return ([.. starts.Select(start => DateOrders.LocalTimeOf(start.Date, order.Order))], order);
    }

    // Every look of a date seen in exports; a single date leaves the order to the separator.
    [Theory]
    [InlineData("19.11.26, 20:21 - ", "2026-11-19T20:21:00", false)]
    [InlineData("23/03/2022, 13:31 - ", "2022-03-23T13:31:00", false)]
    [InlineData("1/29/18, 12:24 - ", "2018-01-29T12:24:00", false)]
    [InlineData("2/27/25, 9:27\u202FAM - ", "2025-02-27T09:27:00", false)]
    [InlineData("17/08/24, 11:31\u202Fpm - ", "2024-08-17T23:31:00", false)]
    [InlineData("23.03.2022, 13:31 - ", "2022-03-23T13:31:00", false)]
    [InlineData("23.03.22 13:31 - ", "2022-03-23T13:31:00", false)]
    [InlineData("23-03-2022 13:31 - ", "2022-03-23T13:31:00", false)]
    [InlineData("23/06/2018, 01:55 p.m. - ", "2018-06-23T13:55:00", false)]
    [InlineData("28/3/2025 9:29 p. m. - ", "2025-03-28T21:29:00", false)]
    [InlineData("2024/12/01, 10:04 pm - ", "2024-12-01T22:04:00", false)]
    [InlineData("13.6.2018 klo 21.25.15 - ", "2018-06-13T21:25:15", false)]
    [InlineData("13. 6. 2018 21:25 - ", "2018-06-13T21:25:00", false)]
    [InlineData("13. 06. 2018. 21:25 - ", "2018-06-13T21:25:00", false)]
    [InlineData("2018. 06. 13. 21:25 - ", "2018-06-13T21:25:00", false)]
    [InlineData("[13. 6. 2018., 21:25:15] ", "2018-06-13T21:25:15", false)]
    [InlineData("[3/18/22, 14:56:01] ", "2022-03-18T14:56:01", false)]
    [InlineData("[13/03/2020, 09:45:52] ", "2020-03-13T09:45:52", false)]
    [InlineData("[02.06.25, 14:13:50] ", "2025-06-02T14:13:50", true)]
    [InlineData("[2024-11-29, 18:44:44] ", "2024-11-29T18:44:44", false)]
    [InlineData("[3/18/22 14:56:01] ", "2022-03-18T14:56:01", false)]
    [InlineData("[10/7/2024 上午10:50:54] ", "2024-10-07T10:50:54", true)]
    [InlineData("[10/7/2024 下午10:50:54] ", "2024-10-07T22:50:54", true)]
    [InlineData("[29/01/26, 16.47.50] ", "2026-01-29T16:47:50", false)]
    [InlineData("[13/05/23, 1:10:51 p.m.] ", "2023-05-13T13:10:51", false)]
    [InlineData("[10/7/2024, 10:50:54\u202FPM] ", "2024-10-07T22:50:54", true)]
    [InlineData("[12/25/24, 12:30:00\u202FAM] ", "2024-12-25T00:30:00", false)]
    [InlineData("\u200F[١٨\u200F/٣\u200F/٢٢، ١٤:٥٦:٠١] ", "2022-03-18T14:56:01", false)]
    public void Date_OfAnyLook_IsReadAsTheTimeItWrites_TheRestOfTheLineAfterIt(string date, string time, bool isOrderGuessed)
    {
        // Arrange
        var line = $"{date}Alex: hi";

        // Act
        var (times, order) = TimesOf(isWeb: false, line);

        // Assert
        times.Should().Equal(At(time));
        order.IsGuessed.Should().Be(isOrderGuessed);
        line[StartOf(line).RestAt..].Should().Be("Alex: hi");
    }

    [Fact]
    public void RestOfALine_KeepsTheMarkOfDirectionItStartsWith()
    {
        // Arrange
        var line = "[3/18/22, 14:56:01] \u200EYou: \u200EYou pinned a message";

        // Act
        var start = StartOf(line);

        // Assert
        line[start.RestAt..].Should().Be("\u200EYou: \u200EYou pinned a message");
    }

    [Theory]
    [InlineData("Alex: hi")]
    [InlineData("19.11.26 is the day")]
    [InlineData("19.11.26, 20:21 Alex: no separator")]
    [InlineData("[19.11.26, 20:21:47 Alex: no bracket")]
    [InlineData("[14:56:01, 3/18/22] Alex: the time before the date, as iPhone writes it in Vietnamese")]
    [InlineData("")]
    public void LineThatDoesNotStartWithADateAndTime_StartsNoMessage(string line)
    {
        // Assert
        DateLines.TryRead(line, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("[14:56:01, 3/18/22] Alex: hi", true)]
    [InlineData("‎[14:56, 18.03.2022] Alex: hi", true)]
    [InlineData("14.56 18-03-22 - Alex: hi", true)]
    [InlineData("[2:56:01 CH, 18/3/22] Alex: hi", true)]
    [InlineData("[2:56:01\u202FCH,\u00A018/3/22] Alex: hi", true)]
    [InlineData("[14:56:01, 3/18/22 Alex: no bracket", false)]
    [InlineData("[3/18/22, 14:56:01] Alex: the date first", false)]
    [InlineData("18.03.22, 14:56 - Alex: the date first", false)]
    [InlineData("14:56 is the time", false)]
    public void TimeBeforeDate_IsToldOnlyOfALineThatStartsWithATimeAndThenADate(string line, bool expected)
    {
        // Assert
        DateLines.StartsWithTimeBeforeDate(line).Should().Be(expected);
    }

    [Fact]
    public void DatesOfAnotherLook_HaveAnotherShape()
    {
        // Assert
        StartOf("19.11.26, 20:21 - Alex: hi").Shape.Should().NotBe(StartOf("19/11/2026, 20:22 - Daria: quoted").Shape);
    }

    [Fact]
    public void WebDate_IsAlwaysMonthFirst()
    {
        // Act
        var (times, order) = TimesOf(isWeb: true, "[05/06/26, 8:00:00 AM] Alex: hi");

        // Assert
        times.Should().Equal(At("2026-05-06T08:00:00"));
        order.Should().Be(new ResolvedOrder(DateOrder.MonthDayYear, IsGuessed: false));
    }

    [Theory]
    [InlineData("10/03/2026", "11/03/2026", "01/04/2026", true)]
    [InlineData("03/10/2026", "03/11/2026", "04/01/2026", false)]
    public void NoDayPastTheTwelfth_TheOrderUnderWhichDatesGoForwardWins(string first, string second, string third, bool isDayFirst)
    {
        // Act
        var (times, order) = TimesOf(isWeb: false, $"{first}, 08:00 - Alex: a", $"{second}, 08:00 - Alex: b", $"{third}, 08:00 - Alex: c");

        // Assert
        order.Should().Be(new ResolvedOrder(isDayFirst ? DateOrder.DayMonthYear : DateOrder.MonthDayYear, IsGuessed: false));
        times[^1].Should().Be(At("2026-04-01T08:00:00"));
    }

    [Theory]
    [InlineData(true, "25/12/2023", "26/12/2023", "12/25/2023")]
    [InlineData(false, "12/25/2023", "12/26/2023", "25/12/2023")]
    [InlineData(false, "25/12/2023", "12/25/2023", "12/26/2023")]
    [InlineData(true, "25/12/2023", "12/25/2023", "03/04/2023")]
    [InlineData(false, "12/25/2023", "25/12/2023", "31/13/2023")]
    public void DatesThatTellDifferentOrders_TheOrderOfMostWins_AndOfTheFirstAtATie(bool isDayFirst, params string[] dates)
    {
        // Act
        var (_, order) = TimesOf(isWeb: false, [.. dates.Select(date => $"{date}, 10:00 - Alex: hi")]);

        // Assert
        order.Should().Be(new ResolvedOrder(isDayFirst ? DateOrder.DayMonthYear : DateOrder.MonthDayYear, IsGuessed: false));
    }

    [Theory]
    [InlineData("05/06/2026, 08:00 - ", "2026-06-05T08:00:00")]
    [InlineData("05.06.26, 08:00 - ", "2026-06-05T08:00:00")]
    [InlineData("05/06/26, 8:00\u202FAM - ", "2026-05-06T08:00:00")]
    public void NothingTellsDayFromMonth_TheSeparatorsUsualOrderIsTaken_AsAGuess(string date, string time)
    {
        // Act
        var (times, order) = TimesOf(isWeb: false, $"{date}Alex: hi");

        // Assert
        times.Should().Equal(At(time));
        order.IsGuessed.Should().BeTrue();
    }

    [Fact]
    public void DayEqualToMonth_NeedsNoGuess()
    {
        // Act
        var (_, order) = TimesOf(isWeb: false, "05/05/2026, 08:00 - Alex: hi");

        // Assert
        order.IsGuessed.Should().BeFalse();
    }

    [Theory]
    [InlineData("13/01/2026, 08:00 - Alex: a", "01/13/2026, 09:00 - Alex: b")]
    [InlineData("31/02/2026, 08:00 - Alex: a", "01/02/2026, 09:00 - Alex: b")]
    [InlineData("01/02/2026, 25:00 - Alex: a", "01/02/2026, 09:00 - Alex: b")]
    [InlineData("01/02/2026, 1:00\u202FPM - Alex: a", "01/02/2026, 13:00\u202FPM - Alex: b")]
    public void DateThatContradictsTheOthersOrDoesNotExist_HasNoTime(string first, string second)
    {
        // Act
        var (times, _) = TimesOf(isWeb: false, first, second);

        // Assert
        times.Should().Contain((DateTime?)null);
    }

    [Theory]
    [InlineData("[25/3/2567 BE, 23:15:34] ")]
    [InlineData("[3/18/R4, 14:56:01] ")]
    public void YearWithTheLettersOfAnEra_IsOfAnotherCalendar(string date)
    {
        // Assert
        StartOf($"{date}Alex: hi").IsOtherCalendar.Should().BeTrue();
    }

    [Theory]
    [InlineData("[18/3/1404, 14:56:01] ")]
    [InlineData("[18/3/2567, 14:56:01] ")]
    public void FourDigitYearOutsideTheYearsOfWhatsApp_IsOfAnotherCalendar(string date)
    {
        // Arrange
        var start = StartOf($"{date}Alex: hi");

        // Assert
        DateOrders.IsOfOtherCalendar(start.Date, DateOrder.DayMonthYear).Should().BeTrue();
        DateOrders.LocalTimeOf(start.Date, DateOrder.DayMonthYear).Should().BeNull();
    }

    [Fact]
    public void UnknownMarkerOfTheHalfOfTheDay_KeepsTheHourAsWritten()
    {
        // Act
        var start = StartOf("15/06/2026, 8:00 zz - Alex: hi");

        // Assert
        start.Date.HalfDay.Should().Be(HalfDay.Unknown);
        start.HalfDayMarker.Should().Be("zz");
        DateOrders.LocalTimeOf(start.Date, DateOrder.DayMonthYear).Should().Be(At("2026-06-15T08:00:00"));
    }

    [Theory]
    [InlineData("AM", HalfDay.Morning)]
    [InlineData("am", HalfDay.Morning)]
    [InlineData("a. m.", HalfDay.Morning)]
    [InlineData("p.m.", HalfDay.Afternoon)]
    [InlineData("PM", HalfDay.Afternoon)]
    [InlineData("上午", HalfDay.Morning)]
    [InlineData("下午", HalfDay.Afternoon)]
    [InlineData("zz", HalfDay.Unknown)]
    public void HalfDayMarker_IsReadInAnyCaseWithAnyDotsAndSpaces(string marker, HalfDay halfDay)
    {
        // Assert
        HalfDayMarkers.Of(marker).Should().Be(halfDay);
    }
}
