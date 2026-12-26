using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppClockTests
{
    [Fact]
    public void Stamp_MessagesOfOneSecond_TakeTheirPlacesWithinIt()
    {
        // Arrange
        var clock = new WhatsAppClock(TimeZoneInfo.Utc);
        var time = new DateTime(2026, 11, 19, 20, 21, 47);
        var second = new DateTimeOffset(time, TimeSpan.Zero).ToUnixTimeSeconds();

        // Act
        WhatsAppStamp[] stamps = [clock.Stamp(time), clock.Stamp(time), clock.Stamp(time.AddSeconds(1))];

        // Assert
        stamps.Select(stamp => stamp.Id).Should().Equal(second * 1000, (second * 1000) + 1, (second + 1) * 1000);
        stamps.Should().OnlyContain(stamp => stamp.Utc.Kind == DateTimeKind.Utc);
    }

    [Fact]
    public void Stamp_AndroidsMessagesOfOneMinute_TakeTheirPlacesWithinTheMinute_ThousandsOfThemTooWithoutBeingLate()
    {
        // Arrange
        var clock = new WhatsAppClock(TimeZoneInfo.Utc);
        var minute = new DateTime(2026, 11, 19, 20, 21, 0);
        var second = new DateTimeOffset(minute, TimeSpan.Zero).ToUnixTimeSeconds();

        // Act
        var stamps = Enumerable.Range(0, 1500).Select(_ => clock.Stamp(minute)).ToList();
        var next = clock.Stamp(minute.AddMinutes(1));

        // Assert
        stamps.Select(stamp => stamp.Id).Should().Equal(Enumerable.Range(0, 1500).Select(place => (second * 1000) + place));
        next.Id.Should().Be((second + 60) * 1000);
    }

    [Fact]
    public void Stamp_MoreThanAThousandMessagesOfOneSecond_PushTheIdsOfTheNextSecondPastTheirs()
    {
        // Arrange
        var clock = new WhatsAppClock(TimeZoneInfo.Utc);
        var time = new DateTime(2026, 11, 19, 20, 21, 47);
        var second = new DateTimeOffset(time, TimeSpan.Zero).ToUnixTimeSeconds();

        // Act
        var stamps = Enumerable.Range(0, 1002).Select(_ => clock.Stamp(time)).ToList();
        WhatsAppStamp[] next = [clock.Stamp(time.AddSeconds(1)), clock.Stamp(time.AddSeconds(1)), clock.Stamp(time.AddSeconds(2))];

        // Assert
        stamps.Select(stamp => stamp.Id).Should().Equal(Enumerable.Range(0, 1002).Select(place => (second * 1000) + place));
        next.Select(stamp => stamp.Id).Should().Equal((second * 1000) + 1002, (second * 1000) + 1003, (second + 2) * 1000);
    }

    [Fact]
    public void Stamp_SecondSeenBefore_AfterALaterOne_TakesTheIdAfterTheChatsLast()
    {
        // Arrange
        var clock = new WhatsAppClock(TimeZoneInfo.Utc);
        var time = new DateTime(2026, 11, 19, 20, 21, 47);
        var second = new DateTimeOffset(time, TimeSpan.Zero).ToUnixTimeSeconds();

        // Act
        WhatsAppStamp[] stamps =
        [
            clock.Stamp(time), clock.Stamp(time), clock.Stamp(time.AddSeconds(10)),
            clock.Stamp(time), clock.Stamp(time.AddSeconds(20)), clock.Stamp(time.AddSeconds(10)),
        ];

        // Assert
        stamps.Select(stamp => stamp.Id).Should().Equal(
            second * 1000, (second * 1000) + 1, (second + 10) * 1000, ((second + 10) * 1000) + 1, (second + 20) * 1000, ((second + 20) * 1000) + 1);
    }

    [Fact]
    public void Stamp_BothTimesOfAMinuteTheClockWentThroughTwiceInAutumn_TakeTheIdsOfTheirOwnSeconds()
    {
        // Arrange
        var clock = new WhatsAppClock(TestTimeZones.Kyiv);
        var first = new DateTimeOffset(2026, 10, 25, 0, 20, 0, TimeSpan.Zero).ToUnixTimeSeconds();

        // Act
        WhatsAppStamp[] stamps =
        [
            clock.Stamp(new DateTime(2026, 10, 25, 3, 20, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 20, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 50, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 20, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 20, 0)),
        ];

        // Assert
        var second = first + 3600;
        stamps.Select(stamp => stamp.Id).Should().Equal(first * 1000, (first * 1000) + 1, (first + 1800) * 1000, second * 1000, (second * 1000) + 1);
    }

    [Fact]
    public void Stamp_GivesEachMessageItsSecondTimesAThousandPlusItsPlaceWithinIt_OrWhereThatWouldNotGrowTheIdAfterTheChatsLast()
    {
        // Arrange
        var clock = new WhatsAppClock(TestTimeZones.Kyiv);
        var start = new DateTime(2026, 10, 25, 2, 59, 40);
        var random = new Random(20261203);
        IEnumerable<DateTime> burst = Enumerable.Repeat(start, 1200);
        IEnumerable<DateTime> scattered = Enumerable.Range(0, 4000).Select(_ => start.AddSeconds(random.Next(0, 40) * 97));

        // Act
        var stamps = burst.Concat(scattered).Select(clock.Stamp).ToList();

        // Assert
        stamps.Select(stamp => stamp.Id).Should().Equal(IdsByPlaceWithinTheSecond(stamps.Select(stamp => stamp.Utc)));
    }

    // The ids as a count of the messages read in every second gave them.
    private static List<long> IdsByPlaceWithinTheSecond(IEnumerable<DateTime> moments)
    {
        var placesBySecond = new Dictionary<long, int>();
        var lastId = long.MinValue;
        List<long> ids = [];
        foreach (var moment in moments)
        {
            var second = new DateTimeOffset(moment).ToUnixTimeSeconds();
            var place = placesBySecond.GetValueOrDefault(second);
            placesBySecond[second] = place + 1;
            var candidate = (second * 1000) + place;
            lastId = candidate <= lastId ? lastId + 1 : candidate;
            ids.Add(lastId);
        }

        return ids;
    }

    [Fact]
    public void Stamp_MessageAfterALaterOne_KeepsItsTime_AndTakesTheIdAfterTheChatsLast()
    {
        // Arrange
        var clock = new WhatsAppClock(TimeZoneInfo.Utc);
        var later = clock.Stamp(new DateTime(2026, 11, 19, 20, 30, 0));

        // Act
        var late = clock.Stamp(new DateTime(2026, 11, 19, 20, 0, 0));
        var after = clock.Stamp(new DateTime(2026, 11, 19, 20, 31, 0));

        // Assert
        late.Id.Should().Be(later.Id + 1);
        late.Utc.Should().Be(new DateTime(2026, 11, 19, 20, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Stamp_ZoneOfAHalfHour_MovesTheTimeByIt()
    {
        // Arrange
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test +05:30", TimeSpan.FromMinutes(330), "Test +05:30", "Test +05:30");
        var clock = new WhatsAppClock(zone);

        // Act
        var stamp = clock.Stamp(new DateTime(2026, 11, 19, 10, 0, 0));

        // Assert
        stamp.Utc.Should().Be(new DateTime(2026, 11, 19, 4, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Stamp_HourTheClockSkippedInSpring_IsTakenAsTheHourAfter()
    {
        // Arrange
        var clock = new WhatsAppClock(TestTimeZones.Kyiv);

        // Act
        WhatsAppStamp[] stamps = [clock.Stamp(new DateTime(2026, 3, 29, 2, 50, 0)), clock.Stamp(new DateTime(2026, 3, 29, 3, 30, 0)), clock.Stamp(new DateTime(2026, 3, 29, 4, 10, 0))];

        // Assert
        stamps.Select(stamp => stamp.Utc).Should().Equal(
            new DateTime(2026, 3, 29, 0, 50, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 29, 1, 30, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 29, 1, 10, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Stamp_HourTheClockWentThroughTwiceInAutumn_IsTheFirst_ThenTheSecondOnceTheClockWentBack()
    {
        // Arrange
        var clock = new WhatsAppClock(TestTimeZones.Kyiv);

        // Act
        WhatsAppStamp[] stamps =
        [
            clock.Stamp(new DateTime(2026, 10, 25, 3, 20, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 50, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 10, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 3, 40, 0)),
            clock.Stamp(new DateTime(2026, 10, 25, 4, 0, 0)),
        ];

        // Assert
        stamps.Select(stamp => stamp.Utc).Should().Equal(
            new DateTime(2026, 10, 25, 0, 20, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 25, 0, 50, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 25, 1, 10, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 25, 1, 40, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 25, 2, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Stamp_LateMessageInTheHourWentThroughTwice_StaysInTheFirst_WhenTheSecondIsEarlierThanTheNewestToo()
    {
        // Arrange
        var clock = new WhatsAppClock(TestTimeZones.Kyiv);
        clock.Stamp(new DateTime(2026, 10, 25, 5, 0, 0));

        // Act
        var late = clock.Stamp(new DateTime(2026, 10, 25, 3, 10, 0));

        // Assert
        late.Utc.Should().Be(new DateTime(2026, 10, 25, 0, 10, 0, DateTimeKind.Utc));
    }
}
