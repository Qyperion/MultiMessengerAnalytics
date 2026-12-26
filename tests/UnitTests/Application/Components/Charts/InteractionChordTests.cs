using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class InteractionChordTests
{
    [Fact]
    public void OfAnUndirectedNetwork_WritesOneShadedRibbonPerPair()
    {
        // Arrange
        InteractionEdge[] pairs = [new("u1", "u2", 5), new("u1", "u3", 2)];

        // Act
        var series = Write(new ChordProbe(Drawable(pairs), InteractionNetworkScope.TopMembers, undirected: true).Options).GetProperty("series");

        // Assert
        series.GetProperty("links").GetArrayLength().Should().Be(InteractionChordComponent.MinRibbons);
        series.GetProperty("links")[0].GetProperty("tooltip").GetProperty("formatter").GetString().Should().Be("User1 ⇄ User2: <b>5 replies</b>");
        series.GetProperty("lineStyle").GetProperty("color").GetString().Should().Be("gradient");
    }

    [Fact]
    public void OfAnUndirectedNetwork_CountsEveryPairOfAMemberInTheArcTooltip()
    {
        // Arrange — u1 is in both pairs, whichever end of the pair it stands at.
        InteractionEdge[] pairs = [new("u1", "u2", 5), new("u3", "u1", 2)];

        // Act
        var arcs = Write(new ChordProbe(Drawable(pairs), InteractionNetworkScope.TopMembers, undirected: true).Options)
            .GetProperty("series").GetProperty("data");

        // Assert
        arcs.EnumerateArray().Take(3).Select(arc => arc.GetProperty("tooltip").GetProperty("formatter").GetString()).Should().Equal(
            "<b>User1</b><br/>7 replies with 2 members",
            "<b>User2</b><br/>5 replies with 1 member",
            "<b>User3</b><br/>2 replies with 1 member");
    }

    [Fact]
    public void OfTheTopMembersOfAnUndirectedNetwork_CountsOnlyThePairsAmongThem()
    {
        // Arrange — twenty members, the earlier the busier, each paired only with the next one.
        var pairs = Enumerable.Range(1, 19).Select(index => new InteractionEdge($"m{index:00}", $"m{index + 1:00}", 3)).ToArray();
        var weights = Enumerable.Range(1, 20).ToDictionary(index => $"m{index:00}", index => 100 - index);

        // Act
        var arcs = Write(new ChordProbe(pairs, InteractionNetworkScope.TopMembers, weights: weights, undirected: true).Options)
            .GetProperty("series").GetProperty("data");

        // Assert — the last member shown lost its pair with the first one left out.
        arcs[1].GetProperty("tooltip").GetProperty("formatter").GetString()
            .Should().EndWith("<br/>6 replies with 2 members among the members shown");
        arcs[StatisticsDisplayConstants.Interactions.GraphTopMembers - 1].GetProperty("tooltip").GetProperty("formatter").GetString()
            .Should().EndWith("<br/>3 replies with 1 member among the members shown");
    }

    [Fact]
    public void WritesAnArcPerLinkedMemberAndARibbonPerDirection()
    {
        // Arrange — u1 and u2 answer each other, u3 is only answered.
        InteractionEdge[] edges = [new("u1", "u2", 5), new("u2", "u1", 3), new("u2", "u3", 2)];

        // Act
        var series = Write(new ChordProbe(Drawable(edges), InteractionNetworkScope.TopMembers).Options).GetProperty("series");

        // Assert
        series.GetProperty("type").GetString().Should().Be("chord");
        series.GetProperty("data").EnumerateArray().Take(3).Select(arc => arc.GetProperty("id").GetString())
            .Should().Equal("u1", "u2", "u3");
        series.GetProperty("links").EnumerateArray().Take(3)
            .Select(ribbon => (ribbon.GetProperty("source").GetString(), ribbon.GetProperty("target").GetString(), ribbon.GetProperty("value").GetInt32()))
            .Should().Equal(("u1", "u2", 5), ("u2", "u1", 3), ("u2", "u3", 2));
        series.GetProperty("links")[0].GetProperty("tooltip").GetProperty("formatter").GetString().Should().Be("User1 → User2: <b>5 replies</b>");
        series.GetProperty("lineStyle").GetProperty("color").GetString().Should().Be("source");
    }

    [Fact]
    public void OfManyMembers_KeepsTheArcsInTheOrderOfTheirCounts_AndLeavesThemMostOfTheRing()
    {
        // Arrange — one member writes to ninety-nine, to each less than to the one before: most arcs would be too small to see.
        var edges = Enumerable.Range(1, 99).Select(index => new InteractionEdge("m001", $"m{index + 1:000}", 100_000 / (index * index))).ToArray();
        var weights = Enumerable.Range(1, 100).ToDictionary(index => $"m{index:000}", index => 1000 - index);

        // Act
        var series = Write(new ChordProbe(edges, InteractionNetworkScope.AllMembers, weights: weights).Options).GetProperty("series");

        // Assert
        var values = series.GetProperty("data").EnumerateArray().Select(arc => arc.GetProperty("value").GetDouble()).ToList();
        values.Should().HaveCount(100).And.BeInDescendingOrder();
        values[^1].Should().BeGreaterThan(values.Sum() / 360 / 2, "the smallest arc is still seen");
        series.TryGetProperty("minAngle", out _).Should().BeFalse("ECharts takes what the small arcs lack from the busiest members'");
        (series.GetProperty("padAngle").GetDouble() * values.Count).Should().BeLessThanOrEqualTo(90);
    }

    [Fact]
    public void NamesWhatAMemberSentAndReceivedInTheArcTooltip()
    {
        // Arrange
        InteractionEdge[] edges = [new("u1", "u2", 5), new("u2", "u1", 3), new("u2", "u3", 2)];

        // Act
        var arcs = Write(new ChordProbe(Drawable(edges), InteractionNetworkScope.TopMembers).Options).GetProperty("series").GetProperty("data");

        // Assert
        arcs[1].GetProperty("tooltip").GetProperty("formatter").GetString()
            .Should().Be("<b>User2</b><br/>5 replies sent · 5 received");
    }

    [Fact]
    public void OfReactions_SaysAMemberGaveThemInTheArcTooltip()
    {
        // Arrange
        InteractionEdge[] edges = [new("u1", "u2", 5), new("u2", "u1", 3), new("u2", "u3", 2)];

        // Act
        var arcs = Write(new ChordProbe(Drawable(edges), InteractionNetworkScope.TopMembers, outgoingVerb: "given").Options)
            .GetProperty("series").GetProperty("data");

        // Assert
        arcs[1].GetProperty("tooltip").GetProperty("formatter").GetString()
            .Should().Be("<b>User2</b><br/>5 replies given · 5 received");
    }

    [Fact]
    public void EscapesAMemberNameInTheArcTooltip()
    {
        // Arrange
        var names = new Dictionary<string, string>(ThreeMemberChat.Names) { ["u1"] = "<b>{c}</b>" };

        // Act
        var arcs = Write(new ChordProbe(Drawable(new InteractionEdge("u1", "u2", 1)), InteractionNetworkScope.TopMembers, names).Options)
            .GetProperty("series").GetProperty("data");

        // Assert
        arcs[0].GetProperty("tooltip").GetProperty("formatter").GetString()
            .Should().StartWith("<b>&lt;b&gt;&#123;c&#125;&lt;/b&gt;</b><br/>");
    }

    [Fact]
    public void OfTheTopMembers_DrawsOnlyThemAndTheRibbonsAmongThem()
    {
        // Arrange — twenty members, the earlier the busier, each answering only the next one.
        int topMembers = StatisticsDisplayConstants.Interactions.GraphTopMembers;
        var edges = Enumerable.Range(1, 19).Select(index => new InteractionEdge($"m{index:00}", $"m{index + 1:00}", 1)).ToArray();
        var weights = Enumerable.Range(1, 20).ToDictionary(index => $"m{index:00}", index => 100 - index);

        // Act
        var top = Write(new ChordProbe(edges, InteractionNetworkScope.TopMembers, weights: weights).Options).GetProperty("series");
        var all = Write(new ChordProbe(edges, InteractionNetworkScope.AllMembers, weights: weights).Options).GetProperty("series");

        // Assert
        top.GetProperty("data").GetArrayLength().Should().Be(topMembers);
        top.GetProperty("links").GetArrayLength().Should().Be(topMembers - 1);
        all.GetProperty("data").GetArrayLength().Should().Be(20);
        all.GetProperty("links").GetArrayLength().Should().Be(19);
        Tooltip(top, 1).Should().EndWith(" received among the members shown");
        Tooltip(all, 1).Should().EndWith(" received");

        static string? Tooltip(JsonElement series, int arc) =>
            series.GetProperty("data")[arc].GetProperty("tooltip").GetProperty("formatter").GetString();
    }

    public static TheoryData<InteractionEdge[], string> TooFewEdges => new()
    {
        { [new("u1", "u2", 120), new("u1", "u3", 120), new("u2", "u3", 120)], "3 pairs are too few for a chord; Graph draws them." },
        { [new("u1", "u2", 7), new("u2", "u1", 4)], "1 pair is too few for a chord; Graph draws it." },
    };

    [Theory]
    [MemberData(nameof(TooFewEdges))]
    public void UnderFiveRibbons_DrawsNoChord_AndCountsThePairs_NotWhatTheyShared(InteractionEdge[] edges, string expected)
    {
        // Act
        var probe = new ChordProbe(edges, InteractionNetworkScope.TopMembers);

        // Assert
        probe.Options.Should().BeNull();
        probe.TooFew.Should().Be(expected);
    }

    [Fact]
    public void FromFiveRibbons_DrawsTheChord()
    {
        // Act
        var options = new ChordProbe(Drawable(new InteractionEdge("u1", "u2", 1)), InteractionNetworkScope.TopMembers).Options;

        // Assert
        Write(options).GetProperty("series").GetProperty("links").GetArrayLength().Should().Be(InteractionChordComponent.MinRibbons);
    }

    // A chord is drawn from InteractionChordComponent.MinRibbons ribbons up: members no assertion names fill a small
    // network up to it, each pair after the members it is given, who keep their places.
    private static InteractionEdge[] Drawable(params InteractionEdge[] edges) =>
    [
        .. edges,
        .. Enumerable.Range(1, Math.Max(0, InteractionChordComponent.MinRibbons - edges.Length))
            .Select(index => new InteractionEdge($"x{index}", $"x{index + 1}", 1)),
    ];

    private sealed class ChordProbe : InteractionChordComponent
    {
        public ChordProbe(
            InteractionEdge[] edges,
            InteractionNetworkScope scope,
            IReadOnlyDictionary<string, string>? names = null,
            IReadOnlyDictionary<string, int>? weights = null,
            bool undirected = false,
            string? outgoingVerb = null)
        {
            Undirected = undirected;
            if (outgoingVerb is not null)
                OutgoingVerb = outgoingVerb;
            Network = InteractionNetworkSelection.Of(edges, weights ?? ThreeMemberChat.MessageCounts, scope);
            UserNames = names ?? ThreeMemberChat.Names;
            UserColors = ThreeMemberChat.Colors;
            CountText = count => count == 1 ? "1 reply" : $"{count} replies";
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;

        public string TooFew => TooFewRibbonsText;
    }
}
