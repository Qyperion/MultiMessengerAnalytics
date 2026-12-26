using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Highlights;

public class ServiceEventStatisticsTests
{
    private static readonly DateTime Start = new(2024, 3, 1, 9, 0, 0);

    [Fact]
    public void ByKind_SummarizesEachKind_MostFrequentFirst()
    {
        var events = new ServiceEventStatistics(
        [
            Event(ServiceEventKind.ThemeChanged, Start, "u1", "🌸"),
            Event(ServiceEventKind.ThemeChanged, Start.AddDays(3), "u2", "🌸"),
            Event(ServiceEventKind.ThemeChanged, Start.AddDays(5), "u2", "🎄"),
            Event(ServiceEventKind.Gift, Start.AddDays(1), "u1", "StarGift"),
        ]);

        events.ByKind.Should().HaveCount(2);
        var theme = events.ByKind[0];
        theme.Kind.Should().Be(ServiceEventKind.ThemeChanged);
        theme.Count.Should().Be(3);
        theme.First.Should().Be(Start);
        theme.Last.Should().Be(Start.AddDays(5));
        theme.TopActorUserId.Should().Be("u2");
        theme.TopActorCount.Should().Be(2);
        theme.Values.Should().Equal("🌸", "🎄");
    }

    [Fact]
    public void ByKind_BreaksATieOfActorsOrValuesOrdinally_NotByFirstEvent()
    {
        var events = new ServiceEventStatistics(
        [
            Event(ServiceEventKind.ThemeChanged, Start, "u2", "🎄"),
            Event(ServiceEventKind.ThemeChanged, Start.AddDays(1), "u1", "🌸"),
        ]);

        var theme = events.ByKind.Should().ContainSingle().Subject;
        theme.TopActorUserId.Should().Be("u1");
        theme.TopActorCount.Should().Be(1);
        theme.Values.Should().Equal("🌸", "🎄");
    }

    [Fact]
    public void ByKind_LeavesPinsAndGroupCallInvitesToTheirOwnPlaces()
    {
        var events = new ServiceEventStatistics(
        [
            Event(ServiceEventKind.Pinned, Start, "u1"),
            Event(ServiceEventKind.GroupCallInvite, Start, "u1"),
            Event(ServiceEventKind.WallpaperChanged, Start, "u1"),
        ]);

        events.ByKind.Select(summary => summary.Kind).Should().Equal(ServiceEventKind.WallpaperChanged);
    }

    private static Message Event(ServiceEventKind kind, DateTime date, string? actor, string? value = null) => new()
    {
        MessageId = date.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + kind,
        Date = date,
        ServiceEvent = new MessageServiceEvent { Kind = kind, ActorUserId = actor, Value = value },
    };
}
