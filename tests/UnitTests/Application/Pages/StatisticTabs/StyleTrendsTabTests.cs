using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class StyleTrendsTabTests
{
    [Fact]
    public void YearOnYearPair_ByYear_ComparesLastYearWithTheCurrentOne()
    {
        // Arrange
        var years = Years(2017, 2018, 2025, 2026);

        // Act
        var pair = ComparisonProbe.Pair(years);

        // Assert
        pair.Should().Be((new DateTime(2025, 1, 1), new DateTime(2026, 1, 1)));
    }

    [Fact]
    public void YearOnYearPair_ByYear_WithoutMessagesThisYear_ComparesTheLastTwoYearsWithMessages()
    {
        // Arrange
        var years = Years(2019, 2022, 2023);

        // Act
        var pair = ComparisonProbe.Pair(years);

        // Assert
        pair.Should().Be((new DateTime(2022, 1, 1), new DateTime(2023, 1, 1)));
    }

    [Fact]
    public void YearOnYearPair_ByMonth_ComparesTheLatestMonthWithTheSameMonthAYearBefore()
    {
        // Arrange
        var months = Months((2025, 8), (2025, 10), (2026, 3), (2026, 10));

        // Act
        var pair = ComparisonProbe.Pair(months);

        // Assert
        pair.Should().Be((new DateTime(2025, 10, 1), new DateTime(2026, 10, 1)));
    }

    [Fact]
    public void YearOnYearPair_YearEarlierPeriodWithoutMessages_FallsBackToTheNearestOneBeforeIt()
    {
        // Arrange
        var months = Months((2025, 6), (2025, 8), (2025, 11), (2026, 10));

        // Act
        var pair = ComparisonProbe.Pair(months);

        // Assert
        pair.Should().Be((new DateTime(2025, 8, 1), new DateTime(2026, 10, 1)));
    }

    [Fact]
    public void YearOnYearPair_HistoryShorterThanAYear_StartsFromTheFirstPeriod()
    {
        // Arrange
        var months = Months((2026, 2), (2026, 5), (2026, 10));

        // Act
        var pair = ComparisonProbe.Pair(months);

        // Assert
        pair.Should().Be((new DateTime(2026, 2, 1), new DateTime(2026, 10, 1)));
    }

    [Fact]
    public void YearOnYearPair_SinglePeriod_ComparesItWithItself()
    {
        // Act
        var pair = ComparisonProbe.Pair(Years(2026));

        // Assert
        pair.Should().Be((new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)));
    }

    [Fact]
    public void YearOnYearPair_NoPeriods_IsNull()
    {
        // Act
        var pair = ComparisonProbe.Pair([]);

        // Assert
        pair.Should().BeNull();
    }

    [Fact]
    public void YearOnYearPair_ByMonth_PassesOverTheMonthStillGoingOn()
    {
        // Arrange
        var months = Months((2025, 9), (2025, 10), (2026, 9), (2026, 10));

        // Act
        var pair = ComparisonProbe.Pair(months, inProgress: new DateTime(2026, 10, 1));

        // Assert
        pair.Should().Be((new DateTime(2025, 9, 1), new DateTime(2026, 9, 1)));
    }

    [Fact]
    public void YearOnYearPair_ByYear_WhileThisYearGoesOn_ComparesTheLastTwoWholeYears()
    {
        // Arrange
        var years = Years(2017, 2024, 2025, 2026);

        // Act
        var pair = ComparisonProbe.Pair(years, inProgress: new DateTime(2026, 1, 1));

        // Assert
        pair.Should().Be((new DateTime(2024, 1, 1), new DateTime(2025, 1, 1)));
    }

    [Fact]
    public void YearOnYearPair_TwoPeriods_KeepsThePeriodStillGoingOn_RatherThanCompareOneWithItself()
    {
        // Arrange
        var months = Months((2026, 9), (2026, 10));

        // Act
        var pair = ComparisonProbe.Pair(months, inProgress: new DateTime(2026, 10, 1));

        // Assert
        pair.Should().Be((new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)));
    }

    [Fact]
    public void YearOnYearPair_SinglePeriodStillGoingOn_ComparesItWithItself()
    {
        // Act
        var pair = ComparisonProbe.Pair(Years(2026), inProgress: new DateTime(2026, 1, 1));

        // Assert
        pair.Should().Be((new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)));
    }

    [Fact]
    public void DefaultPair_OfAChatThatFellQuiet_ComparesThePeriodsThatAreNotFaded()
    {
        // Arrange — busy months long ago, then a handful of messages years apart.
        var months = new List<(DateTime, int)>
        {
            (new DateTime(2017, 6, 1), 1951),
            (new DateTime(2018, 6, 1), 700),
            (new DateTime(2019, 6, 1), 8),
            (new DateTime(2020, 1, 1), 0),
            (new DateTime(2022, 3, 1), 9),
        };

        // Act
        var periods = ComparisonProbe.Defaults(months);

        // Assert
        periods.Should().Equal(new DateTime(2017, 6, 1), new DateTime(2018, 6, 1));
        ComparisonProbe.Pair(periods).Should().Be((new DateTime(2017, 6, 1), new DateTime(2018, 6, 1)));
    }

    [Fact]
    public void DefaultPair_WithFewerThanTwoPeriodsThatAreNotFaded_PicksAmongEveryPeriodWithMessages()
    {
        // Arrange
        var months = new List<(DateTime, int)>
        {
            (new DateTime(2019, 6, 1), 60),
            (new DateTime(2020, 1, 1), 0),
            (new DateTime(2022, 3, 1), 9),
        };

        // Act
        var periods = ComparisonProbe.Defaults(months);

        // Assert
        periods.Should().Equal(new DateTime(2019, 6, 1), new DateTime(2022, 3, 1));
    }

    [Theory]
    [InlineData(0.001, 0.004, TrendDirection.Flat)]
    [InlineData(0.0, 0.004, TrendDirection.Up)]
    [InlineData(0.011, 0.014, TrendDirection.Flat)]
    [InlineData(0.01, 0.02, TrendDirection.Up)]
    [InlineData(0.25, 0.21, TrendDirection.Down)]
    public void SummaryRow_ArrowFollowsTheShownValues(double from, double to, TrendDirection expected)
    {
        // Act
        var row = StyleTrendsTabComponent.SummaryRow(
            "Average emoji per message", Point(2025, from), Point(2026, to), point => point.MeanEmojiPerMessage, NumberFormat.Average, isShare: false);

        // Assert
        row.Direction.Should().Be(expected);
    }

    [Fact]
    public void SummaryRow_MissingSide_IsFlatWithADash()
    {
        // Act
        var row = StyleTrendsTabComponent.SummaryRow(
            "Average emoji per message", Point(2025, 0.5), null, point => point.MeanEmojiPerMessage, NumberFormat.Average, isShare: false);

        // Assert
        row.LastText.Should().Be("—");
        row.Direction.Should().Be(TrendDirection.Flat);
        row.Change.Should().Be("—");
    }

    [Theory]
    [InlineData(247, 104, "−57.89%")]
    [InlineData(80, 92, "+15.00%")]
    [InlineData(0.001, 0.004, "0%")]
    [InlineData(0, 0, "0%")]
    [InlineData(0, 0.004, "—")]
    [InlineData(3, 0, "−100.00%")]
    public void SummaryRow_OfACountOrAnAverage_ChangesInPercentOfTheFirstValue(double from, double to, string expected)
    {
        // Arrange
        using var _ = CultureScope.Invariant();

        // Act
        var row = StyleTrendsTabComponent.SummaryRow(
            "Average emoji per message", Point(2025, from), Point(2026, to), point => point.MeanEmojiPerMessage, NumberFormat.Average, isShare: false);

        // Assert
        row.Change.Should().Be(expected);
    }

    [Theory]
    [InlineData(5.81, 5.26, "−0.55 pp")]
    [InlineData(0, 3.1, "+3.10 pp")]
    [InlineData(12.5, 12.5, "0%")]
    [InlineData(4.9999, 5.0051, "+<0.01 pp")]
    public void SummaryRow_OfAShare_ChangesInPercentagePoints(double from, double to, string expected)
    {
        // Arrange
        using var _ = CultureScope.Invariant();

        // Act
        var row = StyleTrendsTabComponent.SummaryRow(
            "Question rate %", Point(2025, from), Point(2026, to), point => point.MeanEmojiPerMessage, NumberFormat.PercentValue, isShare: true);

        // Assert
        row.Change.Should().Be(expected);
    }

    [Fact]
    public void ComparedPeriods_MoveSharesInPointsAndTheRestInPercent()
    {
        // Arrange.
        var messages = new List<Message>
        {
            TestMessages.Text("1", "u1", new DateTime(2024, 1, 5, 10, 0, 0), text: "How are you today?"),
            TestMessages.Text("2", "u2", new DateTime(2024, 1, 6, 10, 0, 0), text: "All is fine here"),
            TestMessages.Text("3", "u1", new DateTime(2025, 1, 5, 10, 0, 0), text: "How are you today?"),
            TestMessages.Text("4", "u2", new DateTime(2025, 1, 6, 10, 0, 0), text: "And how are you?"),
            TestMessages.Text("5", "u1", new DateTime(2025, 1, 7, 10, 0, 0), text: "Is it cold there?"),
        };
        using var _ = CultureScope.Invariant();
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var changes = tab.SummaryRows.ToDictionary(row => row.Metric, row => row.Change);

        // Assert
        changes["Messages per period"].Should().Be("+50.00%");
        changes[TrendViz.MetricLabel(TrendMetric.QuestionSharePercent)].Should().Be("+50.00 pp");
    }

    [Fact]
    public void VocabularyRichness_NamesItsWindowOfWords_WithoutRepeatingTheHintOfItsRow()
    {
        // Act
        var description = TrendViz.MetricDescription(TrendMetric.VocabularyRichness, monologueMinLength: 3);

        // Assert
        description.Should().NotBe(MetricHelp.Hint(MetricKey.VocabularyRichnessOverTime))
            .And.Contain(NumberFormat.Integer(StatisticsConstants.Vocabulary.RichnessWindowWords) + " words in a row");
    }

    [Fact]
    public void ComparedPeriods_ExplainOnlyTheVocabularyRichnessRow()
    {
        // Arrange
        var messages = new List<Message> { Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)), Text("u2", new DateTime(2025, 1, 5, 10, 0, 0)) };
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var rows = tab.SummaryRows;

        // Assert
        rows.Single(row => row.Hint is not null).Metric.Should().Be("Vocabulary richness");
    }

    [Fact]
    public void ComparedPeriods_NameEachMetricAsItsChartDoes()
    {
        // Arrange
        List<Reaction> liked = [new Reaction { Emoji = "👍", Count = 1 }];
        var messages = new List<Message>
        {
            TestMessages.Text("1", "u1", new DateTime(2024, 1, 5, 10, 0, 0), reactions: liked),
            Text("u2", new DateTime(2025, 1, 5, 10, 0, 0)),
        };
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var metrics = tab.SummaryRows.Select(row => row.Metric).ToList();

        // Assert
        metrics.Should().Equal(
            "Messages per period",
            TrendViz.MetricLabel(TrendMetric.MeanMessageLength),
            TrendViz.MetricLabel(TrendMetric.MicroSharePercent),
            TrendViz.MetricLabel(TrendMetric.LongSharePercent),
            TrendViz.MetricLabel(TrendMetric.VocabularyRichness),
            TrendViz.MetricLabel(TrendMetric.MeanEmojiPerMessage),
            TrendViz.MetricLabel(TrendMetric.QuestionSharePercent),
            TrendViz.MetricLabel(TrendMetric.ReactionCoveragePercent),
            TrendViz.MetricLabel(TrendMetric.MonologueSharePercent));
    }

    [Fact]
    public void ComparedPeriods_FollowThePeriodsPicked()
    {
        // Arrange — one message in January, two in February, three in March.
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            Text("u1", new DateTime(2024, 2, 5, 10, 0, 0)),
            Text("u2", new DateTime(2024, 2, 6, 10, 0, 0)),
            Text("u1", new DateTime(2024, 3, 5, 10, 0, 0)),
            Text("u2", new DateTime(2024, 3, 6, 10, 0, 0)),
            Text("u1", new DateTime(2024, 3, 7, 10, 0, 0)),
        };
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));
        var (january, february, march) = (tab.PeriodLabels[0], tab.PeriodLabels[1], tab.PeriodLabels[2]);
        var januaryToMarch = tab.MessagesRow(january, march);

        // Act
        var januaryToFebruary = tab.MessagesRow(january, february);

        // Assert
        (januaryToMarch.FirstText, januaryToMarch.LastText).Should().Be(("1", "3"));
        (januaryToFebruary.FirstText, januaryToFebruary.LastText).Should().Be(("1", "2"));
    }

    [Fact]
    public void WordAndEmojiOfThePeriod_ListsOnlyThePeriodsThatHadMessages()
    {
        // Arrange — January and April have messages, February and March none.
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            Text("u2", new DateTime(2024, 4, 5, 10, 0, 0)),
        };
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var periods = tab.HighlightRows;

        // Assert
        periods.Select(period => period.PeriodStart).Should().Equal(new DateTime(2024, 1, 1), new DateTime(2024, 4, 1));
    }

    [Fact]
    public void StyleChart_CountsActiveDaysFromZero()
    {
        // Act
        var tab = new StyleProbe(Analyses.Private());

        // Assert
        tab.OptionsOf(TrendMetric.ActiveDays).Yaxis[0].Min.Should().Be(0);
    }

    [Fact]
    public void StyleSeries_MemberSilentInAPeriod_LeavesAGapInTheAverage_ButCountsZeroActiveDays()
    {
        // Arrange — Alice writes in January and March, Bob in every month.
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            Text("u2", new DateTime(2024, 1, 5, 10, 5, 0)),
            Text("u2", new DateTime(2024, 2, 5, 10, 0, 0)),
            Text("u1", new DateTime(2024, 3, 5, 10, 0, 0)),
            Text("u2", new DateTime(2024, 3, 5, 10, 5, 0)),
        };
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var lengths = tab.SeriesOf(TrendMetric.MeanMessageLength, "Alice A");
        var activeDays = tab.SeriesOf(TrendMetric.ActiveDays, "Alice A");

        // Assert
        lengths.Should().Equal(5m, null, 5m);
        activeDays.Should().Equal(1m, 0m, 1m);
    }

    [Fact]
    public void StyleChart_WritesThePercentSignInTheTooltipOfAShareMetricOnly()
    {
        // Arrange
        var messages = new List<Message> { Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)), Text("u2", new DateTime(2024, 2, 5, 10, 0, 0)) };
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        string questions = tab.TooltipOf(TrendMetric.QuestionSharePercent);
        string lengths = tab.TooltipOf(TrendMetric.MeanMessageLength);

        // Assert
        questions.Should().Contain("+ '%'");
        lengths.Should().NotContain("'%'");
    }

    [Fact]
    public void StyleChart_AFadedPeriodAboveTheFullOnes_IsCutAtTheirTop_AndMarkedWithItsValue()
    {
        // Arrange — January: sixty messages of ten characters; February: two of a hundred.
        var messages = Enumerable.Range(0, 60)
            .Select(index => TestMessages.Text($"j{index}", index % 2 == 0 ? "u1" : "u2", new DateTime(2024, 1, 2).AddHours(index), new string('a', 10)))
            .Concat(Enumerable.Range(0, 2)
                .Select(index => TestMessages.Text($"f{index}", index % 2 == 0 ? "u1" : "u2", new DateTime(2024, 2, 2).AddHours(index), new string('a', 100))))
            .ToList();
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var options = tab.OptionsOf(TrendMetric.MeanMessageLength);

        // Assert
        options.Yaxis[0].Min.Should().Be(0);
        options.Yaxis[0].Max.Should().Be(10d);
        options.Annotations.Points.Select(point => (point.X, string.Concat(point.Label.Text))).Should().Equal(("Feb 2024", "▲ 100"));
        options.Tooltip.X.Formatter.Should().Contain("cappedAxis");
        tab.AxisNote.Should().Be("The axis ends at 10, which fits every period of 50+ messages; ▲ marks a faded period above it with its value.");
    }

    [Fact]
    public void StyleChart_WithoutAFadedPeriodAboveTheFullOnes_FitsEveryValue()
    {
        // Arrange — January: sixty messages of a hundred characters; February: two of ten.
        var messages = Enumerable.Range(0, 60)
            .Select(index => TestMessages.Text($"j{index}", index % 2 == 0 ? "u1" : "u2", new DateTime(2024, 1, 2).AddHours(index), new string('a', 100)))
            .Concat(Enumerable.Range(0, 2)
                .Select(index => TestMessages.Text($"f{index}", index % 2 == 0 ? "u1" : "u2", new DateTime(2024, 2, 2).AddHours(index), new string('a', 10))))
            .ToList();
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var options = tab.OptionsOf(TrendMetric.MeanMessageLength);

        // Assert
        options.Yaxis[0].Max.Should().BeNull();
        (options.Annotations?.Points ?? []).Should().BeEmpty();
        tab.AxisNote.Should().BeNull();
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void StyleSeries_OfAGroup_DrawsAMembersPointFromTenOfTheirTextMessages(int written, bool drawn)
    {
        // Arrange
        var tab = new StyleProbe(GroupWhereAliceWrites(written));

        // Act
        var alice = tab.SeriesOf(TrendMetric.MeanMessageLength, "Alice A");
        var everyone = tab.SeriesOf(TrendMetric.MeanMessageLength, "All");
        var activeDays = tab.SeriesOf(TrendMetric.ActiveDays, "Alice A");

        // Assert
        alice.Should().Equal(5m, drawn ? 5m : null);
        everyone.Should().Equal(5m, 5m);
        activeDays.Should().NotContainNulls("a day count is not distorted by a thin period");
    }

    [Fact]
    public void StyleSeries_OfAGroup_KeepsTheLineOfEveryoneInAPeriodOfAFewMessages()
    {
        // Arrange
        var messages = new List<Message> { Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)), Text("u2", new DateTime(2024, 2, 5, 10, 0, 0)) };
        var tab = new StyleProbe(Group(messages));

        // Act
        var everyone = tab.SeriesOf(TrendMetric.MeanMessageLength, "All");

        // Assert
        everyone.Should().Equal(5m, 5m);
    }

    [Fact]
    public void StyleNote_OfAGroup_SaysWhereAMembersLineBreaks_ExceptForTheDayCount()
    {
        // Arrange
        const string gaps = "A member's line breaks in a period where they wrote fewer than 10 text messages.";
        var group = new StyleProbe(GroupWhereAliceWrites(9));
        var pair = new StyleProbe(Analyses.PrivateChat("p", "Private", [Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)), Text("u2", new DateTime(2024, 2, 5, 10, 0, 0))], TestUsers.AliceAndBob()));

        // Act & Assert
        group.NoteOf(TrendMetric.MicroSharePercent).Should().EndWith(gaps);
        group.NoteOf(TrendMetric.ActiveDays).Should().NotContain("breaks");
        pair.NoteOf(TrendMetric.MicroSharePercent).Should().NotContain("breaks");
    }

    [Fact]
    public void VocabularyRichness_WithNoPeriodOfEnoughWords_SaysSoInsteadOfAnEmptyChart()
    {
        // Arrange — two words a month.
        var tab = new StyleProbe(Analyses.PrivateChat(
            "p", "Private", [Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)), Text("u2", new DateTime(2024, 2, 5, 10, 0, 0))], TestUsers.AliceAndBob()));

        // Act & Assert
        tab.DrawsValuesOf(TrendMetric.VocabularyRichness).Should().BeFalse();
        tab.NoValuesText.Should().Be($"No month has {NumberFormat.Integer(500)} words, so there is no line to draw.");
        tab.DrawsValuesOf(TrendMetric.MeanMessageLength).Should().BeTrue();
    }

    [Fact]
    public void VocabularyRichness_OfAChatWhereOnlyTheTwoTogetherWriteEnough_SaysWhereALineBreaks()
    {
        // Arrange — 300 words of each in January.
        var messages = Enumerable.Range(0, 60)
            .Select(index => TestMessages.Text($"{index}", index % 2 == 0 ? "u1" : "u2", new DateTime(2024, 1, 5, 10, 0, 0).AddMinutes(index),
                "see you at the old station today by the big clock"))
            .ToList();
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        string note = tab.NoteOf(TrendMetric.VocabularyRichness);

        // Assert
        tab.DrawsValuesOf(TrendMetric.VocabularyRichness).Should().BeTrue("the whole chat has 600 words");
        tab.SeriesOf(TrendMetric.VocabularyRichness, "Alice A").Should().OnlyContain(value => value == null);
        note.Should().Be($"One line per participant, plus the aggregate. A line breaks in a month of fewer than {NumberFormat.Integer(500)} words.");
    }

    // Twenty messages of each in January; in February Bob writes as many and Alice only some.
    private static DialogAnalysisResult GroupWhereAliceWrites(int inFebruary)
    {
        IEnumerable<Message> Month(string userId, int month, int count) => Enumerable.Range(0, count)
            .Select(index => Text(userId, new DateTime(2024, month, 2).AddHours(index)));
        return Group([.. Month("u1", 1, 20), .. Month("u2", 1, 20), .. Month("u1", 2, inFebruary), .. Month("u2", 2, 20)]);
    }

    private static DialogAnalysisResult Group(List<Message> messages) =>
        new("g", "Group", messages, TestUsers.AliceBobCara(), new StatisticsConfiguration(), DialogKind.Group);

    [Fact]
    public void ReactionsPerMessage_IsOfferedOnlyWhereAMessageHoldsSeveral()
    {
        // Arrange
        var start = new DateTime(2024, 1, 5, 10, 0, 0);
        List<Reaction> one = [new Reaction { Emoji = "👍", Count = 1 }];
        List<Reaction> two = [new Reaction { Emoji = "👍", Count = 2 }];
        List<Message> single = [TestMessages.Text("1", "u1", start, reactions: one), TestMessages.Text("2", "u2", start.AddMonths(1), reactions: one)];
        List<Message> stacked = [TestMessages.Text("1", "u1", start, reactions: two), TestMessages.Text("2", "u2", start.AddMonths(1), reactions: one)];

        // Act
        var once = new StyleProbe(Analyses.PrivateChat("p", "Private", single, TestUsers.AliceAndBob())).Metrics;
        var several = new StyleProbe(Analyses.PrivateChat("p", "Private", stacked, TestUsers.AliceAndBob())).Metrics;

        // Assert
        once.Should().Contain(TrendMetric.ReactionCoveragePercent).And.NotContain(TrendMetric.MeanReactionsPerMessage);
        several.Should().Contain([TrendMetric.ReactionCoveragePercent, TrendMetric.MeanReactionsPerMessage]);
    }

    [Fact]
    public void AChatWithoutAReaction_OffersAndComparesNoReactionMetric()
    {
        // Arrange
        var messages = new List<Message> { Text("u1", new DateTime(2024, 1, 5, 10, 0, 0)), Text("u2", new DateTime(2025, 1, 5, 10, 0, 0)) };

        // Act
        var tab = new StyleProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Assert
        tab.Metrics.Should().NotContain([TrendMetric.ReactionCoveragePercent, TrendMetric.MeanReactionsPerMessage]);
        tab.SummaryRows.Select(row => row.Metric).Should().NotContain(TrendViz.MetricLabel(TrendMetric.ReactionCoveragePercent));
    }

    private static Message Text(string userId, DateTime date) =>
        TestMessages.Text(Guid.NewGuid().ToString(), userId, date);

    private sealed class StyleProbe : StyleTrendsTabComponent
    {
        public StyleProbe(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;

            // The tests lay their messages out by month; a chat this small would open on a coarser step.
            SelectedGrouping = TrendPeriodGrouping.Month;
        }

        public IReadOnlyList<TrendMetric> Metrics => ShownMetrics;

        public IReadOnlyList<TrendSummaryRow> SummaryRows => TrendSummaryRows;

        public IReadOnlyList<string> PeriodLabels => ComparablePeriodLabels;

        public IReadOnlyList<PeriodHighlight> HighlightRows => Highlights;

        public TrendSummaryRow MessagesRow(string from, string to)
        {
            FromLabel = from;
            ToLabel = to;
            return TrendSummaryRows.Single(row => row.Metric == "Messages per period");
        }

        public string? AxisNote => StyleAxisNote;

        public string NoValuesText => NoStyleValuesText;

        public bool DrawsValuesOf(TrendMetric metric)
        {
            SelectedMetric = metric;
            return HasStyleValues;
        }

        public string NoteOf(TrendMetric metric)
        {
            SelectedMetric = metric;
            return SeriesNote;
        }

        public ApexCharts.ApexChartOptions<TrendChartPoint> OptionsOf(TrendMetric metric)
        {
            SelectedMetric = metric;
            return StyleChartOptions;
        }

        public string TooltipOf(TrendMetric metric)
        {
            SelectedMetric = metric;
            return StyleChartOptions.Tooltip.Y.Formatter;
        }

        public List<decimal?> SeriesOf(TrendMetric metric, string name)
        {
            SelectedMetric = metric;
            return StyleSeries.Single(series => series.Name == name).Points.Select(point => point.Value).ToList();
        }
    }

    private static TrendPoint Point(int year, double meanEmojiPerMessage) =>
        new() { PeriodStart = new DateTime(year, 1, 1), MeanEmojiPerMessage = meanEmojiPerMessage };

    private static List<DateTime> Years(params int[] years) => years.Select(year => new DateTime(year, 1, 1)).ToList();

    private static List<DateTime> Months(params (int Year, int Month)[] months) =>
        months.Select(month => new DateTime(month.Year, month.Month, 1)).ToList();

    private sealed class ComparisonProbe : StyleTrendsTabComponent
    {
        public static (DateTime From, DateTime To)? Pair(IReadOnlyList<DateTime> periodStarts, DateTime? inProgress = null) =>
            YearOnYearPair(periodStarts, start => start == inProgress);

        public static IReadOnlyList<DateTime> Defaults(IReadOnlyList<(DateTime Start, int Messages)> periods) =>
            DefaultComparedPeriods(periods);
    }
}
