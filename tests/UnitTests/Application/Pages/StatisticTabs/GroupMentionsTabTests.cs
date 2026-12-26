using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class GroupMentionsTabTests
{
    [Fact]
    public void GroupWithMentions_ProjectsMentionLeaderboard()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.HasMentions.Should().BeTrue("the fixture injects resolvable @mentions");
        tab.Mentions.HasRows.Should().BeTrue();
        tab.Mentions.ColumnTitles.Should().Equal("Mentions received", "Mentions sent");
        tab.Mentions.NamedRows.Select(row => row.BarValue).Should().BeInDescendingOrder();
    }

    [Fact]
    public void AMemberWhoOnlyMentions_StandsInTheTable_SoBothColumnsAddUpToEveryMention()
    {
        // Arrange — Oksana and Petro mention Maksym; nobody mentions them.
        User[] users =
        [
            new() { Id = "1", FirstName = "Oksana", Username = "oksana" },
            new() { Id = "2", FirstName = "Maksym", Username = "maksym" },
            new() { Id = "3", FirstName = "Petro", Username = "petro" },
        ];
        var start = new DateTime(2024, 3, 4, 10, 0, 0);
        string[] texts = ["@maksym ready?", "yes", "@maksym look", "@maksym and now", "ok"];
        string[] authors = ["1", "2", "3", "1", "2"];
        var messages = texts.Select((text, index) => new Message
        {
            MessageId = (index + 1).ToString(CultureInfo.InvariantCulture),
            FromId = authors[index],
            Date = start.AddMinutes(index),
            Text = text,
        }).ToList();
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var breakdown = new TestTab(stats).Mentions;

        // Assert
        var rows = breakdown.NamedRows.Concat(breakdown.TailRows).ToList();
        rows.Select(row => row.UserId).Should().BeEquivalentTo(["1", "2", "3"]);
        rows.Sum(row => int.Parse(row.Cells[0], CultureInfo.InvariantCulture)).Should().Be(3);
        rows.Sum(row => int.Parse(row.Cells[1], CultureInfo.InvariantCulture)).Should().Be(3);
    }

    [Fact]
    public void GroupWithMentions_DrawsTheMentionNetworkOverNamedAndWeightedMembers()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.Edges.Should().NotBeEmpty();
        var endpoints = tab.Edges.SelectMany(edge => new[] { edge.FromUserId, edge.ToUserId }).Distinct().ToList();
        tab.Names.Keys.Should().Contain(endpoints);
        tab.Weights.Keys.Should().Contain(endpoints);
    }

    [Fact]
    public void GroupWithoutMentions_HasNoMentionEdges()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14));

        // Assert
        tab.HasMentions.Should().BeFalse();
        tab.Edges.Should().BeEmpty();
    }

    private sealed class TestTab : GroupMentionsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public bool HasMentions => HasMentionEdges;
        public GroupBreakdown Mentions => MentionBreakdown;
        public IReadOnlyList<InteractionEdge> Edges => MentionEdges;
        public IReadOnlyDictionary<string, string> Names => MemberNamesById;
        public IReadOnlyDictionary<string, int> Weights => MessagesCountByMemberId;
    }
}
