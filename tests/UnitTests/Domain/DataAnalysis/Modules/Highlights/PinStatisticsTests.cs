using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Highlights;

public class PinStatisticsTests
{
    private static readonly DateTime Start = new(2024, 3, 1, 9, 0, 0);

    [Fact]
    public void Latest_IsTheNewestPinLine_WithItsMessage()
    {
        var pinned = TestMessages.Text("10", "u1", Start, "the plan");
        var messages = new List<Message>
        {
            pinned,
            Pin("p2", Start.AddDays(2), "u2", "10"),
            Pin("p1", Start.AddDays(1), "u1", "missing"),
        };

        var pins = new PinStatistics(messages);

        pins.PinsCount.Should().Be(2);
        pins.Latest.Should().Be(new PinEvent(Start.AddDays(2), "u2", "10"));
        pins.Latest!.TargetIn(messages).Should().BeSameAs(pinned);
    }

    [Fact]
    public void Latest_OfTwoPinLinesAtTheSameTime_IsTheLaterSent_WhateverTheOrderOfLoading()
    {
        var first = TestMessages.Text("10", "u1", Start, "first");
        var second = TestMessages.Text("11", "u2", Start, "second");
        var messages = new List<Message>
        {
            first,
            second,
            Pin("21", Start.AddDays(1), "u2", "11"),
            Pin("20", Start.AddDays(1), "u1", "10"),
        };

        var pins = new PinStatistics(messages);

        pins.Latest.Should().Be(new PinEvent(Start.AddDays(1), "u2", second.MessageId));
    }

    [Fact]
    public void Latest_KeepsAPinWhoseMessageIsNotLoaded()
    {
        List<Message> messages = [Pin("p1", Start, actor: null, target: "missing")];

        var pins = new PinStatistics(messages);

        pins.Latest.Should().Be(new PinEvent(Start, null, "missing"));
        pins.Latest!.TargetIn(messages).Should().BeNull();
    }

    [Fact]
    public void ThePinnedFlagAlone_IsNoPin()
    {
        var pinned = TestMessages.Text("10", "u1", Start);
        pinned.IsPinned = true;

        var pins = new PinStatistics([pinned]);

        pins.PinsCount.Should().Be(0);
        pins.Latest.Should().BeNull();
    }

    private static Message Pin(string id, DateTime date, string? actor, string target) => new()
    {
        MessageId = id,
        Date = date,
        ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.Pinned, ActorUserId = actor, TargetMessageId = target },
    };
}
