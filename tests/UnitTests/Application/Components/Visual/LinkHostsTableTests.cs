using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class LinkHostsTableTests
{
    private static readonly DateTime Posted = new(2024, 3, 4, 9, 0, 0);

    [Fact]
    public void AChannelsTable_WithoutSenderNames_HasNoSenderColumn_AndBlankSenders()
    {
        // Arrange
        var host = Host("u1");
        var table = TableProbe.Showing([host], senderNames: null);

        // Act & Assert
        table.Sender.Should().BeFalse();
        table.Links(host).Should().Equal(new LinkRow(0, Posted, string.Empty, "https://example.com/a"));
    }

    [Fact]
    public void AChatsTable_NamesTheSenders_AndKeepsAHostsLinksWhileItShowsTheSameHosts()
    {
        // Arrange
        var host = Host("u1");
        IReadOnlyList<LinkHostAggregate> hosts = [host];
        var names = new Dictionary<string, string> { ["u1"] = "Alice" };
        var table = TableProbe.Showing(hosts, names);

        // Act
        var first = table.Links(host);
        table.Show(hosts, names);
        var again = table.Links(host);
        table.Show(hosts, new Dictionary<string, string> { ["u1"] = "Alicia" });
        var renamed = table.Links(host);

        // Assert
        table.Sender.Should().BeTrue();
        first.Should().Equal(new LinkRow(0, Posted, "Alice", "https://example.com/a"));
        again.Should().BeSameAs(first);
        renamed.Should().Equal(new LinkRow(0, Posted, "Alicia", "https://example.com/a"));
    }

    [Fact]
    public void ALinkPostedTwiceInOnePost_StaysTwoRows_ToldApartByTheirPlace()
    {
        // Arrange
        var host = new LinkHostAggregate("example.com", [Link("u1", "a"), Link("u1", "a"), Link("u1", "b")]);

        // Act
        var rows = TableProbe.Showing([host], senderNames: null).Links(host);

        // Assert
        rows.Select(row => row.Url).Should().Equal("https://example.com/a", "https://example.com/a", "https://example.com/b");
        rows.Should().HaveCount(host.LinksCount);
        rows.Select(row => row.Index).Should().OnlyHaveUniqueItems();
    }

    private static LinkHostAggregate Host(string fromId) =>
        new("example.com", [Link(fromId, "a")]);

    private static LinkInfo Link(string fromId, string page) =>
        new($"https://example.com/{page}", "example.com") { MessageDate = Posted, FromId = fromId };

    private sealed class TableProbe : LinkHostsTableComponent
    {
        public static TableProbe Showing(IReadOnlyList<LinkHostAggregate> hosts, IReadOnlyDictionary<string, string>? senderNames)
        {
            var probe = new TableProbe();
            probe.Show(hosts, senderNames);
            return probe;
        }

        public bool Sender => ShowsSender;

        public void Show(IReadOnlyList<LinkHostAggregate> hosts, IReadOnlyDictionary<string, string>? senderNames)
        {
            Hosts = hosts;
            SenderNames = senderNames;
            OnParametersSet();
        }

        public IReadOnlyList<LinkRow> Links(LinkHostAggregate host) => LinksOf(host);
    }
}
