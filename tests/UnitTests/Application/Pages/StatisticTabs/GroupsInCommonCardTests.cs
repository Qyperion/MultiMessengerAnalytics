using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class GroupsInCommonCardTests
{
    [Fact]
    public async Task GroupsOfOneName_CarryTheNumbersTheyHaveOnTheGlobalPage()
    {
        // Arrange — the busiest "Crew" is no group of Bob's, so his two are the second and the third.
        await using var host = new TabRenderHost(new ScopedAppState());
        ChatSummary[] groups = [Crew("busiest", 300, "ann"), Crew("second", 200, "bob"), Crew("third", 100, "bob")];
        foreach (var group in groups)
            await host.Summaries.Upsert(group, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc), TestContext.Current.CancellationToken);

        // Act
        var markup = await host.RenderAsync(
            typeof(GroupsInCommonCard), new Dictionary<string, object> { [nameof(GroupsInCommonCard.PersonId)] = "bob" }, []);

        // Assert
        markup.Should().Contain(">Crew 2</a>").And.Contain(">Crew 3</a>").And.NotContain(">Crew</a>");
    }

    private static ChatSummary Crew(string id, int messages, string author) => Summaries.Chat(id, messages, DialogKind.Group) with
    {
        Name = "Crew",
        Authors = [new ChatSummaryAuthor { Id = author, Name = author, MessagesCount = messages }],
    };
}
