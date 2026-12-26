using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class LinkRowTests
{
    [Fact]
    public void Of_NamesEachLinksSender_AndLeavesAnUnknownAuthorBlank()
    {
        // Arrange
        var monday = new DateTime(2024, 3, 4, 9, 0, 0);
        var tuesday = new DateTime(2024, 3, 5, 21, 30, 0);
        var host = new LinkHostAggregate("example.com",
        [
            new LinkInfo("https://example.com/a", "example.com") { MessageDate = monday, FromId = "u1" },
            new LinkInfo("https://example.com/b", "example.com") { MessageDate = tuesday, FromId = "u9" },
        ]);

        // Act
        var rows = LinkRow.Of(host, new Dictionary<string, string> { ["u1"] = "Alice" });

        // Assert
        rows.Should().Equal(
            new LinkRow(0, monday, "Alice", "https://example.com/a"),
            new LinkRow(1, tuesday, string.Empty, "https://example.com/b"));
    }
}
