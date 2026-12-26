using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Xunit;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalStatisticsUrlStateTests
{
    private static readonly IReadOnlyList<StatTabDefinition> Tabs =
    [
        new("overview", "Overview", Fas.Calculator, null, []),
        new("aggregates", "Aggregates", Fas.Calculator, null,
        [
            new("counts", "Counts", Fas.Calculator, null, []),
            new("media", "Media", Fas.Calculator, null, []),
        ]),
    ];

    [Theory]
    [InlineData("?scope=groups", DialogKind.Group)]
    [InlineData("?scope=GROUPS", DialogKind.Group)]
    [InlineData("?scope=private", DialogKind.Private)]
    [InlineData("?scope=channels", DialogKind.Private)]
    [InlineData("", DialogKind.Private)]
    public void Parse_ReadsTheScope_FallingBackToPrivateChats(string query, DialogKind expected)
    {
        // Act
        var state = Parse(query);

        // Assert
        state.Scope.Should().Be(expected);
    }

    [Fact]
    public void Parse_ReadsTheTabAndTheSubTabAsRequested()
    {
        // Act
        var state = Parse("?scope=private&tab=aggregates&sub=MEDIA");

        // Assert
        state.TabKey.Should().Be("aggregates");
        state.SubTabKey.Should().Be("MEDIA", "the page resolves a sub-tab against its parent's children");
    }

    [Theory]
    [InlineData("?tab=records&sub=media")]
    [InlineData("?tab=&sub=media")]
    [InlineData("?sub=media")]
    public void Parse_LeavesAnUnknownOrMissingTabToTheDefault_AndDropsItsSubTab(string query)
    {
        // Act
        var state = Parse(query);

        // Assert
        state.TabKey.Should().BeNull();
        state.SubTabKey.Should().BeNull();
    }

    [Fact]
    public void Parse_KeepsTheChatColumnsTheScopeOffers_InTableOrder()
    {
        // Arrange
        var groupOnly = ChatTableColumns.OfferedIn(isGroup: true)
            .Select(column => column.Key)
            .Except(ChatTableColumns.OfferedIn(isGroup: false).Select(column => column.Key))
            .First();
        var privateColumns = ChatTableColumns.OfferedIn(isGroup: false).Select(column => column.Key).Take(2).ToList();

        // Act
        var state = Parse($"?scope=private&cols={groupOnly},{privateColumns[1]},{privateColumns[0]}");

        // Assert
        state.ColumnKeys.Should().Equal(privateColumns);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parse_TheScopesDefaultColumns_AreNoSelection(bool isGroup)
    {
        // Arrange
        var scope = isGroup ? "groups" : "private";

        // Act
        var state = Parse($"?scope={scope}&cols={ChatTableColumns.ToQueryValue(ChatTableColumns.DefaultKeys(isGroup))}");

        // Assert
        state.ColumnKeys.Should().BeNull();
    }

    [Fact]
    public void Parse_AnEmptyColumnsValue_IsTheChatColumnAlone()
    {
        // Act
        var state = Parse("?scope=private&cols=");

        // Assert
        state.ColumnKeys.Should().BeEmpty();
    }

    [Fact]
    public void Parse_ReadsTheComparedChats_EachOnce()
    {
        // Act
        var state = Parse("?scope=private&cmp=0:11,0:22,0:11");

        // Assert
        state.CompareKeys.Should().Equal("0:11", "0:22");
    }

    [Fact]
    public void ToUrl_WritesEveryPartThatIsSet_InOneOrder()
    {
        // Arrange
        var state = new GlobalStatisticsUrlState(DialogKind.Group, "aggregates", "media", ["a", "b"], ["1:5", "1:6"]);

        // Act
        var url = state.ToUrl();

        // Assert
        url.Should().Be($"{AppRoutes.GlobalStatistics}?scope=groups&tab=aggregates&sub=media&cols=a,b&cmp=1:5,1:6");
    }

    [Fact]
    public void ToUrl_LeavesOutTheDefaults()
    {
        // Act
        var url = new GlobalStatisticsUrlState(DialogKind.Private, "records").ToUrl();

        // Assert
        url.Should().Be($"{AppRoutes.GlobalStatistics}?scope=private&tab=records");
    }

    [Fact]
    public void ToUrl_AnEmptyColumnSelection_StaysInTheAddress()
    {
        // Act
        var url = new GlobalStatisticsUrlState(DialogKind.Private, "chats", ColumnKeys: []).ToUrl();

        // Assert
        url.Should().EndWith("&cols=");
    }

    [Fact]
    public void ParseOfToUrl_GivesTheSameView()
    {
        // Arrange
        var state = new GlobalStatisticsUrlState(DialogKind.Group, "aggregates", "media", null, ["1:5", "1:6"]);

        // Act
        var parsed = Parse(state.ToUrl()[AppRoutes.GlobalStatistics.Length..]);

        // Assert
        parsed.Should().BeEquivalentTo(state);
    }

    private static GlobalStatisticsUrlState Parse(string query) =>
        GlobalStatisticsUrlState.Parse($"http://localhost{AppRoutes.GlobalStatistics}{query}", Tabs);
}
