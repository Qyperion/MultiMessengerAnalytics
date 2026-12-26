using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;

using Xunit;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class PageTabLinkTests
{
    private static readonly IReadOnlyList<StatTabDefinition> Tabs =
    [
        new("overview", "Overview", Fas.Calculator, typeof(object), []),
        new("text", "Text", Fas.FileWord, null,
        [
            new("words", "Words", Fas.FileWord, typeof(object), []),
            new("wordComparison", "Word comparison", Fas.ScaleBalanced, typeof(object), []),
        ]),
    ];

    [Fact]
    public void ChatTree_ListsEveryTabWithItsSubTabs_AndKeepsThePeriodInEachAddress()
    {
        // Act
        var tree = new StatTabLinks("42", Tabs, AnalysisPeriod.OfYear(2025)).Tree;

        // Assert
        tree.Select(tab => tab.Title).Should().Equal("Overview", "Text");
        tree[0].Url.Should().Be("/dialogs/42/statistics?tab=overview&period=2025");
        tree[0].SubTabs.Should().BeEmpty();
        tree[1].SubTabs.Select(subTab => (subTab.Title, subTab.Url)).Should().Equal(
            ("Words", "/dialogs/42/statistics?tab=text&sub=words&period=2025"),
            ("Word comparison", "/dialogs/42/statistics?tab=text&sub=wordComparison&period=2025"));
    }

    [Fact]
    public void ATabWithSubTabs_LinksToTheTabAlone_SoThePageKeepsTheSubTabLastOpenThere()
    {
        // Act
        var tree = new StatTabLinks("42", Tabs, AnalysisPeriod.AllTime).Tree;

        // Assert
        tree[1].Url.Should().Be("/dialogs/42/statistics?tab=text");
    }

    [Fact]
    public void TakesItsTitlesFromThePage()
    {
        // Act
        var tree = PageTabLink.TreeOf(Tabs, tab => tab.Title.ToUpperInvariant(), (tabKey, subTabKey) => $"{tabKey}/{subTabKey}");

        // Assert
        tree[1].Title.Should().Be("TEXT");
        tree[1].SubTabs[1].Should().Match<PageTabLink>(subTab => subTab.Title == "WORD COMPARISON" && subTab.Url == "text/wordComparison");
        tree[1].Url.Should().Be("text/");
    }
}
