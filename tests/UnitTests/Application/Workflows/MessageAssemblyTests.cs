using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class MessageAssemblyTests
{
    private static readonly TimeZoneInfo Kyiv = TestTimeZones.Kyiv;
    private static readonly TimeZoneInfo London = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");

    [Fact]
    public void Assemble_WithoutPeriods_GivesWhatTheZoneAloneGives_AcrossBothClockChanges()
    {
        // Arrange — an hourly message through the spring and the autumn clock change, the pages out of order and
        // overlapping by one message.
        var sent = HourlyFrom("2026-03-28T00:15:00", 72).Concat(HourlyFrom("2026-10-24T00:15:00", 72)).ToList();
        var messages = sent.Select((utc, index) => Message(index.ToString(CultureInfo.InvariantCulture), utc)).ToList();
        MessageChunk[] chunks = [new(messages.Skip(71)), new(messages.Take(72))];

        // Act
        var assembled = MessageAssembly.Assemble(chunks, new ZoneTimeline(Kyiv));

        // Assert
        var expected = sent
            .Select((utc, index) => (Id: index.ToString(CultureInfo.InvariantCulture), Date: TimeZoneInfo.ConvertTimeFromUtc(utc, Kyiv)))
            .OrderBy(message => message.Date)
            .ToList();
        assembled.Select(message => (Id: message.MessageId, message.Date)).Should().Equal(expected);
        assembled.Should().OnlyContain(message => message.Date.Kind == DateTimeKind.Unspecified);
    }

    [Fact]
    public void Assemble_AcrossAMoveWest_OrdersByTheShownTime_SoNoGapIsNegative()
    {
        // Kyiv until 10 January, London from the 11th: the London clock shows 00:00–02:00 of the 11th again, so the
        // messages of those hours come interleaved rather than with a gap that runs backwards.

        // Arrange
        var zones = new ZoneTimeline(Kyiv,
        [
            new ZonePeriod(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10), Kyiv),
            new ZonePeriod(new DateOnly(2026, 1, 11), new DateOnly(2026, 1, 20), London),
        ]);
        var messages = HourlyFrom("2026-01-10T20:30:00", 8).Select((utc, index) => Message(index.ToString(CultureInfo.InvariantCulture), utc));

        // Act
        var assembled = MessageAssembly.Assemble([new MessageChunk(messages)], zones);

        // Assert — 22:30, 23:30 UTC are Kyiv's 00:30, 01:30 of the 11th; 00:30, 01:30 UTC are London's.
        assembled.Select(message => message.Date).Should().BeInAscendingOrder();
        assembled.Select(message => message.MessageId).Should().Equal("0", "1", "2", "4", "3", "5", "6", "7");
        assembled.Select(message => message.Date.ToString("dd HH:mm", CultureInfo.InvariantCulture)).Should().Equal(
            "10 22:30", "10 23:30", "11 00:30", "11 00:30", "11 01:30", "11 01:30", "11 02:30", "11 03:30");
    }

    [Fact]
    public void Assemble_OnTheDaysOfAPeriod_ShowsThePeriodsZone()
    {
        // Arrange
        var zones = new ZoneTimeline(Kyiv, [new ZonePeriod(new DateOnly(2026, 1, 11), new DateOnly(2026, 1, 20), London)]);
        DtoMessage[] messages =
        [
            Message("before", Utc("2026-01-05T12:00:00")),
            Message("within", Utc("2026-01-15T12:00:00")),
            Message("after", Utc("2026-01-25T12:00:00")),
        ];

        // Act
        var assembled = MessageAssembly.Assemble([new MessageChunk(messages)], zones);

        // Assert
        assembled.Select(message => message.Date.Hour).Should().Equal(14, 12, 14);
    }

    [Fact]
    public void Assemble_MessagesOfOneSecond_ComeInTheOrderTheyWereSent_ThoughTheProviderGivesTheNewestFirst()
    {
        // Arrange — a command and the bot's answer within one second, newest first as a provider pages history; "10"
        // sorts before "9" as text.
        var second = Utc("2026-01-10T12:00:00");
        DtoMessage[] newestFirst = [Message("11", second.AddSeconds(1)), Message("10", second), Message("9", second)];

        // Act
        var assembled = MessageAssembly.Assemble([new MessageChunk(newestFirst)], new ZoneTimeline(Kyiv));

        // Assert
        assembled.Select(message => message.MessageId).Should().Equal("9", "10", "11");
    }

    private static IEnumerable<DateTime> HourlyFrom(string utc, int count) =>
        Enumerable.Range(0, count).Select(hour => Utc(utc).AddHours(hour));

    private static DateTime Utc(string moment) =>
        DateTime.SpecifyKind(DateTime.Parse(moment, CultureInfo.InvariantCulture), DateTimeKind.Utc);

    private static DtoMessage Message(string id, DateTime utc) => new() { MessageId = id, FromId = "1", Date = utc, Media = new DtoMedia() };
}
