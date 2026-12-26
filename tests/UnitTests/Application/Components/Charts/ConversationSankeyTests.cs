using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class ConversationSankeyTests
{
    [Fact]
    public void WritesCloserToReviverLinks()
    {
        // Act
        var json = Write(new SankeyProbe().Options);

        // Assert
        var series = json.GetProperty("series");
        series.GetProperty("type").GetString().Should().Be("sankey");
        series.GetProperty("links").GetArrayLength().Should().BePositive();
    }

    [Fact]
    public void KeepsItsOptionsForTheSameSessions_AndRebuildsThemForOthers()
    {
        // Arrange
        var probe = new SankeyProbe();
        var drawn = probe.Options;

        // Act
        probe.Show(probe.Sessions);
        var repassed = probe.Options;
        probe.Show([]);

        // Assert
        repassed.Should().BeSameAs(drawn);
        probe.Options.Should().BeNull();
    }

    [Fact]
    public void OfAGroup_DrawsTheShownMembersAndOneOthersNodeOnEachSide_KeepingEveryHandOver()
    {
        // Arrange — 36 members writing in turn, each message a session; the bar beside the Sankey shows ten of them.
        var (messages, users) = TextConversation.Build([.. Enumerable.Repeat(2, 36)]);
        var shown = users.Take(10).Select(user => user.Id).ToList();
        var probe = new SankeyProbe(messages, users.ToDictionary(user => user.Id, user => user.FullName), shown);

        // Act
        var series = Write(probe.Options).GetProperty("series");

        // Assert
        var names = series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("name").GetString()).ToList();
        names.Count(name => name!.StartsWith("Closed: ", StringComparison.Ordinal)).Should().Be(11);
        names.Count(name => name!.StartsWith("Revived: ", StringComparison.Ordinal)).Should().Be(11);
        names.Should().Contain(["Closed: Others (26)", "Revived: Others (26)"]);
        series.GetProperty("links").EnumerateArray().Sum(link => link.GetProperty("value").GetInt32()).Should().Be(messages.Count - 1);
    }

    [Fact]
    public void ASideThatFoldsOneMemberAlone_NamesThem_OnTheNodeAndItsLinks()
    {
        // Arrange — Vira and Hlib each close once, and only Vira of the two opens.
        (string Starter, string Closer)[] turns = [("Anna", "Anna"), ("Boris", "Boris"), ("Vira", "Vira"), ("Anna", "Hlib"), ("Boris", "Boris")];
        var sessions = turns
            .Select((turn, index) => new DialogSession
            {
                Index = index,
                Messages =
                [
                    TestMessages.Text($"first{index}", turn.Starter, new DateTime(2024, 1, 1).AddDays(index)),
                    TestMessages.Text($"last{index}", turn.Closer, new DateTime(2024, 1, 1, 1, 0, 0).AddDays(index)),
                ],
            })
            .ToList();
        string[] names = ["Anna", "Boris", "Vira", "Hlib"];
        var probe = new SankeyProbe([], names.ToDictionary(name => name), ["Anna", "Boris"]);

        // Act
        probe.Show(sessions);

        // Assert
        var series = Write(probe.Options).GetProperty("series");
        series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("name").GetString()).Should().Equal(
            "Closed: Anna", "Closed: Boris", "Closed: Others (2)", "Revived: Anna", "Revived: Boris", "Revived: Vira");
        series.GetProperty("data")[5].GetProperty("itemStyle").GetProperty("color").GetString().Should().Be(UserColorsPalette.Others);
        series.GetProperty("links").EnumerateArray()
            .Select(link => (link.GetProperty("source").GetString(), link.GetProperty("target").GetString()))
            .Should().Contain(("Closed: Boris", "Revived: Vira"));
    }

    [Fact]
    public void EachSide_KeepsTheGivenOrder_WithTheRestLast()
    {
        // Arrange — a hand-over from everyone to everyone, so both sides hold all four.
        string[] names = ["Anna", "Boris", "Vira", "Hlib"];
        var messages = names.SelectMany(closer => names.SelectMany(starter => new[] { closer, starter }))
            .Select((name, index) => TestMessages.Text($"m{index}", name, new DateTime(2024, 1, 1).AddDays(index)))
            .ToList();
        var probe = new SankeyProbe(messages, names.ToDictionary(name => name), ["Vira", "Anna"]);

        // Act
        var series = Write(probe.Options).GetProperty("series");

        // Assert
        series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("name").GetString()).Should().Equal(
            "Closed: Vira", "Closed: Anna", "Closed: Others (2)", "Revived: Vira", "Revived: Anna", "Revived: Others (2)");
        series.GetProperty("layoutIterations").GetDouble().Should().Be(0, "ECharts would move the nodes out of this order");
    }

    private sealed class SankeyProbe : ConversationSankeyComponent
    {
        public SankeyProbe()
            : this(ThreeMemberChat.Messages, ThreeMemberChat.Names, [.. ThreeMemberChat.Names.Keys])
        {
        }

        public SankeyProbe(IReadOnlyList<Message> messages, IReadOnlyDictionary<string, string> names, IReadOnlyList<string> shown)
        {
            Sessions = [.. messages.Select((message, index) => new DialogSession { Index = index, Messages = [message] })];
            UserNames = names;
            UserColors = names.Keys.Take(3).ToDictionary(id => id, _ => "#1890ff");
            ShownMemberIds = shown;
            OnParametersSet();
        }

        public void Show(IReadOnlyList<DialogSession> sessions)
        {
            Sessions = sessions;
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
