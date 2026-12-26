using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Debug;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Net;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public partial class DebugTabTests
{
    [Fact]
    public async Task ASentenceSaidTwiceInOneMessage_StaysTwoRows_AndTheTableTurnsToThem()
    {
        // Arrange
        var date = new DateTime(2024, 3, 4, 12, 0, 0);
        var statistics = Analyses.PrivateChat(
            "p", "Private",
            [
                TestMessages.Text("m1", "u1", date, "The first one. The second one."),
                TestMessages.Text("m2", "u2", date.AddMinutes(1), "Well then. Well then. Off we go."),
            ],
            TestUsers.AliceAndBob());
        SentencesTab? tab = null;
        await using var host = new TabRenderHost(new ScopedAppState());
        await host.RenderAsync(
            typeof(SentencesTab),
            new Dictionary<string, object>
            {
                [nameof(StatisticsTabBase.Statistics)] = statistics,
                [nameof(SentencesTab.OnShown)] = (Action<SentencesTab>)(shown => tab = shown),
            },
            []);

        // Act
        await tab!.ShowSentencesWithAsync("one");
        var turnToTheRepeat = () => tab.ShowSentencesWithAsync("we");

        // Assert
        await turnToTheRepeat.Should().NotThrowAsync("two rows of one key end the page's circuit");
        SentencesIn(await host.MarkupAsync()).Should().Equal("Well then", "Well then", "Off we go");
    }

    private static IEnumerable<string> SentencesIn(string markup) =>
        SentenceCell().Matches(markup).Select(cell => WebUtility.HtmlDecode(cell.Groups["text"].Value));

    [GeneratedRegex("""<div class="debug-text"[^>]*>(?<text>[^<]*)</div>""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SentenceCell();

    private sealed class SentencesTab : DebugTab
    {
        [Parameter] public Action<SentencesTab>? OnShown { get; set; }

        protected override void OnInitialized()
        {
            base.OnInitialized();
            OnShown?.Invoke(this);
        }

        public Task ShowSentencesWithAsync(string text) => InvokeAsync(() =>
        {
            View = DebugView.Sentences;
            SearchText = text;
            ApplyFilters();
            StateHasChanged();
        });
    }
}
