using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class RhythmTrendsTabTests
{
    [Fact]
    public void ReplyMedians_RunOnTheSessionPeriods_WithGapsWhereRepliesAreMissing()
    {
        // Arrange — messages in January, February and March; replies only in February.
        var feb = new DateTime(2024, 2, 10, 10, 0, 0);
        var messages = new List<Message>
        {
            Text("j1", "u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            Text("j2", "u2", new DateTime(2024, 1, 5, 10, 5, 0)),
            Text("f1", "u1", feb),
            Text("f2", "u2", feb.AddMinutes(5), replyTo: "f1"),
            Text("f3", "u1", feb.AddMinutes(20), replyTo: "f2"),
            Text("f4", "u2", feb.AddMinutes(50), replyTo: "f3"),
            Text("m1", "u1", new DateTime(2024, 3, 20, 10, 0, 0)),
            Text("m2", "u2", new DateTime(2024, 3, 20, 10, 5, 0)),
        };
        var stats = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());

        // Act
        var tab = new RhythmTab(stats);

        // Assert
        tab.ReplyPoints.Select(point => point.Period).Should().Equal(tab.SessionPoints.Select(point => point.Period));
        tab.ReplyPoints.Select(point => point.Value).Should().Equal(null, 15m, null);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void ReplyResponsiveness_IsDrawn_OnceAPeriodHasRepliesEnoughForAMedian(int repliesAMonth, bool drawn)
    {
        // Act
        var tab = new RhythmTab(RepliesIn(months: 6, repliesAMonth));

        // Assert
        tab.DrawsReplies.Should().Be(drawn);
        tab.NoRepliesText.Should().Be("No month has 3 or more such replies, so there is no median to draw.");
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task ReplyResponsiveness_WithTooFewRepliesInEveryPeriod_SaysSoInsteadOfAnEmptyChart(int repliesAMonth, bool saysSo)
    {
        // Arrange — a chat this small opens by year.
        var statistics = RepliesIn(months: 2, repliesAMonth);

        // Act
        await using var host = new TabRenderHost(new ScopedAppState());
        string markup = await host.RenderAsync(
            typeof(RhythmTrendsTab), new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = statistics }, []);

        // Assert
        markup.Should().Contain("Reply responsiveness");
        markup.Contains("No year has 3 or more such replies", StringComparison.Ordinal).Should().Be(saysSo);
    }

    private static DialogAnalysisResult RepliesIn(int months, int repliesAMonth)
    {
        var messages = new List<Message>();
        for (int month = 1; month <= months; month++)
            for (int reply = 0; reply < repliesAMonth; reply++)
            {
                var asked = new DateTime(2024, month, 5 + reply, 10, 0, 0);
                messages.Add(Text($"q{month}-{reply}", "u1", asked));
                messages.Add(Text($"r{month}-{reply}", "u2", asked.AddMinutes(4), replyTo: $"q{month}-{reply}"));
            }
        return Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());
    }

    [Fact]
    public void YearHeatmap_LowVolumeYear_IsNamedWithItsCount_AndCappedAtTheFullYearsScale()
    {
        // Arrange — 2023: 60 messages split between 10:00 and 20:00; 2024: two messages at 03:00.
        var messages = new List<Message>();
        for (int i = 0; i < 30; i++)
        {
            messages.Add(Text($"a{i}", "u1", new DateTime(2023, 3, 1 + i % 28, 10, 0, 0)));
            messages.Add(Text($"b{i}", "u2", new DateTime(2023, 3, 1 + i % 28, 20, 0, 0)));
        }
        messages.Add(Text("c1", "u1", new DateTime(2024, 5, 1, 3, 0, 0)));
        messages.Add(Text("c2", "u2", new DateTime(2024, 5, 1, 3, 5, 0)));
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var rows = tab.Hours;

        // Assert
        tab.LowVolumeYears.Should().BeTrue();
        rows.Select(row => row.Row).Should().Equal("2023", "2024 · 2 messages");
        rows[0].Cells.Single(cell => cell.Column == "10").Value.Should().Be(50m);
        rows[1].Cells.Single(cell => cell.Column == "03").Value.Should().Be(50m, "the gray row is capped at the top of the full years' scale");
        tab.HourOptions.Tooltip.Y.Formatter.Should().Contain("[0,0,0,100,0,", "the tooltip reads the year's own share");
    }

    [Fact]
    public void YearHeatmap_OneMessageAmongThousands_IsNoZero_AndIsWrittenAsLessThanTheLastDecimal()
    {
        // Arrange — 24,999 messages at noon and one at 04:00.
        var noon = new DateTime(2024, 1, 1, 12, 0, 0);
        var messages = Enumerable.Range(0, 24_999).Select(index => Text($"m{index}", "u1", noon.AddDays(index % 300).AddSeconds(index / 300))).ToList();
        messages.Add(Text("night", "u2", new DateTime(2024, 3, 1, 4, 0, 0)));
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var cells = tab.Hours.Single().Cells;

        // Assert
        cells.Single(cell => cell.Column == "04").Value.Should().Be(0.004m);
        cells.Single(cell => cell.Column == "03").Value.Should().Be(0m);
        tab.HourOptions.Tooltip.Y.Formatter.Should().Contain("regionalFormat.numberFloored(share, 2)");
    }

    [Fact]
    public void WeekdayHeatmap_RunsMondayFirst_WithEachDaysShareOfTheYear()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("m1", "u1", new DateTime(2024, 1, 1, 10, 0, 0)),
            Text("m2", "u2", new DateTime(2024, 1, 1, 11, 0, 0)),
            Text("m3", "u1", new DateTime(2024, 1, 8, 10, 0, 0)),
            Text("s1", "u2", new DateTime(2024, 1, 7, 10, 0, 0)),
        };
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var cells = tab.Weekdays.Single().Cells;

        // Assert
        cells.Select(cell => cell.Column).Should().Equal("Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday");
        cells.Select(cell => cell.Value).Should().Equal(75m, 0m, 0m, 0m, 0m, 0m, 25m);
    }

    [Fact]
    public void YearHeatmap_EveryYearLowVolume_KeepsItsOwnShares()
    {
        // Arrange
        var rows = new List<RhythmTrendsTabComponent.YearRow>
        {
            new(2023, 3, [new HeatmapCell("10", 100m), new HeatmapCell("11", 0m)]),
            new(2024, 4, [new HeatmapCell("10", 25m), new HeatmapCell("11", 75m)]),
        };

        // Act
        var plotted = RhythmTrendsTabComponent.PlottedRows(rows);

        // Assert
        plotted.SelectMany(row => row.Cells).Select(cell => cell.Value).Should().Equal(100m, 0m, 25m, 75m);
    }

    [Fact]
    public void Group_SessionStarters_FoldTheTailIntoOthers_AndShadeTheMembersPastTheLegendApart()
    {
        // Arrange
        const int topK = 15;
        var stats = Analyses.Group(20);
        var tailIds = stats.UsersStatistics.Where(user => user.User is not null)
            .OrderByDescending(user => user.CountStatistics.MessagesCount).Skip(topK).Select(user => user.MemberId).ToList();
        var tab = new RhythmTab(stats, topK);

        // Act
        var series = tab.Starters;

        // Assert
        series.Should().HaveCount(topK + 1);
        series[^1].Name.Should().Be($"Others ({tailIds.Count})");
        series[^1].Color.Should().Be(UserColorsPalette.Others);
        series.Skip(UserColorsPalette.TopColorCount).Take(topK - UserColorsPalette.TopColorCount).Select(item => item.Color)
            .Should().Equal(UserColorsPalette.OutsideLegend.Take(topK - UserColorsPalette.TopColorCount));
        series[^1].Points.Select(point => point.Value).Should().Equal(stats.TrendStatistics.SessionTrends[TrendPeriodGrouping.Month]
            .Select(period => (decimal?)tailIds.Sum(id => period.StarterCountByUserId.GetValueOrDefault(id))));
    }

    [Fact]
    public void SessionMetricChart_WritesThePercentSignInTheTooltipOfTheShareMetricOnly()
    {
        // Arrange
        var tab = new RhythmTab(Analyses.Private());

        // Act
        string singleMessageShare = tab.SessionTooltipOf(SessionTrendMetric.SingleMessageSharePercent);
        string medianMessages = tab.SessionTooltipOf(SessionTrendMetric.MedianMessagesPerSession);

        // Assert
        singleMessageShare.Should().Contain("+ '%'");
        medianMessages.Should().NotContain("'%'");
    }

    [Fact]
    public void SessionShape_WithNoPeriodOfEnoughSessions_SaysSoInsteadOfAnEmptyChart()
    {
        // Arrange — two sessions in January, hours apart: fewer than a median needs.
        var messages = new List<Message>
        {
            Text("a1", "u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            Text("a2", "u2", new DateTime(2024, 1, 5, 10, 5, 0)),
            Text("b1", "u1", new DateTime(2024, 1, 9, 18, 0, 0)),
        };
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act & Assert
        tab.ShapeOf(SessionTrendMetric.MedianMessagesPerSession).Should().BeFalse();
        tab.NoShapeText.Should().Be("No month has 3 or more sessions, so there is no session shape to draw.");
    }

    [Theory]
    [InlineData(SessionTrendMetric.MedianMessagesPerSession, "Only Mar 2024 has 3 or more sessions, so there is no session shape to draw.")]
    [InlineData(SessionTrendMetric.MedianDurationMinutes, "Only Mar 2024 has 3 or more sessions, so there is no session shape to draw.")]
    [InlineData(SessionTrendMetric.MedianGapBeforeHours, "Only Mar 2024 has 3 or more sessions after an earlier one, so there is no session shape to draw.")]
    public void SessionShape_WithOnePeriodOfEnoughSessions_NamesItInsteadOfALonePoint(SessionTrendMetric metric, string expected)
    {
        // Arrange — one session in January, three in March.
        var tab = new RhythmTab(SessionsIn(1, 3, 3, 3));

        // Act & Assert
        tab.ShapeOf(metric).Should().BeFalse();
        tab.NoShapeText.Should().Be(expected);
    }

    [Theory]
    [InlineData(SessionTrendMetric.MeanMessagesPerSession)]
    [InlineData(SessionTrendMetric.SingleMessageSharePercent)]
    public void SessionShape_OfAMetricThatNeedsNoNumberOfSessions_NamesTheOnlyPeriodWithAny(SessionTrendMetric metric)
    {
        // Arrange
        var tab = new RhythmTab(SessionsIn(1, 1));

        // Act & Assert
        tab.ShapeOf(metric).Should().BeFalse();
        tab.NoShapeText.Should().Be("Only Jan 2024 has sessions, so there is no session shape to draw.");
    }

    [Fact]
    public void SessionShape_WithTwoPeriodsOfEnoughSessions_IsDrawn()
    {
        // Arrange — one session in January, three in February and in March.
        var tab = new RhythmTab(SessionsIn(1, 2, 2, 2, 3, 3, 3));

        // Act & Assert
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
            tab.ShapeOf(metric).Should().BeTrue($"metric {metric}");
    }

    // A session of one message on its own day for every month named.
    private static DialogAnalysisResult SessionsIn(params int[] months)
    {
        var messages = months
            .Select((month, index) => Text($"m{index}", index % 2 == 0 ? "u1" : "u2", new DateTime(2024, month, 2 + index * 3, 10, 0, 0)))
            .ToList();
        return Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());
    }

    [Theory]
    [InlineData(SessionTrendMetric.MedianMessagesPerSession, true)]
    [InlineData(SessionTrendMetric.MedianDurationMinutes, true)]
    [InlineData(SessionTrendMetric.MedianGapBeforeHours, true)]
    [InlineData(SessionTrendMetric.MeanMessagesPerSession, false)]
    [InlineData(SessionTrendMetric.SingleMessageSharePercent, false)]
    public void SessionShape_SaysPeriodsOfFewSessionsAreHidden_UnderAMedianOnly(SessionTrendMetric metric, bool noted)
    {
        // Arrange
        var tab = new RhythmTab(Analyses.Private());

        // Act
        string? note = tab.SparseNoteOf(metric);

        // Assert
        if (noted)
            note.Should().Be("Hidden for periods with fewer than 3 sessions.");
        else
            note.Should().BeNull("a mean or a share has a value for every period with a session");
    }

    [Fact]
    public void SessionCounts_OfOneSessionAPeriod_StepInOnesFromZero()
    {
        // Arrange — one session in September and one in December.
        var messages = new List<Message>
        {
            Text("s1", "u1", new DateTime(2025, 9, 5, 10, 0, 0)),
            Text("s2", "u2", new DateTime(2025, 9, 5, 10, 5, 0)),
            Text("d1", "u2", new DateTime(2025, 12, 20, 18, 0, 0)),
        };
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var counts = tab.CountOptions.Yaxis[0];
        var starters = tab.StarterOptions.Yaxis[0];

        // Assert
        foreach (var axis in new[] { counts, starters })
        {
            axis.Min.Should().Be(0);
            axis.Max.Should().Be(1);
            axis.TickAmount.Should().Be(1);
        }
    }

    [Fact]
    public void SessionStarters_SizeTheAxisByTheStackedColumn_NotByEachMember()
    {
        // Arrange — two sessions in January, each opened by another member.
        var messages = new List<Message>
        {
            Text("a1", "u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            Text("b1", "u2", new DateTime(2024, 1, 20, 18, 0, 0)),
        };
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var axis = tab.StarterOptions.Yaxis[0];

        // Assert
        axis.Max.Should().Be(2);
        axis.TickAmount.Should().Be(2);
    }

    [Fact]
    public void SessionCounts_PastAFewSessions_KeepApexChartsSteps()
    {
        // Arrange — eight sessions in January, a day apart.
        var messages = Enumerable.Range(1, 8)
            .Select(day => Text($"m{day}", day % 2 == 0 ? "u1" : "u2", new DateTime(2024, 1, day, 10, 0, 0)))
            .ToList();
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act & Assert
        foreach (var axis in new[] { tab.CountOptions.Yaxis[0], tab.StarterOptions.Yaxis[0] })
        {
            axis.Min.Should().BeNull();
            axis.Max.Should().BeNull();
        }
    }

    [Fact]
    public void MedianCharts_StartTheirAxisAtZero_ForValuesFarAboveIt()
    {
        // Arrange — January: three sessions of ten messages, a reply after 10 min; February: the same, a reply after 14 min.
        var messages = new List<Message>();
        foreach (var (month, replyMinutes) in new[] { (1, 10), (2, 14) })
            for (int session = 0; session < 3; session++)
            {
                var start = new DateTime(2024, month, 3 + session * 7, 10, 0, 0);
                for (int index = 0; index < 10; index++)
                    messages.Add(Text($"m{month}-{session}-{index}", index % 2 == 0 ? "u1" : "u2", start.AddMinutes(index * replyMinutes),
                        replyTo: index > 0 ? $"m{month}-{session}-{index - 1}" : null));
            }
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act & Assert
        tab.ReplyOptions.Yaxis[0].Min.Should().Be(0);
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
            tab.SessionOptionsOf(metric).Yaxis[0].Min.Should().Be(0, $"metric {metric}");
    }

    [Theory]
    [InlineData(132, 570, 2.5, 5, "2.5 min", "▲ 9.5 min")]
    [InlineData(1560, 4530, 30, 6, "30 min", "▲ 76 min")]
    public void ReplyChart_WithACappedAxis_NamesItsEndInTheNote_AndMarksASlowMonthWithTheAxisOwnDecimals(
        int usualSeconds, int slowSeconds, double top, int steps, string noteTop, string mark)
    {
        // Arrange — twelve months of usual replies and one of slow ones.
        using var culture = CultureScope.Invariant();
        var messages = new List<Message>();
        for (int month = 0; month < 13; month++)
            for (int index = 0; index < 4; index++)
                messages.Add(Text($"m{month}-{index}", index % 2 == 0 ? "u1" : "u2",
                    new DateTime(2023, 1, 10, 10, 0, 0).AddMonths(month).AddSeconds(index * (month == 5 ? slowSeconds : usualSeconds)),
                    replyTo: index > 0 ? $"m{month}-{index - 1}" : null));
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var options = tab.ReplyOptions;

        // Assert
        options.Yaxis[0].Max.Should().Be(top);
        options.Yaxis[0].TickAmount.Should().Be(steps);
        options.Annotations.Points.Select(point => string.Concat(point.Label.Text)).Should().Equal(mark);
        tab.ReplyNote.Should().Be($"The axis ends at {noteTop}; ▲ marks a slower period with its value.");
    }

    [Fact]
    public void SessionShape_AFadedPeriodAboveTheFullOnes_IsCutAtTheirTop_AndMarkedWithItsValue()
    {
        // Arrange — January: six sessions of ten messages; February: three sessions of fifteen, under fifty messages.
        var messages = new List<Message>();
        foreach (var (month, sessions, size) in new[] { (1, 6, 10), (2, 3, 15) })
            for (int session = 0; session < sessions; session++)
                for (int index = 0; index < size; index++)
                    messages.Add(Text($"m{month}-{session}-{index}", index % 2 == 0 ? "u1" : "u2",
                        new DateTime(2024, month, 2 + session * 3, 10, index, 0)));
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var options = tab.SessionOptionsOf(SessionTrendMetric.MedianMessagesPerSession);

        // Assert
        options.Yaxis[0].Max.Should().Be(10d);
        options.Annotations.Points.Select(point => (point.X, string.Concat(point.Label.Text))).Should().Equal(("Feb 2024", "▲ 15"));
        options.Tooltip.X.Formatter.Should().Contain("cappedAxis");
        tab.AxisNote.Should().Be("The axis ends at 10, which fits every period of 50+ messages; ▲ marks a faded period above it with its value.");
    }

    [Fact]
    public void WhoOpensSessions_IsShownOnlyWhenMoreThanOneParticipantCanOpenThem()
    {
        // Arrange
        var alice = new User { Id = "u1", FirstName = "Alice" };
        var messages = new List<Message>
        {
            Text("m1", "u1", new DateTime(2024, 1, 2, 10, 0, 0)),
            Text("m2", "u1", new DateTime(2024, 1, 9, 10, 0, 0)),
        };
        var own = new RhythmTab(Analyses.PrivateChat("s", "Saved", messages, [alice]));
        var pair = new RhythmTab(Analyses.PrivateChat("p", "Private",
            [.. messages, Text("m3", "u2", new DateTime(2024, 1, 9, 10, 5, 0))], TestUsers.AliceAndBob()));

        // Act & Assert
        own.ShowsStarters.Should().BeFalse();
        pair.ShowsStarters.Should().BeTrue();
    }

    [Fact]
    public void WhoOpensSessions_NamesEachPeriodsSessionsInItsTooltip()
    {
        // Arrange — January: two sessions, one each; February: one of Alice's.
        var messages = new List<Message>
        {
            Text("m1", "u1", new DateTime(2024, 1, 2, 10, 0, 0)),
            Text("m2", "u2", new DateTime(2024, 1, 9, 10, 0, 0)),
            Text("m3", "u1", new DateTime(2024, 2, 9, 10, 0, 0)),
        };
        var tab = new RhythmTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        string title = tab.StarterOptions.Tooltip.X.Formatter;

        // Assert
        tab.ShowsStarters.Should().BeTrue();
        title.Should().Contain("\"Jan 2024\":\"2 sessions\"").And.Contain("\"Feb 2024\":\"1 session\"");
    }

    private static Message Text(string id, string userId, DateTime date, string? replyTo = null) =>
        TestMessages.Text(id, userId, date, "text", replyTo);

    private sealed class RhythmTab : RhythmTrendsTabComponent
    {
        public RhythmTab(DialogAnalysisResult stats, int? groupTopMembers = null)
        {
            Statistics = stats;
            AppState = groupTopMembers is int topMembers
                ? new ScopedAppState { StatisticsSettings = new StatisticsSettings { GroupTopMembers = topMembers } }
                : new ScopedAppState();

            // The tests lay their messages out by month; a chat this small would open on a coarser step.
            SelectedGrouping = TrendPeriodGrouping.Month;
        }

        public IReadOnlyList<NamedTrendSeries> Starters => SessionStarterSeries;
        public IReadOnlyList<TrendChartPoint> ReplyPoints => ReplyMedianPoints;
        public IReadOnlyList<TrendChartPoint> SessionPoints => SessionCountPoints;
        public IReadOnlyList<HeatmapRowSeries> Hours => HourHeatmap;
        public IReadOnlyList<HeatmapRowSeries> Weekdays => WeekdayHeatmap;
        public ApexCharts.ApexChartOptions<HeatmapCell> HourOptions => HourHeatmapOptions;
        public bool LowVolumeYears => HasLowVolumeYears;
        public string NoShapeText => NoSessionShapeText;
        public ApexCharts.ApexChartOptions<TrendChartPoint> CountOptions => SessionCountOptions;
        public ApexCharts.ApexChartOptions<TrendChartPoint> StarterOptions => SessionStarterOptions;

        public bool ShapeOf(SessionTrendMetric metric)
        {
            SelectedSessionMetric = metric;
            return HasSessionShape;
        }

        public string? SparseNoteOf(SessionTrendMetric metric)
        {
            SelectedSessionMetric = metric;
            return SparsePeriodsNote;
        }

        public bool DrawsReplies => HasReplyMedians;

        public string NoRepliesText => NoReplyMediansText;

        public ApexCharts.ApexChartOptions<TrendChartPoint> ReplyOptions => ReplyMedianOptions;

        public string? AxisNote => SessionAxisNote;

        public string? ReplyNote => ReplyAxisNote;

        public bool ShowsStarters => HasSeveralStarters;

        public ApexCharts.ApexChartOptions<TrendChartPoint> SessionOptionsOf(SessionTrendMetric metric)
        {
            SelectedSessionMetric = metric;
            return SessionMetricOptions;
        }

        public string SessionTooltipOf(SessionTrendMetric metric)
        {
            SelectedSessionMetric = metric;
            return SessionMetricOptions.Tooltip.Y.Formatter;
        }
    }
}
