using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class PartialPeriodNoteTests
{
    // Both a Monday and the first day of a year, so no period of any length begins before it.
    private static readonly DateTime WholeStart = new(2018, 1, 1, 12, 0, 0);
    private static readonly DateTime CutStart = new(2018, 1, 3, 12, 0, 0);

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task ChannelOverview_ExplainsTheMarksOfItsPostsPerPeriod(bool hasPartialPeriod, int notes)
    {
        // Act
        var markup = await RenderAsync(typeof(ChannelOverviewTab), (nameof(ChannelTabBase.Statistics), Channel(hasPartialPeriod)));

        // Assert
        NotesIn(markup).Should().Be(notes);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public async Task ChannelTrends_ExplainsTheMarksUnderEachOfItsTwoCharts(bool hasPartialPeriod, int notes)
    {
        // Act
        var markup = await RenderAsync(typeof(ChannelTrendsTab), (nameof(ChannelTabBase.Statistics), Channel(hasPartialPeriod)));

        // Assert
        NotesIn(markup).Should().Be(notes);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public async Task GlobalOverTime_ExplainsTheMarksUnderEachOfItsThreeCharts(bool hasPartialPeriod, int notes)
    {
        // Act
        var markup = await RenderAsync(typeof(GlobalOverTimeTab), (nameof(GlobalTabBase.Result), Scope(2, hasPartialPeriod)));

        // Assert
        NotesIn(markup).Should().Be(notes);
    }

    [Theory]
    [InlineData(2, true, 1)]
    [InlineData(2, false, 0)]
    [InlineData(4, true, 1)]
    [InlineData(4, false, 0)]
    public async Task ComparedChats_ExplainTheMarksOnce_HoweverManyRowsTheyTake(int chats, bool hasPartialPeriod, int notes)
    {
        // Arrange
        var result = Scope(chats, hasPartialPeriod);

        // Act
        var markup = await RenderAsync(
            typeof(ComparedChatsCard),
            (nameof(ComparedChatsCard.Presentation), new GlobalPresentationContext(result)),
            (nameof(ComparedChatsCard.Help), MetricHelpContext.Of(new StatisticsConfiguration(), result.Options)),
            (nameof(ComparedChatsCard.CompareKeys), result.ChatRows.Select(GlobalPresentationContext.ChatKey).ToList()));

        // Assert
        markup.Should().Contain("Messages per month");
        NotesIn(markup).Should().Be(notes);
    }

    [Theory]
    [InlineData(2, 7, 1)]
    [InlineData(2, 1, 0)]
    [InlineData(1, 7, 0)]
    public async Task MatchesByMonth_ExplainTheMarkOfAPartialMonth_ThatHasAMatch(int firstMonth, int firstDay, int notes)
    {
        // Act — the match is of 20 February.
        var markup = await RenderAsync(
            typeof(SearchTrendCard),
            [.. MatchOfFebruary, (nameof(SearchTrendCard.Covered), new CoveredDays(new DateTime(2023, firstMonth, firstDay), new DateTime(2023, 3, 1)))]);

        // Assert
        NotesIn(markup).Should().Be(notes);
    }

    [Theory]
    [InlineData(null, null, PartialPeriodMarks.Legend)]
    [InlineData(10, null, PartialPeriodMarks.DatedSearchLegend)]
    [InlineData(null, 25, PartialPeriodMarks.DatedSearchLegend)]
    public async Task MatchesByMonth_OfASearchWithDates_NameThemBesideTheHistory(int? firstDay, int? lastDay, string note)
    {
        // Arrange
        DateOnly? OfFebruary(int? day) => day is { } known ? new DateOnly(2023, 2, known) : null;

        // Act
        var markup = await RenderAsync(
            typeof(SearchTrendCard),
            [
                .. MatchOfFebruary,
                (nameof(SearchTrendCard.Covered), new CoveredDays(new DateTime(2023, 2, 7), new DateTime(2023, 5, 1))),
                (nameof(SearchTrendCard.Searched), new SearchedDays(OfFebruary(firstDay), OfFebruary(lastDay))),
            ]);

        // Assert
        var shown = WebUtility.HtmlDecode(markup);
        shown.Should().Contain(note);
        shown.Split("Hatched or dashed").Should().HaveCount(2);
    }

    [Theory]
    [InlineData(CompositionDisplayMode.Absolute)]
    [InlineData(CompositionDisplayMode.Percent)]
    public async Task AComposition_ExplainsItsMarksOnce_WithTheStripOfItsSharesOrWithout(CompositionDisplayMode mode)
    {
        // Arrange
        var marks = PartialPeriodMarks.ByLabel(new Dictionary<string, string> { ["2018"] = "from 3 Jan 2018" });

        // Act
        var markup = await RenderAsync(
            typeof(CompositionTrendCard),
            (nameof(CompositionTrendCard.Mode), mode),
            (nameof(CompositionTrendCard.Series), Array.Empty<CompositionSeries>()),
            (nameof(CompositionTrendCard.Options), TrendViz.CompositionOptions([], 2, TrendPeriodGrouping.Year, mode, "Messages", marks)),
            (nameof(CompositionTrendCard.Volumes), new[] { new PeriodVolume("2018", 40), new PeriodVolume("2019", 60) }),
            (nameof(CompositionTrendCard.PartialPeriods), marks));

        // Assert
        NotesIn(markup).Should().Be(1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public async Task SessionDynamics_ExplainTheirMarksOnce_WithASessionShapeOrWithoutOne(int sessionsAYear)
    {
        // Arrange — a session of one message a month, by two people in turn, from 3 January on.
        var messages = Enumerable.Range(0, 2 * sessionsAYear)
            .Select(index => TestMessages.Text($"m{index}", index % 2 == 0 ? "u1" : "u2", CutStart.AddYears(index / sessionsAYear).AddMonths(index % sessionsAYear)))
            .ToList();

        // Act
        var markup = await RenderAsync(
            typeof(RhythmTrendsTab), (nameof(StatisticsTabBase.Statistics), Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob())));

        // Assert
        markup.Contains("rhythm-no-shape", StringComparison.Ordinal).Should().Be(sessionsAYear == 1);
        NotesIn(markup).Should().Be(1);
    }

    [Theory]
    [InlineData(TrendMetric.MeanMessageLength)]
    [InlineData(TrendMetric.ActiveDays)]
    public async Task StyleOverTime_ExplainsTheMarksOfEachChart_WithAVolumeStripUnderTheMetricOrWithout(TrendMetric metric)
    {
        // Arrange — two years of messages by two people in turn, from 3 January on.
        var views = new CardViews();
        views.Set(CardViews.KeyOf(new StyleTrendsTab(), nameof(StyleTrendsProbe.SelectedMetric)), metric);
        var messages = Enumerable.Range(0, 24)
            .Select(index => TestMessages.Text($"m{index}", index % 2 == 0 ? "u1" : "u2", CutStart.AddMonths(index)))
            .ToList();

        // Act
        await using var host = new TabRenderHost(new ScopedAppState());
        var markup = await host.RenderAsync(
            typeof(StyleTrendsTab),
            new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()) },
            [Cascade.Of(CascadeNames.CardViews, views)]);

        // Assert
        NotesIn(markup).Should().Be(2);
    }

    [Fact]
    public async Task AYearlyShare_ExplainsItsMarks()
    {
        // Arrange — enough texts for a share in each of two years, the first from 3 January on.
        var messages = Enumerable.Range(0, 2 * StatisticsConstants.TextHabits.MinTextMessagesForShare)
            .Select(index => TestMessages.Text($"m{index}", "u1", CutStart.AddYears(index % 2).AddMinutes(index), "da)"))
            .ToList();

        // Act
        var markup = await RenderAsync(
            typeof(WordsStatisticsTab), (nameof(StatisticsTabBase.Statistics), Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob())));

        // Assert
        NotesIn(markup).Should().Be(1);
    }

    // A post a month over six years; the finest step that fits them all is a week.
    private static ChannelAnalysisResult Channel(bool hasPartialPeriod)
    {
        var start = hasPartialPeriod ? CutStart : WholeStart;
        return new ChannelAnalysisResult(
            "c", "Dev News",
            [.. Enumerable.Range(0, 72).Select(month => ChannelPosts.Post($"{month + 1}", start.AddMonths(month), text: "post", views: 100))],
            new StatisticsConfiguration());
    }

    // A scope's last period is always the one going on; only a scope that kept no days marks none.
    private static GlobalAnalysisResult Scope(int chats, bool hasPartialPeriod) => Summaries.Result(
    [
        .. Enumerable.Range(1, chats)
            .Select(chat => Summaries.FromDays($"{chat}", Enumerable.Range(0, 24).Select(month => (WholeStart.Date.AddMonths(month), 10 * chat))))
            .Select(summary => hasPartialPeriod ? summary : summary with { All = summary.All with { MessagesPerDay = [] } }),
    ]);

    private static (string Name, object Value)[] MatchOfFebruary =>
    [
        (nameof(SearchTrendCard.Matches), new[]
        {
            new MessageViewModel(new Message { MessageId = "1", FromId = "1", Date = new DateTime(2023, 2, 20, 12, 0, 0), Text = "hit" }, "Ann"),
        }),
        (nameof(SearchTrendCard.Members), new[] { new SearchTrendMember("1", "Ann") }),
        (nameof(SearchTrendCard.ColorMap), new Dictionary<string, string> { ["1"] = "#1890ff" }),
    ];

    private static async Task<string> RenderAsync(Type component, params (string Name, object Value)[] parameters)
    {
        await using var host = new TabRenderHost(new ScopedAppState());
        return await host.RenderAsync(component, parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value), []);
    }

    private sealed class StyleTrendsProbe : StyleTrendsTabComponent
    {
        public new TrendMetric SelectedMetric => base.SelectedMetric;
    }

    private static int NotesIn(string markup) => WebUtility.HtmlDecode(markup).Split(PartialPeriodMarks.Legend).Length - 1;
}
