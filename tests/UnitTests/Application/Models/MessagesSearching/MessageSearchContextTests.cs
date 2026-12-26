using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.MessagesSearching;

public class MessageSearchContextTests
{
    private const int PageSize = StatisticsDisplayConstants.Messages.PageSize;
    private static readonly DateTime Start = new(2023, 1, 17, 10, 0, 0);

    [Fact]
    public void SearchResults_TurnToPageOf_ShowsThePageHoldingThatHit()
    {
        // Arrange
        var results = new SearchResults(PageSize);
        results.Show(Hits(60));

        // Act
        results.TurnToPageOf(PageSize + 4);

        // Assert
        results.PageIndex.Should().Be(2);
        results.Page.First().Should().BeSameAs(results.Ordered[PageSize]);
    }

    [Fact]
    public void SearchResults_Clear_ForgetsTheSearch()
    {
        // Arrange
        var results = new SearchResults(PageSize);
        results.Show(Hits(30));
        results.TurnToPageOf(29);

        // Act
        results.Clear();

        // Assert
        results.Performed.Should().BeFalse();
        results.Total.Should().Be(0);
        results.PageIndex.Should().Be(1);
        results.Page.Should().BeEmpty();
    }

    [Fact]
    public void InContext_OpensThePanelOnTheHit_WithTheSenderAndTheMatch()
    {
        // Arrange
        var tab = SearchProbe.Of(Conversation(30));
        tab.SearchText("hit");
        var hit = tab.Text.Page[2];

        // Act
        tab.ShowText(hit);

        // Assert
        tab.Target!.MessageId.Should().Be(hit.Source.MessageId);
        tab.Target.Title.Should().StartWith("Bob · ");
        tab.Target.Highlight.Should().BeSameAs(hit.Highlightings);
        tab.MatchNumber.Should().Be(3);
        tab.MatchCount.Should().Be(30);
        tab.HighlightedIn(tab.Text).Should().BeSameAs(hit);
        tab.HighlightedIn(tab.Media).Should().BeNull();
    }

    [Fact]
    public void Next_PastTheLastHitOfAPage_TurnsTheTableToTheNextPage_AndPreviousTurnsBack()
    {
        // Arrange
        var tab = SearchProbe.Of(Conversation(60));
        tab.SearchText("hit");
        tab.ShowText(tab.Text.Page[PageSize - 1]);

        // Act
        tab.Next();

        // Assert
        tab.MatchNumber.Should().Be(PageSize + 1);
        tab.Text.PageIndex.Should().Be(2);
        tab.HighlightedIn(tab.Text).Should().BeSameAs(tab.Text.Page[0]);

        // Act
        tab.Previous();

        // Assert
        tab.MatchNumber.Should().Be(PageSize);
        tab.Text.PageIndex.Should().Be(1);
    }

    [Fact]
    public void Previous_OnTheFirstHit_AndNext_OnTheLast_StayPut()
    {
        // Arrange
        var tab = SearchProbe.Of(Conversation(3));
        tab.SearchText("hit");
        tab.ShowText(tab.Text.Ordered[0]);

        // Act
        tab.Previous();

        // Assert
        tab.MatchNumber.Should().Be(1);

        // Act
        tab.ShowText(tab.Text.Ordered[2]);
        tab.Next();

        // Assert
        tab.MatchNumber.Should().Be(3);
    }

    [Fact]
    public void ThePanel_Closes_OnANewSearch_AReset_AndASwitchOfTheInnerTab()
    {
        // Arrange
        var tab = SearchProbe.Of(Conversation(5));
        tab.SearchText("hit");

        // Act & Assert
        tab.ShowText(tab.Text.Page[0]);
        tab.SearchText("hit");
        tab.Target.Should().BeNull();

        tab.ShowText(tab.Text.Page[0]);
        tab.ResetText();
        tab.Target.Should().BeNull();

        tab.SearchText("hit");
        tab.ShowText(tab.Text.Page[0]);
        tab.SwitchInnerTab();
        tab.Target.Should().BeNull();
        tab.MatchCount.Should().Be(0);
    }

    [Fact]
    public void ThePanel_ClosesWhenThePageShowsAnotherTab_AndTheResultsStay()
    {
        // Arrange
        var tab = SearchProbe.Of(Conversation(5));
        tab.SearchText("hit");
        tab.ShowText(tab.Text.Page[1]);

        // Act
        tab.FlipThePageToAnotherTab();

        // Assert
        tab.Target.Should().BeNull();
        tab.Text.Total.Should().Be(5);
    }

