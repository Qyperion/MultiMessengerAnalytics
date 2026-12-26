using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;
using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class MessagesTableComponentTests
{
    [Fact]
    public void FoundCaption_CountsMessages_ByDefault()
    {
        // Arrange
        var table = TableProbe.Finding(763);

        // Act & Assert
        table.Caption.Should().Be("763 messages found");
    }

    [Fact]
    public void SenderColumn_IsShownAsSender_ByDefault()
    {
        // Arrange & Act
        var table = new TableProbe();

        // Assert
        table.ShowsSender.Should().BeTrue();
        table.SenderTitle.Should().Be("Sender");
    }

    [Fact]
    public void FoundCaption_CountsCalls_ForTheCallSearch()
    {
        // Arrange
        var table = TableProbe.Finding(47, itemNoun: SearchNoun.Call.Singular);

        // Act & Assert
        table.Caption.Should().Be("47 calls found");
    }

    [Theory]
    [InlineData(763, "763 posts found")]
    [InlineData(1, "1 post found")]
    public void FoundCaption_UsesTheItemNoun_InSingularAndPlural(int total, string expected)
    {
        // Arrange
        var table = TableProbe.Finding(total, itemNoun: "post");

        // Act & Assert
        table.Caption.Should().Be(expected);
    }

    [Fact]
    public void ToggleExpanded_OpensAndClosesOneRow()
    {
        // Arrange
        var hits = Hits(2);
        var table = TableProbe.Showing(hits);

        // Act
        table.Toggle(hits[0]);

        // Assert
        table.Expanded(hits[0]).Should().BeTrue();
        table.Expanded(hits[1]).Should().BeFalse();
        table.Label(hits[0]).Should().Be("Show less");
        table.Toggle(hits[0]);
        table.Expanded(hits[0]).Should().BeFalse();
        table.Label(hits[0]).Should().Be("Show more");
    }

    [Fact]
    public void ExpandedRow_StaysOpenOnItsPage_AndClosesOnceItLeavesIt()
    {
        // Arrange
        var hits = Hits(3);
        var table = TableProbe.Showing(hits[..2]);
        table.Toggle(hits[0]);

        // Act
        table.Show(hits[..2]);
        bool openOnItsPage = table.Expanded(hits[0]);
        table.Show(hits[2..]);
        table.Show(hits[..2]);

        // Assert
        openOnItsPage.Should().BeTrue();
        table.Expanded(hits[0]).Should().BeFalse();
    }

    [Fact]
    public async Task MediaSize_IsADash_ForMediaWithoutOne()
    {
        // Arrange
        List<MessageViewModel> hits =
        [
            new(new Message { MessageId = "1", Media = new Media { Type = MediaType.Poll } }, "Bob"),
            new(new Message { MessageId = "2", Media = new Media { Type = MediaType.Photo, Size = 2048 } }, "Bob"),
        ];
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var markup = WebUtility.HtmlDecode(await host.RenderAsync(typeof(MessagesTable), new Dictionary<string, object>
        {
            [nameof(MessagesTableComponent.Kind)] = MessagesTableKind.Media,
            [nameof(MessagesTableComponent.Messages)] = hits,
            [nameof(MessagesTableComponent.Total)] = hits.Count,
        }, []));

        // Assert
        markup.Should().Contain(((ByteSize)2048).ToString()).And.Contain("—").And.NotContain("0 B");
    }

    private static List<MessageViewModel> Hits(int count) =>
        Enumerable.Range(1, count)
            .Select(id => new MessageViewModel(new Message { MessageId = id.ToString(CultureInfo.InvariantCulture), Text = "same text" }, "Bob"))
            .ToList();

    private sealed class TableProbe : MessagesTableComponent
    {
        public static TableProbe Finding(int total, string itemNoun = "message") => new() { Total = total, ItemNoun = itemNoun };

        public static TableProbe Showing(List<MessageViewModel> page)
        {
            var probe = new TableProbe();
            probe.Show(page);
            return probe;
        }

        public string Caption => FoundCaption;

        public void Show(List<MessageViewModel> page)
        {
            Messages = page;
            OnParametersSet();
        }

        public void Toggle(MessageViewModel message) => ToggleExpanded(message);

        public bool Expanded(MessageViewModel message) => IsExpanded(message);

        public string Label(MessageViewModel message) => ToggleLabel(IsExpanded(message));
    }
}
