using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Messages;

public class ChannelMessageContextTests
{
    private const int PageSize = StatisticsDisplayConstants.Messages.PageSize;
    private const string ChannelName = "Dev News";
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void ContextSource_OfAChannel_PutsEveryPostOnTheLeft_InOneNeutralColor()
    {
        // Arrange & Act
        var source = ConversationSource.Of(Channel(hits: 2));

        // Assert
        source.IsChannel.Should().BeTrue();
        source.WithinPeriod.Should().BeFalse();
        source.IsOwn(Post("x", Start, fromId: "42")).Should().BeFalse();
        source.ColorOf("42").Should().Be(SeriesColorsPalette.WholeConversation);
        source.ColorOf(string.Empty).Should().Be(SeriesColorsPalette.WholeConversation);
    }

    [Fact]
    public void Bubble_OfAChannelPost_NamesNoSender_ButCarriesItsSignatureAndViews()
    {
        // Arrange
        var bubble = BubbleProbe.Of(ConversationSource.Of(Channel(hits: 1)));
        var signed = Post("s", Start, text: "signed", views: 12345, fromId: "42", postAuthor: "Jane Doe");

        // Act & Assert
        bubble.ShowsSenderOf(new ConversationItem(signed, IsTarget: false, NewDay: null, Pause: null, SenderChanged: true))
            .Should().BeFalse();
        bubble.Signature(signed).Should().Be("Jane Doe");
        bubble.Signature(Post("u", Start)).Should().BeNull();
        BubbleProbe.Views(signed).Should().Be(NumberFormat.Integer(12345));
        BubbleProbe.Views(new Message()).Should().BeNull();
    }

    [Fact]
    public void ServiceLine_StandsForAnUndescribedServiceMessage_WithItsTime()
    {
        // Arrange
        var bubble = BubbleProbe.Of(ConversationSource.Of(Channel(hits: 1)));
        var created = new Message { MessageId = "1", Date = Start };

        // Act & Assert
        bubble.ServiceLine(created).Should().Be($"Service message · {Start.ToString("t", CultureInfo.CurrentCulture)}");
        bubble.ServiceLine(Post("p", Start, text: "a post")).Should().BeNull();
    }

    [Theory]
    [InlineData(ServiceEventKind.ChatPhotoChanged, null, "Chat photo changed")]
    [InlineData(ServiceEventKind.ThemeChanged, "\U0001F338", "Theme changed")]
    [InlineData(ServiceEventKind.Pinned, null, "Pinned a message")]
    [InlineData(ServiceEventKind.GroupCallInvite, null, "Invited to a group call")]
    [InlineData(ServiceEventKind.Other, "SuggestProfilePhoto", "Suggest profile photo")]
    [InlineData(ServiceEventKind.Other, null, "Service message")]
    public void ServiceLine_NamesAnEventAsTheTableOfEventsDoes(ServiceEventKind kind, string? value, string line)
    {
        // Arrange
        var bubble = BubbleProbe.Of(ConversationSource.Of(Channel(hits: 1)));
        var message = new Message { MessageId = "1", Date = Start, ServiceEvent = new MessageServiceEvent { Kind = kind, Value = value } };

        // Act & Assert
        bubble.ServiceLine(message).Should().Be($"{line} · {Start.ToString("t", CultureInfo.CurrentCulture)}");
    }

    [Fact]
    public void Bubble_InAChat_IgnoresAPostSignature()
    {
        // Arrange
        var chat = new ConversationSource(
            [], new Dictionary<string, string>(), new Dictionary<string, string>(), OwnerId: null, IsGroup: true, WithinPeriod: false);
        var bubble = BubbleProbe.Of(chat);

        // Act & Assert
        bubble.Signature(Post("s", Start, postAuthor: "Jane Doe")).Should().BeNull();
    }

    [Fact]
    public void MissingTarget_IsCalledAPostInAChannel_AndAMessageInAChat()
    {
        // Arrange
        var chat = new ConversationSource(
            [], new Dictionary<string, string>(), new Dictionary<string, string>(), OwnerId: null, IsGroup: false, WithinPeriod: false);

        // Act & Assert
        BubbleProbe.Of(ConversationSource.Of(Channel(hits: 1))).NotLoaded.Should().Be("This post is not in the loaded history.");
        BubbleProbe.Of(chat).NotLoaded.Should().Be("This message is not in the loaded history.");
    }

