using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Net;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global.SharedGroupPeopleTests;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalChatsComparisonTabTests
{
    [Fact]
    public async Task SharedGroupsOfOneName_AreNumbered_AsOnTheGroupsPage()
    {
        // Arrange — x wrote more in the smaller of the two.
        await using var host = new TabRenderHost(new ScopedAppState { User = new DtoUser { Id = "me" } });
        foreach (var group in new[] { Group("g1", ("x", 5), ("y", 90)), Group("g2", ("x", 9)) })
            await host.Summaries.Upsert(
                group with { Name = "Crew" }, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc), TestContext.Current.CancellationToken);

        // Act
        var markup = await host.RenderAsync(
            typeof(GlobalChatsComparisonTab),
            new Dictionary<string, object>
            {
                [nameof(GlobalTabBase.Result)] = Summaries.Result(Summaries.Chat("x", 100)),
                [nameof(GlobalChatsComparisonTabComponent.ColumnKeys)] = ChatTableColumns.DefaultKeys(isGroup: false),
                [nameof(GlobalChatsComparisonTabComponent.CompareKeys)] = Array.Empty<string>(),
            },
            []);

        // Assert
        var names = WebUtility.HtmlDecode(markup).Split('\n').Select(line => line.Trim()).Where(line => line.Contains("Crew", StringComparison.Ordinal));
        names.Should().ContainSingle(line => line.Contains("Crew 2 · Crew<", StringComparison.Ordinal));
    }
}
