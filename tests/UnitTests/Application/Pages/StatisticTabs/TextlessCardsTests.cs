using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public partial class TextlessCardsTests
{
    private const string NoTextInTheChat = "No text messages in this chat.";

    public static TheoryData<Type, string, bool> Cards { get; } = new()
    {
        { typeof(CountStatisticsTab), "Message length distribution", true },
        { typeof(WordComparisonTab), "Word length distribution", true },
        { typeof(VolumeTrendsTab), "Characters per period", false },
        { typeof(StyleTrendsTab), "Writing style over time", false },
    };

    public static TheoryData<Type, string> GroupCards { get; } = new()
    {
        { typeof(WordComparisonTab), "Word length distribution" },
        { typeof(VolumeTrendsTab), "Characters per period" },
        { typeof(StyleTrendsTab), "Writing style over time" },
        { typeof(StyleTrendsTab), "Word & emoji of the period" },
    };

    [Theory]
    [MemberData(nameof(Cards))]
    public async Task AChatWithoutText_SaysSo_InPlaceOfTheChart_AndHidesTheScaleSwitch(Type tab, string title, bool hasScaleSwitch)
    {
        // Act
        var card = await RenderCardAsync(tab, title, AttachmentsOnly(DialogKind.Private, "u1", "u2"));

        // Assert
        card.Text.Should().Contain(NoTextInTheChat);
        ChartHost().IsMatch(card.Markup).Should().BeFalse();
        card.Text.Should().NotContain("Percent", hasScaleSwitch ? "the switch has no chart to scale" : "the card never had one");
    }

    [Theory]
    [MemberData(nameof(Cards))]
    public async Task AChatWithText_DrawsTheChart(Type tab, string title, bool hasScaleSwitch)
    {
        // Act
        var card = await RenderCardAsync(tab, title, Analyses.Private());

        // Assert
        card.Text.Should().NotContain(NoTextInTheChat);
        ChartHost().IsMatch(card.Markup).Should().BeTrue();
        if (hasScaleSwitch)
            card.Text.Should().Contain("Percent");
    }

    [Theory]
    [MemberData(nameof(GroupCards))]
    public async Task AGroupWithoutText_SaysSo_InPlaceOfTheChart(Type tab, string title)
    {
        // Act
        var card = await RenderCardAsync(tab, title, AttachmentsOnly(DialogKind.Group, "u1", "u2", "u3"));

        // Assert
        card.Text.Should().Contain(NoTextInTheChat);
        ChartHost().IsMatch(card.Markup).Should().BeFalse();
    }

    [Fact]
    public async Task APeriodWithoutText_NamesThePeriod()
    {
        // Arrange
        var period = new ShownPeriod(AnalysisPeriod.OfYear(2024), new DateOnly(2026, 12, 15));

        // Act
        var card = await RenderCardAsync(
            typeof(VolumeTrendsTab), "Characters per period", AttachmentsOnly(DialogKind.Private, "u1", "u2"),
            Cascade.Of(CascadeNames.ShownPeriod, period));

        // Assert
        card.Text.Should().Contain($"No text messages {period.InPeriod}.");
    }

    private static DialogAnalysisResult AttachmentsOnly(DialogKind kind, params string[] authorIds)
    {
        var start = new DateTime(2024, 4, 2, 9, 0, 0, DateTimeKind.Utc);
        var messages = Enumerable.Range(0, 12)
            .Select(index => new Message
            {
                MessageId = (index + 1).ToString(CultureInfo.InvariantCulture),
                FromId = authorIds[index % authorIds.Length],
                Date = start.AddHours(index * 7),
                Media = new Media { Type = MediaType.Photo },
            })
            .ToList();

        return new DialogAnalysisResult("t", "Textless", messages, TestUsers.Named(authorIds), new StatisticsConfiguration(), kind);
    }

    private static async Task<RenderedCard> RenderCardAsync(
        Type tab, string title, DialogAnalysisResult statistics, params Cascade[] cascades)
    {
        await using var host = new TabRenderHost(new ScopedAppState());
        var markup = await host.RenderAsync(
            tab, new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = statistics }, cascades);

        var titles = CardTitle().Matches(markup).ToList();
        var at = titles.FindIndex(match => WebUtility.HtmlDecode(match.Groups["title"].Value).Trim() == title);
        at.Should().BeGreaterThanOrEqualTo(0, $"the tab shows the card “{title}”");
        var end = at + 1 < titles.Count ? titles[at + 1].Index : markup.Length;
        var card = markup[titles[at].Index..end];
        return new RenderedCard(card, WebUtility.HtmlDecode(Tag().Replace(card, " ")));
    }

    private sealed record RenderedCard(string Markup, string Text);

    [GeneratedRegex(@"<div class=""ant-card-head-title"">(?<title>.*?)</div>", RegexOptions.Singleline, 1000)]
    private static partial Regex CardTitle();

    // Where ApexCharts draws once a browser runs its script.
    [GeneratedRegex(@"<div id=""[0-9a-f]{32}""></div>", RegexOptions.None, 1000)]
    private static partial Regex ChartHost();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex Tag();
}