    [Fact]
    public void InContext_OpensThePanelOnThePost_TitledWithTheChannel_AndStepsThroughTheHits()
    {
        // Arrange
        var tab = SearchProbe.Of(Channel(hits: 60));
        tab.SearchText("hit");
        var hit = tab.Text.Page[PageSize - 1];

        // Act
        tab.ShowText(hit);

        // Assert
        tab.Panel.Target!.MessageId.Should().Be(hit.Source.MessageId);
        tab.Panel.Target.Title.Should().Be($"{ChannelName} · {ConversationLabels.Moment(hit.Date)}");
        tab.Panel.Target.Highlight.Should().BeSameAs(hit.Highlightings);
        tab.Panel.MatchNumber.Should().Be(PageSize);
        tab.Panel.MatchCount.Should().Be(60);
        tab.Panel.MessageIn(tab.Text).Should().BeSameAs(hit);
        tab.Panel.MessageIn(tab.Media).Should().BeNull();

        // Act
        tab.Panel.Next();

        // Assert
        tab.Panel.MatchNumber.Should().Be(PageSize + 1);
        tab.Text.PageIndex.Should().Be(2);
    }

    [Fact]
    public void ThePanel_Closes_OnANewSearch_AReset_ASwitchOfTheInnerTab_AndAnotherChannel()
    {
        // Arrange
        var tab = SearchProbe.Of(Channel(hits: 5));
        tab.SearchText("hit");

        // Act & Assert
        tab.ShowText(tab.Text.Page[0]);
        tab.SearchText("hit");
        tab.Panel.Target.Should().BeNull();

        tab.ShowText(tab.Text.Page[0]);
        tab.ResetText();
        tab.Panel.Target.Should().BeNull();

        tab.SearchText("hit");
        tab.ShowText(tab.Text.Page[0]);
        tab.SwitchInnerTab();
        tab.Panel.Target.Should().BeNull();

        tab.SearchText("hit");
        tab.ShowText(tab.Text.Page[0]);
        tab.Reanalyze(Channel(hits: 5));
        tab.Panel.Target.Should().BeNull();
        tab.Text.Performed.Should().BeFalse();
    }

    [Fact]
    public void ContextSource_StaysTheSame_UntilAnotherAnalysisArrives()
    {
        // Arrange
        var tab = SearchProbe.Of(Channel(hits: 2));
        var first = tab.Source;

        // Act & Assert
        tab.Source.Should().BeSameAs(first, "the panel rebuilds its window on a new source");

        tab.Reanalyze(Channel(hits: 2));
        tab.Source.Should().NotBeSameAs(first);
    }

    [Fact]
    public void Highlights_LinkEachPostRecordToItsPost_AndTheBiggestDayToItsFirstPost()
    {
        // Arrange & Act
        var tab = HighlightsProbe.Of(Highlighted());

        // Assert
        ShouldShow(tab.MostViewedTarget, "viewed", "Most viewed post", Start.AddDays(1));
        ShouldShow(tab.LongestPostTarget, "long", "Longest post", Start.AddDays(2));
        tab.MostViewedLink.Should().NotBeNull();

        var day = tab.BiggestDay;
        day.Should().NotBeNull();
        day!.MessageId.Should().Be("first");
        day.Title.Should().Be($"Biggest day · {ConversationLabels.Moment(Start)}");
        day.Alignment.Should().Be(ScrollAlignment.Start);
        tab.BiggestDayAction.Should().NotBeNull();
    }

    [Fact]
    public void Highlights_APostCardWithoutARecord_HasNoLink()
    {
        // Arrange & Act
        var tab = HighlightsProbe.Of(Highlighted());

        // Assert
        tab.MostCommentedTarget.Should().BeNull();
        tab.MostCommentedLink.Should().BeNull();
    }

    [Fact]
    public void Highlights_ContextPanel_OpensOnALink_AndClosesOnANewAnalysis()
    {
        // Arrange
        var tab = HighlightsProbe.Of(Highlighted());

        // Act
        tab.Show(tab.MostViewedTarget!);
        var opened = tab.Target;
        tab.Reanalyze(Highlighted());

        // Assert
        opened!.MessageId.Should().Be("viewed");
        tab.Target.Should().BeNull("another channel may not hold the post the panel showed");
    }

    [Fact]
    public void Highlights_ContextPanel_ClosesWhenThePageShowsAnotherTab()
    {
        // Arrange
        var tab = HighlightsProbe.Of(Highlighted());
        var flips = new StatTabFlips();
        tab.PageTabFlips = flips;
        tab.Reanalyze(tab.Statistics);
        tab.Show(tab.MostViewedTarget!);

        // Act
        flips.Notify();

        // Assert
        tab.Target.Should().BeNull();
    }

    [Fact]
    public void Highlights_PostRecords_CarryTheirUnit_CompactingOnlyTheAudienceCounts()
    {
        // Arrange
        var statistics = new ChannelAnalysisResult("chan1", ChannelName,
        [
            Post("viewed", Start, text: "the hit", views: 5000),
            Post("long", Start.AddDays(1), text: new string('a', 1500), views: 30),
        ], new StatisticsConfiguration());

        // Act
        var tab = HighlightsProbe.Of(statistics);

        // Assert
        tab.MostViewedValue.Should().Be($"{NumberFormat.Compact(5000)} views");
        tab.MostViewedCaption.Should().Be(Start.ToString("d", CultureInfo.CurrentCulture));
        tab.LongestPostValue.Should().Be($"{NumberFormat.Integer(1500)} chars");
    }