    [Fact]
    public void AnInvalidRegex_ClearsTheResults_AndTheNextSearchWorks()
    {
        // Arrange
        var tab = SearchProbe.Of(Conversation(5));
        tab.SearchText("hit");

        // Act
        var act = () => tab.SearchRegex("(hit|number");

        // Assert
        act.Should().NotThrow();
        tab.Text.Performed.Should().BeFalse();
        tab.Text.Total.Should().Be(0);

        // Act
        tab.SearchRegex("hit|hello");

        // Assert
        tab.Text.Total.Should().Be(6);
    }

    [Fact]
    public void ContextSource_PutsTheOwnersMessagesOnTheRight_OnlyInAPrivateChat()
    {
        // Arrange
        var source = ConversationSource.Of(Conversation(2), None, "a", withinPeriod: false, None);
        var mine = new Message { FromId = "a" };
        var theirs = new Message { FromId = "b" };

        // Act & Assert
        source.IsOwn(mine).Should().BeTrue();
        source.IsOwn(theirs).Should().BeFalse();
        source.NameOf("b").Should().Be("Bob");
        source.NameOf("stranger").Should().Be("stranger");
        (source with { IsGroup = true }).IsOwn(mine).Should().BeFalse();
    }

    [Fact]
    public void ContextSource_WithAnOwnerOfNoId_PutsNoMessageOnTheRight_NotEvenAServiceOne()
    {
        // Arrange
        var source = ConversationSource.Of(Conversation(2), None, string.Empty, withinPeriod: false, None);

        // Act & Assert
        source.IsOwn(new Message { FromId = string.Empty }).Should().BeFalse();
    }

    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();

    private static List<MessageViewModel> Hits(int count) =>
        Enumerable.Range(1, count)
            .Select(id => new MessageViewModel(new Message { MessageId = id.ToString(CultureInfo.InvariantCulture), Date = Start.AddMinutes(id) }, "Bob"))
            .ToList();

    private static DialogAnalysisResult Conversation(int hits)
    {
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "Ann" },
            new() { Id = "b", FirstName = "Bob" },
        };
        var messages = Enumerable.Range(1, hits)
            .Select(id => new Message
            {
                MessageId = id.ToString(CultureInfo.InvariantCulture),
                FromId = "b",
                Date = Start.AddMinutes(id),
                Text = $"hit number {id}",
            })
            .Append(new Message { MessageId = "1000", FromId = "a", Date = Start, Text = "hello" })
            .ToList();
        return Analyses.PrivateChat("p", "Private", messages, users);
    }

    private sealed class SearchProbe : MessagesSearchingTabComponent
    {
        public SearchProbe() => AppState = new ScopedAppState();

        public static SearchProbe Of(DialogAnalysisResult statistics)
        {
            var probe = new SearchProbe { Statistics = statistics };
            probe.OnParametersSet();
            return probe;
        }

        private MessageSearchTabsProbe Tabs =>
            MessageSearchTabsProbe.Over(Search, Statistics.Messages, Statistics.Configuration, ToView, ContextSource);

        public SearchResults Text => Search.TextResults;
        public SearchResults Media => Search.MediaResults;
        public ConversationTarget? Target => Search.ContextPanel.Target;
        public int MatchNumber => Search.ContextPanel.MatchNumber;
        public int MatchCount => Search.ContextPanel.MatchCount;

        public void SearchText(string text)
        {
            Search.TextSearchOptions.Text = text;
            Tabs.FinishTextSearch();
        }

        public void SearchRegex(string pattern)
        {
            Search.TextSearchOptions.UseRegularExpressions = true;
            SearchText(pattern);
        }

        public void ResetText() => Search.ResetText();
        public void ShowText(MessageViewModel message) => Search.ShowTextContext(message);
        public void Next() => Search.ContextPanel.Next();
        public void Previous() => Search.ContextPanel.Previous();
        public void SwitchInnerTab() => Tabs.SwitchInnerTab();

        public void FlipThePageToAnotherTab()
        {
            var flips = new StatTabFlips();
            PageTabFlips = flips;
            OnParametersSet();
            flips.Notify();
        }

        public MessageViewModel? HighlightedIn(SearchResults results) => Search.ContextPanel.MessageIn(results);
    }
}
