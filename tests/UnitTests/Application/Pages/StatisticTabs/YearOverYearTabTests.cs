using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class YearOverYearTabTests
{
    private static readonly DateOnly Today = new(2024, 6, 15);

    [Fact]
    public void AllTime_DrawsEveryMonth_AndComparesEveryPairOfYears()
    {
        // Arrange
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today));

        // Act & Assert
        tab.Series["2022"].Select(month => month.Value).Should().AllSatisfy(value => value.Should().Be(1));
        tab.Series["2024"].Select(month => month.Value).Should().Equal(1, 1, 1, 1, 1, 1, null, null, null, null, null, null);
        tab.Deltas.Select(row => (row.FromYear, row.ToYear)).Should().Equal((2022, 2023), (2023, 2024));
        tab.ShowsDeltas.Should().BeTrue();
    }

    [Fact]
    public void MonthsAcrossYears_AreMeasuredFromZero() =>
        new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today)).LineAxisStart.Should().Be(0);

    [Fact]
    public void AllTime_LeavesTheMonthsBeforeTheFirstMessageAndAfterTheCurrentOneAsGaps_AndKeepsSilentMonths()
    {
        // Arrange: from 25 May 2022 with a silent August, on 15 June 2024.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { new DateTime(2022, 5, 25), new DateTime(2022, 7, 3), new DateTime(2023, 3, 1), new DateTime(2024, 6, 15, 10, 0, 0) }
            .Select((date, index) => new Message { MessageId = index.ToString(CultureInfo.InvariantCulture), FromId = users[index % 2].Id, Date = date.AddHours(12), Text = "hello there" })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act & Assert
        tab.Series["2022"].Select(month => month.Value).Should().Equal(null, null, null, null, 1, 0, 1, 0, 0, 0, 0, 0);
        tab.Series["2024"].Select(month => month.Value).Should().Equal(0, 0, 0, 0, 0, 1, null, null, null, null, null, null);
    }

    [Fact]
    public void MonthHeatmap_HasARowPerYearInThatYearsLineColor_AndMarksTheYearsItHoldsAPartOf()
    {
        // Arrange: from 25 May 2022 with a silent August, on 15 June 2024.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { new DateTime(2022, 5, 25), new DateTime(2022, 7, 3), new DateTime(2023, 3, 1), new DateTime(2024, 6, 15, 10, 0, 0) }
            .Select((date, index) => new Message { MessageId = index.ToString(CultureInfo.InvariantCulture), FromId = users[index % 2].Id, Date = date.AddHours(12), Text = "hello there" })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act
        var heatmap = tab.Months;

        // Assert
        heatmap.Years.Select(year => year.Year).Should().Equal(2022, 2023, 2024);
        heatmap.Years.Select(year => year.Color).Should().Equal(UserColorsPalette.Series.Take(3));
        heatmap.Years[0].Months.Should().Equal(null, null, null, null, 1, 0, 1, 0, 0, 0, 0, 0);
        heatmap.Years.Select(year => year.Total).Should().Equal(2, 1, 1);
        heatmap.Years[0].PartialNote.Should().StartWith("from ");
        heatmap.Years[1].PartialNote.Should().BeNull();
        heatmap.Years[2].PartialNote.Should().NotBeNull("the year is still in progress");
        heatmap.MonthTotals.Should().Equal(0, 0, 1, 0, 1, 1, 1, 0, 0, 0, 0, 0);
    }

    [Fact]
    public void AnnualDeltas_NameTheFirstAndTheRunningYear_AndSayWhyTheirChangesAreNotWholeYear()
    {
        // Arrange: from 10 January 2022 to June 2024, on 15 June 2024.
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today));

        // Act
        var deltas = tab.Deltas;

        // Assert
        deltas.Select(row => (row.FromNote, row.ToNote)).Should().Equal(("from 10 January", null), (null, "in progress"));
        deltas.Select(row => row.ChangeNote).Should().Equal(
            "Compared with 2022 from 10 January, when the chat began.",
            "Compared with the whole of 2023; 2024 is not over yet.");
    }

    [Fact]
    public void AnnualDeltas_OfAnExport_NameTheDayItsDataEnds()
    {
        // Arrange
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today, historyGoesOn: false));

        // Act & Assert
        tab.Deltas[^1].ToNote.Should().Be("to 15 June");
        tab.Deltas[^1].ChangeNote.Should().Be("Compared with the whole of 2023; the data ends on 15 June 2024.");
    }

    [Fact]
    public void AnnualDeltas_BetweenWholeYears_CarryNoNotes()
    {
        // Arrange: a history from 1 January 2022, after the end of 2024.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { new DateTime(2022, 1, 1, 12, 0, 0), new DateTime(2023, 5, 1, 12, 0, 0), new DateTime(2024, 12, 31, 12, 0, 0) }
            .Select((date, index) => new Message { MessageId = index.ToString(CultureInfo.InvariantCulture), FromId = users[index % 2].Id, Date = date, Text = "hello there" })
            .ToList();
        var tab = new YearOverYearProbe(
            ShownPeriod.AllTimeAsOf(new DateOnly(2025, 2, 1)), Analyses.PrivateChat("p", "Private", messages, users));

        // Act & Assert
        tab.Deltas.Should().HaveCount(2).And.OnlyContain(row => row.FromNote == null && row.ToNote == null && row.ChangeNote == null);
    }

    [Fact]
    public void AllTime_DrawsAYearWithoutMessagesAsZeros_AndComparesAcrossIt_WithNoPercentFromNothing()
    {
        // Arrange: messages in 2022 and 2024 only, after the end of 2024.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { new DateTime(2022, 1, 1, 12, 0, 0), new DateTime(2022, 5, 1, 12, 0, 0), new DateTime(2024, 12, 31, 12, 0, 0) }
            .Select((date, index) => new Message { MessageId = index.ToString(CultureInfo.InvariantCulture), FromId = users[index % 2].Id, Date = date, Text = "hello there" })
            .ToList();
        var tab = new YearOverYearProbe(
            ShownPeriod.AllTimeAsOf(new DateOnly(2025, 2, 1)), Analyses.PrivateChat("p", "Private", messages, users));

        // Act & Assert
        tab.Series.Keys.Should().Equal("2022", "2023", "2024");
        tab.Series["2023"].Select(month => month.Value).Should().AllSatisfy(value => value.Should().Be(0));
        tab.Deltas.Select(row => (row.FromYear, row.ToYear, row.Difference)).Should().Equal((2022, 2023, -2), (2023, 2024, 1));
        tab.Deltas[0].PercentageText.Should().Be(NumberFormat.SignedPercentValue(-100));
        tab.Deltas[1].PercentageText.Should().Be("—");
    }

    [Fact]
    public void LastTwelveMonths_LeavesTheMonthsOutsideItAsGaps_AndComparesNoYears()
    {
        // Arrange
        var tab = new YearOverYearProbe(new ShownPeriod(AnalysisPeriod.LastTwelveMonths, Today));

        // Act & Assert
        tab.Series.Keys.Should().Equal("2023", "2024");
        tab.Series["2023"].Select(month => month.Value).Should().Equal(null, null, null, null, null, 1, 1, 1, 1, 1, 1, 1);
        tab.Series["2024"].Select(month => month.Value).Should().Equal(1, 1, 1, 1, 1, 1, null, null, null, null, null, null);
        tab.Deltas.Should().BeEmpty();
        tab.ShowsDeltas.Should().BeFalse();
    }

    [Fact]
    public void MonthRange_ComparesOnlyTheYearsItHoldsWhole()
    {
        // Arrange
        var range = AnalysisPeriod.OfMonths(new DateOnly(2022, 1, 1), new DateOnly(2024, 3, 1));
        var tab = new YearOverYearProbe(new ShownPeriod(range, Today));

        // Act & Assert
        tab.Series["2024"].Select(month => month.Value).Should().Equal(1, 1, 1, null, null, null, null, null, null, null, null, null);
        tab.Deltas.Select(row => (row.FromYear, row.ToYear)).Should().Equal((2022, 2023));
        tab.ShowsDeltas.Should().BeTrue();
    }

    [Fact]
    public void Year_DrawsNotTheNextYear_WhoseNewYearsNightItHolds()
    {
        // Arrange
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = new DateTime(2023, 6, 1, 12, 0, 0), Text = "hello there" },
            new() { MessageId = "2", FromId = "u2", Date = new DateTime(2024, 1, 1, 1, 0, 0), Text = "happy new year" },
        };
        var tab = new YearOverYearProbe(
            new ShownPeriod(AnalysisPeriod.OfYear(2023), Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act & Assert
        tab.Series.Keys.Should().Equal("2023");
        tab.HasEnoughYears.Should().BeFalse();
    }

    [Fact]
    public void WordOfTheYear_SkipsCommonWords_UnlessTheUserShowsThem()
    {
        // Arrange
        var statistics = BuildMonthly("меня меня завтра");
        var hidden = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), statistics);
        var shown = new YearOverYearProbe(
            ShownPeriod.AllTimeAsOf(Today), statistics, new ScopedAppState { Settings = UserSettings.ShowCommonWords });

        // Act & Assert
        hidden.Words.Select(row => row.WordOfTheYear).Should().Equal("завтра", "завтра", "завтра");
        shown.Words.Select(row => row.WordOfTheYear).Should().Equal("меня", "меня", "меня");
    }

    [Fact]
    public void WordOfTheYear_FollowsThePickedMember()
    {
        // Arrange — Ann writes about apples, Bob about bananas.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = Enumerable.Range(0, 4)
            .Select(index => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(2023, 1, 10, 12, 0, 0).AddMonths(index),
                Text = index % 2 == 0 ? "apples apples" : "bananas bananas",
            })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));
        var ann = tab.WordsOf("u1");

        // Act
        var bob = tab.WordsOf("u2");

        // Assert
        ann.Select(row => row.WordOfTheYear).Should().Equal("apples");
        bob.Select(row => row.WordOfTheYear).Should().Equal("bananas");
    }

    [Fact]
    public void Waterfall_StepsFromEachYearsTotalToTheNext_AndHatchesTheFirstAndTheRunningYear()
    {
        // Arrange: 12 messages in 2022 from 10 January, 12 in 2023, 6 in 2024 so far, on 15 June 2024.
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today));

        // Act
        var steps = tab.Cascade.Steps;

        // Assert
        steps.Select(step => (step.Year, step.Total, step.PreviousTotal)).Should().Equal((2022, 12, null), (2023, 12, 12), (2024, 6, 12));
        steps.Select(step => (step.Base, step.Height, step.IsFall)).Should().Equal((0, 12, false), (12, 0, false), (6, 6, true));
        steps.Select(step => step.IsPartial).Should().Equal(true, false, true);
        steps[0].TooltipLines.Should().Equal("2022 (from 10 January)", "12 messages");
        steps[2].TooltipLines.Should().Equal(
            "2024 (in progress)",
            "6 messages",
            $"vs 2023: {NumberFormat.SignedInteger(-6)} ({tab.Deltas[1].PercentageText})",
            "Compared with the whole of 2023; 2024 is not over yet.");
    }

    [Fact]
    public void Waterfall_IsEmpty_WhenNoTwoWholeYearsAreShown()
    {
        // Arrange
        var tab = new YearOverYearProbe(new ShownPeriod(AnalysisPeriod.LastTwelveMonths, Today));

        // Act & Assert
        tab.Cascade.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void WordFlow_PlacesEachYearsWords_AndColorsOnlyTheWordsOfTwoYearsOrMore()
    {
        // Arrange: "завтра" every year, "яблоко" only in 2022.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { (2022, "завтра завтра завтра завтра яблоко яблоко яблоко"), (2023, "завтра завтра завтра"), (2024, "завтра завтра завтра") }
            .Select((item, index) => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(item.Item1, 3, 1, 12, 0, 0),
                Text = item.Item2,
            })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act
        var flow = tab.Flow;

        // Assert
        flow.Years.Should().Equal(2022, 2023, 2024);
        var tomorrow = flow.Paths.Single(path => path.Word == "завтра");
        tomorrow.Places.Should().Equal(new WordFlowPlace(1, 4), new WordFlowPlace(1, 3), new WordFlowPlace(1, 3));
        tomorrow.Color.Should().NotBeNull();
        var apple = flow.Paths.Single(path => path.Word == "яблоко");
        apple.Places.Should().Equal(new WordFlowPlace(2, 3), null, null);
        apple.Color.Should().BeNull();
    }

    [Fact]
    public void YearlyWords_LeaveOutAWordUsedLessThanThreeTimes_AndAYearWithoutOneHasNoWordOfTheYear()
    {
        // Arrange — in 2023 every word is used once or twice.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { (2022, "завтра завтра завтра яблоко"), (2023, "банан банан груша") }
            .Select((item, index) => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(item.Item1, 3, 1, 12, 0, 0),
                Text = item.Item2,
            })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act
        var rows = tab.Words;

        // Assert
        rows.Select(row => (row.Year, row.WordOfTheYear, row.TopWordsText)).Should().Equal(
            (2022, "завтра", "завтра (3)"),
            (2023, Placeholder.Missing, Placeholder.Missing));
    }

    [Fact]
    public void YearlyWords_NameAnEmojiOnlyFromThreeUses()
    {
        // Arrange
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new[] { (2022, "так 😂😂😂 🔥🔥"), (2023, "ні 🔥") }
            .Select((item, index) => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(item.Item1, 3, 1, 12, 0, 0),
                Text = item.Item2,
            })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act
        var rows = tab.Words;

        // Assert
        rows.Select(row => (row.Year, row.TopEmojisText)).Should().Equal((2022, "😂"), (2023, Placeholder.Missing));
    }

    [Fact]
    public void YearlyWords_GroupTheThousandsOfTheirCounts()
    {
        // Arrange
        using var _ = CultureScope.Use("en-US");
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = Enumerable.Range(0, 2)
            .Select(index => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index].Id,
                Date = new DateTime(2023, 1, 10, 12, 0, 0).AddMonths(index),
                Text = string.Join(' ', Enumerable.Repeat("бананы", 600)),
            })
            .ToList();
        var tab = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), Analyses.PrivateChat("p", "Private", messages, users));

        // Act & Assert
        tab.Words.Should().ContainSingle().Which.TopWordsText.Should().Be("бананы (1,200)");
    }

    [Fact]
    public void WordFlow_FollowsThePickedMember_AndTheCommonWordsSwitch_AsTheTableDoes()
    {
        // Arrange — Ann writes "меня яблоки", Bob "бананы", three times each.
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = Enumerable.Range(0, 6)
            .Select(index => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(2023, 1, 10, 12, 0, 0).AddMonths(index),
                Text = index % 2 == 0 ? "меня меня яблоки" : "бананы",
            })
            .ToList();
        var statistics = Analyses.PrivateChat("p", "Private", messages, users);
        var hidden = new YearOverYearProbe(ShownPeriod.AllTimeAsOf(Today), statistics);
        var shown = new YearOverYearProbe(
            ShownPeriod.AllTimeAsOf(Today), statistics, new ScopedAppState { Settings = UserSettings.ShowCommonWords });

        // Act
        var annHidden = hidden.FlowOf("u1");
        var annShown = shown.FlowOf("u1");
        var bob = hidden.FlowOf("u2");

        // Assert
        annHidden.Paths.Select(path => path.Word).Should().Equal("яблоки");
        annShown.Paths.Select(path => path.Word).Should().Equal("меня", "яблоки");
        bob.Paths.Select(path => path.Word).Should().Equal("бананы");
    }

    [Fact]
    public void WordFlow_HandsTheRecurringWordsTheirColorsInTheOrderTheyFirstAppear()
    {
        // Arrange
        string[] palette = ["red", "blue"];
        IReadOnlyList<WordElement> Words(params string[] words) => [.. words.Select(word => new WordElement(word, 1))];

        // Act
        var flow = WordFlow.Of([(2022, Words("a", "b", "c")), (2023, Words("c", "a", "b"))], palette);

        // Assert
        flow.Paths.Select(path => (path.Word, path.Color)).Should().Equal(("a", "red"), ("b", "blue"), ("c", "red"));
        flow.Depth.Should().Be(3);
    }

    // One message a month from January 2022 to June 2024.
    private static DialogAnalysisResult BuildMonthly(string text = "hello there")
    {
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = Enumerable.Range(0, 30)
            .Select(index => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(2022, 1, 10, 12, 0, 0).AddMonths(index),
                Text = text,
            })
            .ToList();

        return Analyses.PrivateChat("p", "Private", messages, users);
    }

    private sealed class YearOverYearProbe : YearOverYearTabComponent
    {
        public YearOverYearProbe(ShownPeriod shown, DialogAnalysisResult? statistics = null, ScopedAppState? appState = null)
        {
            AppState = new ScopedAppState();
            Statistics = statistics ?? BuildMonthly();
            PageShownPeriod = shown;
            if (appState is not null)
                AppState = appState;
        }

        public IReadOnlyList<YearlyWordsRow> Words => YearlyWords;

        public IReadOnlyList<YearlyWordsRow> WordsOf(string userId)
        {
            SelectedWordsUserId = userId;
            return YearlyWords;
        }

        public WordFlow Flow => YearlyWordFlow;

        public WordFlow FlowOf(string userId)
        {
            SelectedWordsUserId = userId;
            return YearlyWordFlow;
        }

        public object? LineAxisStart => LineChartOptions.Yaxis[0].Min;

        public AnnualWaterfall Cascade => Waterfall;

        public YearMonthActivity Months => MonthsByYear;

        public IReadOnlyDictionary<string, List<MonthCountViewModel>> Series => LineSeriesByYear;
        public bool HasEnoughYears => HasEnoughData;
        public IReadOnlyList<DeltaRow> Deltas => DeltaRows;
        public bool ShowsDeltas => ShowsAnnualDeltas;
    }
}
