using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ContentRoutesViewTests
{
    [Fact]
    public void ARowOfHiddenAuthors_SaysTheyAreHidden_AndANamedSourceDoesNot()
    {
        // Arrange
        var summaries = new[]
        {
            Summaries.Chat("g", kind: DialogKind.Group) with
            {
                OwnerForwardSources =
                [
                    new ChatSummaryForwardSource { Name = "Hidden source", IsHidden = true, Count = 3 },
                    new ChatSummaryForwardSource { Name = "News", Count = 1 },
                ],
            },
        };

        // Act
        var view = new ContentRoutesView(summaries, ownerUserId: "me");

        // Assert
        view.PassedOn.Select(row => (row.Source, row.IsHidden)).Should().Equal(("Hidden source", true), ("News", false));
    }

    [Fact]
    public void ARouteBetweenNamesakes_NumbersThem()
    {
        // Arrange
        ChatSummary Alex(string id, int messages, int daysLater, bool isOwner) => Summaries.Chat(id, messages) with
        {
            Name = "Alex",
            SharedItems = [new ChatSummarySharedItem { Key = 1, Date = Day.AddDays(daysLater), IsOwner = isOwner }],
        };

        // Act
        var view = new ContentRoutesView([Alex("1", 10, 0, isOwner: false), Alex("2", 500, 1, isOwner: true)], ownerUserId: "me");

        // Assert
        view.Routes.Select(route => (route.From.Name, route.To.Name)).Should().Equal(("Alex 2", "Alex"));
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(10, null)]
    [InlineData(12, "Shown: the 10 busiest chats in each list below.")]
    [InlineData(16, "Shown: the 15 busiest pairs and the 10 busiest chats in each list below.")]
    public void TheShownNote_NamesTheCutOnlyWhenRowsAreLeftOut(int pairs, string? expected)
    {
        // Arrange — each item from Ann goes on to a group of its own, one pair per group.
        var summaries = new[]
        {
            Summaries.Chat("ann") with
            {
                SharedItems = [.. Enumerable.Range(1, pairs).Select(key => new ChatSummarySharedItem { Key = key, Date = Day })],
            },
        }.Concat(Enumerable.Range(1, pairs).Select(key => Summaries.Chat($"g{key}", kind: DialogKind.Group) with
        {
            SharedItems = [new ChatSummarySharedItem { Key = key, Date = Day.AddDays(1), IsOwner = true }],
        })).ToList();

        // Act
        var view = new ContentRoutesView(summaries, ownerUserId: "me");

        // Assert
        view.ShownNote.Should().Be(expected);
    }

    private static readonly DateTime Day = new(2024, 5, 1, 12, 0, 0, DateTimeKind.Utc);
}