    [Fact]
    public void SearchHits_NameThePostSignature_AndHaveSendersOnlyWhenOneIsSigned()
    {
        // Arrange
        var tab = SearchProbe.Of(new ChannelAnalysisResult("chan1", ChannelName,
        [
            Post("signed", Start, text: "signed hit", views: 10, fromId: "42", postAuthor: "Jane Doe"),
            Post("unsigned", Start.AddMinutes(1), text: "unsigned hit", views: 10),
        ], new StatisticsConfiguration()));

        // Act
        tab.SearchText("hit");

        // Assert
        tab.Text.Ordered.Select(hit => hit.SenderName).Should().Equal("Jane Doe", null);
        tab.Text.HasSenders.Should().BeTrue();

        // Act
        tab.SearchText("unsigned");

        // Assert
        tab.Text.HasSenders.Should().BeFalse();

        // Act
        tab.SearchText("signed hit");
        tab.ResetText();

        // Assert
        tab.Text.HasSenders.Should().BeFalse();
    }

    [Fact]
    public void AnInvalidRegex_ClearsTheResults_AndTheNextSearchWorks()
    {
        // Arrange
        var tab = SearchProbe.Of(Channel(hits: 5));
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

    private static void ShouldShow(ConversationTarget? target, string messageId, string heading, DateTime sent)
    {
        target.Should().NotBeNull();
        target!.MessageId.Should().Be(messageId);
        target.Title.Should().Be($"{heading} · {ConversationLabels.Moment(sent)}");
        target.Alignment.Should().Be(ScrollAlignment.Center);
    }

    private static ChannelAnalysisResult Channel(int hits) =>
        new("chan1", ChannelName, Enumerable.Range(1, hits)
            .Select(id => Post(id.ToString(CultureInfo.InvariantCulture), Start.AddMinutes(id), text: $"hit number {id}", views: 100))
            .Append(Post("1000", Start, text: "hello", views: 10))
            .ToList(), new StatisticsConfiguration());

    // Two posts on the first day make it the biggest; no post carries a comment count.
    private static ChannelAnalysisResult Highlighted() =>
        new("chan1", ChannelName,
        [
            Post("first", Start, text: "good morning", views: 10),
            Post("second", Start.AddHours(1), text: "second post", views: 20),
            Post("viewed", Start.AddDays(1), text: "the hit", views: 5000),
            Post("long", Start.AddDays(2), text: new string('a', 500), views: 30),
        ], new StatisticsConfiguration());

    private sealed class BubbleProbe : MessageContextComponent
    {
        public static BubbleProbe Of(ConversationSource source) => new() { Source = source };

        public string NotLoaded => NotLoadedText;
        public bool ShowsSenderOf(ConversationItem item) => ShowsSender(item);
        public string? Signature(Message message) => SignatureOf(message);
        public string? ServiceLine(Message message) => ServiceLineOf(message);
        public static string? Views(Message message) => ViewsOf(message);
    }

    private sealed class SearchProbe : ChannelMessagesTabComponent
    {
        public static SearchProbe Of(ChannelAnalysisResult statistics)
        {
            var probe = new SearchProbe { Statistics = statistics, AppState = new ScopedAppState() };
            probe.OnParametersSet();
            return probe;
        }

        private MessageSearchTabsProbe Tabs =>
            MessageSearchTabsProbe.Over(Search, Statistics.Messages, Statistics.Configuration, ToView, ContextSource);

        public SearchResults Text => Search.TextResults;
        public SearchResults Media => Search.MediaResults;
        public SearchContext Panel => Search.ContextPanel;
        public ConversationSource Source => ContextSource;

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
        public void SwitchInnerTab() => Tabs.SwitchInnerTab();

        public void Reanalyze(ChannelAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }
    }

    private sealed class HighlightsProbe : ChannelHighlightsTabComponent
    {
        public static HighlightsProbe Of(ChannelAnalysisResult statistics)
        {
            var probe = new HighlightsProbe { Statistics = statistics, AppState = new ScopedAppState() };
            probe.OnParametersSet();
            return probe;
        }

        public ConversationTarget? MostViewedTarget => MostViewed.Target;
        public RenderFragment? MostViewedLink => LinkOf(MostViewed);
        public ConversationTarget? MostCommentedTarget => MostCommented.Target;
        public RenderFragment? MostCommentedLink => LinkOf(MostCommented);
        public ConversationTarget? LongestPostTarget => LongestPost.Target;
        public string MostViewedValue => MostViewed.Value;
        public string MostViewedCaption => MostViewed.Caption;
        public string LongestPostValue => LongestPost.Value;
        public ConversationTarget? BiggestDay => BiggestDayTarget;
        public RenderFragment? BiggestDayAction => BiggestDayLink;
        public ConversationTarget? Target => ContextPanel.Target;

        public void Show(ConversationTarget target) => ContextPanel.Show(target);

        public void Reanalyze(ChannelAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }
    }
}
