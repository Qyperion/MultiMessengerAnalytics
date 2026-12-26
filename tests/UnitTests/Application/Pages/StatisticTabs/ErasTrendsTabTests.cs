using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class ErasTrendsTabTests : IDisposable
{
    // A Monday.
    private static readonly DateTime FirstMonday = new(2024, 1, 1);

    private static readonly DateOnly DayAfterTheLastWeek = DateOnly.FromDateTime(FirstMonday.AddDays(7 * 40));

    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Fact]
    public void AShortHistory_ShowsWhyThereAreNoEras()
    {
        // Arrange
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 10), AllTimeAsOf(DateOnly.FromDateTime(FirstMonday.AddDays(7 * 10))));

        // Act & Assert
        tab.HasEras.Should().BeFalse();
        tab.Empty.Should().Be("The history holds too few whole weeks to cut into eras: that takes at least 16.");
    }

    [Fact]
    public void AShortPeriod_NamesItself_InTheEmptyState()
    {
        // Arrange
        var period = new ShownPeriod(AnalysisPeriod.OfMonths(new DateOnly(2024, 1, 1), new DateOnly(2024, 3, 1)), DayAfterTheLastWeek);
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 13), period);

        // Act & Assert
        tab.HasEras.Should().BeFalse();
        tab.Empty.Should().Be($"The history {period.InPeriod} holds too few whole weeks to cut into eras: that takes at least 16.");
    }

    [Fact]
    public void AChatOfOneUnfinishedWeek_LongSilent_SaysWhyThereAreNoEras()
    {
        // Arrange — the chat lives from a Wednesday to the Friday of the same week.
        var wednesday = FirstMonday.AddDays(2).AddHours(10);
        List<Message> messages = [TestMessages.Text("1", "u1", wednesday), TestMessages.Text("2", "u2", wednesday.AddDays(2))];
        var chat = Analyses.PrivateChat("c", "Chat", messages, TestUsers.AliceAndBob());

        // Act
        var tab = new TestTab(chat, AllTimeAsOf(DateOnly.FromDateTime(FirstMonday).AddYears(2)));

        // Assert
        tab.HasEras.Should().BeFalse();
        tab.Empty.Should().Be("Every message falls in a week begun partway or still running, and eras are cut from whole weeks only.");
    }

    [Fact]
    public void TheTable_HoldsARowForEveryBandOfTheChart()
    {
        // Arrange
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40), AllTimeAsOf(DayAfterTheLastWeek));

        // Act & Assert
        tab.HasEras.Should().BeTrue();
        tab.Rows.Should().HaveCount(tab.ChartModel.Bands.Count).And.HaveCountGreaterThan(1);
    }

    [Fact]
    public void APrivateChat_HasAColumnForEachSide_AndExplainsItsAnswersAndRestarts()
    {
        // Arrange
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40), AllTimeAsOf(DayAfterTheLastWeek));

        // Act & Assert
        tab.Columns.Should().Equal(
            EraDimension.Volume, EraDimension.Balance, EraDimension.ReplyTime, EraDimension.Initiative, EraDimension.MessageLength);
        tab.Rows.Should().OnlyContain(row => row.Levels.Keys.Order().SequenceEqual(tab.Columns.Order()));
        tab.Columns.Where(dimension => tab.HintOf(dimension) is not null)
            .Should().Equal(EraDimension.ReplyTime, EraDimension.Initiative);
    }

    [Fact]
    public void AGroup_HasAColumnOfMembersWritingAWeek_AndNoSides()
    {
        // Arrange
        var tab = new TestTab(Chat(DialogKind.Group, weeks: 40), AllTimeAsOf(DayAfterTheLastWeek));

        // Act & Assert
        tab.Columns.Should().Equal(EraDimension.Volume, EraDimension.ActiveMembers, EraDimension.ReplyTime, EraDimension.MessageLength);
    }

    [Fact]
    public void TheMeasureSwitch_ShowsOnlyAMeasureTheChatHas_AndKeepsTheChoiceForWhenItHasItAgain()
    {
        // Arrange: the private chat's Balance is chosen, then a period in which one side alone wrote is shown.
        var views = new CardViews();
        var shown = AllTimeAsOf(DayAfterTheLastWeek);
        var chat = new TestTab(Chat(DialogKind.Private, weeks: 40), shown, views) { Measure = EraDimension.Balance };

        // Act
        var oneSided = new TestTab(Chat(DialogKind.Private, weeks: 40, authors: ["u1"]), shown, views);
        var chatAgain = new TestTab(chat.Statistics, shown, views);

        // Assert
        oneSided.Measure.Should().Be(EraDimension.Volume);
        chatAgain.Measure.Should().Be(EraDimension.Balance);
    }

    [Fact]
    public void AMeasureNoWeekHoldsEnoughFor_IsOfferedForTheLevelOfItsEras()
    {
        // Arrange: four messages a week, fewer than a week's length needs, but plenty for an era's.
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40, messagesAWeek: 4), AllTimeAsOf(DayAfterTheLastWeek));

        // Act & Assert
        tab.Switch.Should().Contain(EraDimension.MessageLength);
    }

    [Theory]
    [InlineData(new[] { 0, 20, 39 }, false)]
    [InlineData(new[] { 0, 20, 21 }, true)]
    public void AMeasureOfLoneWeeksAlone_DrawsNoLine_SoTheSwitchLeavesItOut_ButTheTableKeepsItsColumn(int[] measuredWeeks, bool offered)
    {
        // Arrange & Act
        var tab = new TestTab(LoneWeeks(measuredWeeks), AllTimeAsOf(DayAfterTheLastWeek));

        // Assert
        tab.Switch.Contains(EraDimension.MessageLength).Should().Be(offered);
        tab.Columns.Should().Contain(EraDimension.MessageLength);
    }

    [Fact]
    public void AChosenMeasureWithNoLineToDraw_ShowsMessages_AndKeepsTheChoiceForAChatThatHasOne()
    {
        // Arrange
        var views = new CardViews();
        var shown = AllTimeAsOf(DayAfterTheLastWeek);
        var chat = new TestTab(Chat(DialogKind.Private, weeks: 40), shown, views) { Measure = EraDimension.MessageLength };

        // Act
        var sparse = new TestTab(LoneWeeks(0, 20, 39), shown, views);
        var chatAgain = new TestTab(chat.Statistics, shown, views);

        // Assert
        sparse.Measure.Should().Be(EraDimension.Volume);
        sparse.Switch.Should().Equal([EraDimension.Volume], "a single measure needs no switch");
        chatAgain.Measure.Should().Be(EraDimension.MessageLength);
        chatAgain.Switch.Should().Equal(chatAgain.Columns);
    }

    [Fact]
    public void APageOpenAcrossTheStartOfAWeek_TellsTheNewWeek_InTheTextTheChartAndTheTableAlike()
    {
        // Arrange — on a Sunday the forty-first week still runs; on the Monday after it, it is whole.
        var sunday = DayAfterTheLastWeek.AddDays(6);
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40));
        tab.Show(AllTimeAsOf(sunday));
        var before = (tab.LastEraEnd, tab.ChartModel.To, tab.Rows[^1].Period);

        // Act
        tab.Show(AllTimeAsOf(sunday.AddDays(1)));

        // Assert
        before.LastEraEnd.Should().Be(FirstMonday.AddDays(7 * 40));
        tab.LastEraEnd.Should().Be(FirstMonday.AddDays(7 * 41));
        tab.ChartModel.To.Should().Be(tab.LastEraEnd).And.NotBe(before.To);
        tab.Rows[^1].Period.Should().NotBe(before.Period);
    }

    [Fact]
    public void AnImportedExport_EndsItsEraAtTheEndOfItsData_NotInASilenceUpToToday()
    {
        // Arrange
        var statistics = Chat(DialogKind.Private, weeks: 40);
        var lastMessage = statistics.Messages.Max(message => message.Date);
        var import = new ScopedAppState();
        import.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };
        import.Services.DataEndsAtUtc = lastMessage;
        var live = new ScopedAppState();
        live.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.RemoteHistory | ProviderCapabilities.LiveUpdates };

        // Act
        var fromTheExport = new TestTab(statistics, appState: import);
        var fromTheLiveChat = new TestTab(statistics, appState: live);

        // Assert
        fromTheExport.LastWeek.Should().BeOnOrBefore(lastMessage);
        fromTheExport.LastEraVolume.Should().BeGreaterThan(1);
        fromTheLiveChat.LastWeek.Should().BeAfter(lastMessage.AddDays(300));
        fromTheLiveChat.LastEraVolume.Should().BeLessThan(0.5);
    }

    [Fact]
    public void AChatSilentPastTheLastTwelveMonths_EndsItsChartSoonAfterTheLastMessage_AndSaysSinceWhen()
    {
        // Arrange — the last message is on the Tuesday of the fortieth week.
        var lastDay = DateOnly.FromDateTime(FirstMonday.AddDays(7 * 39 + 1));
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40), AllTimeAsOf(lastDay.AddDays(600)));

        // Act
        var chart = tab.ChartModel;

        // Assert
        var lastDayEnd = lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue);
        chart.To.Should().Be(lastDayEnd + (lastDayEnd - chart.From) / 9);
        chart.To.Should().BeBefore(tab.LastEraEnd);
        tab.EndsAtTheLastMessage.Should().BeTrue();
        tab.Since.Should().Be($"No messages since {lastDay.ToString("d", CultureInfo.InvariantCulture)}.");
        tab.EndNote.Should().Be("The chart ends soon after the last message; the era itself runs to today, as the table shows.");
    }

    [Fact]
    public void AChatWithAMessageInTheLastTwelveMonths_RunsItsChartToItsLastWeek()
    {
        // Arrange
        var lastDay = DateOnly.FromDateTime(FirstMonday.AddDays(7 * 39 + 1));
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40), AllTimeAsOf(lastDay.AddDays(300)));

        // Act & Assert
        tab.ChartModel.To.Should().Be(tab.LastEraEnd);
        tab.EndsAtTheLastMessage.Should().BeFalse();
    }

    [Fact]
    public void ASourceWithoutSeconds_ReadsAnswerTimesInWholeMinutes()
    {
        // Arrange
        var configuration = new StatisticsConfiguration { KnownData = SourceData.All & ~SourceData.Seconds };
        var tab = new TestTab(Chat(DialogKind.Private, weeks: 40, configuration: configuration), AllTimeAsOf(DayAfterTheLastWeek));

        // Act & Assert
        tab.Format(EraDimension.ReplyTime, 1.5).Should().Be("1m");
        new TestTab(Chat(DialogKind.Private, weeks: 40), AllTimeAsOf(DayAfterTheLastWeek))
            .Format(EraDimension.ReplyTime, 1.5).Should().Be("1m 30s");
    }

    private static ShownPeriod AllTimeAsOf(DateOnly today) => ShownPeriod.AllTimeAsOf(today);

    // Five messages in each of the weeks, too few for any era's length, and none in the others.
    private static DialogAnalysisResult LoneWeeks(params int[] weeks)
    {
        var messages = weeks
            .SelectMany(week => Enumerable.Range(0, 5).Select(index => TestMessages.Text(
                $"{week}-{index}", index % 2 == 0 ? "u1" : "u2", FirstMonday.AddDays(7 * week + 1).AddHours(10).AddMinutes(2 * index))))
            .ToList();
        var users = TestUsers.AliceBobCara().Where(user => user.Id is "u1" or "u2").ToList();
        return new DialogAnalysisResult("c", "Chat", messages, users, new StatisticsConfiguration(), DialogKind.Private);
    }

    // Thirty messages every Tuesday for the first twenty weeks and six after them, the authors taking turns.
    private static DialogAnalysisResult Chat(
        DialogKind kind, int weeks, string[]? authors = null, StatisticsConfiguration? configuration = null, int? messagesAWeek = null)
    {
        authors ??= kind == DialogKind.Group ? ["u1", "u2", "u3"] : ["u1", "u2"];
        var users = TestUsers.AliceBobCara().Where(user => authors.Contains(user.Id)).ToList();
        var messages = new List<Message>();
        for (int week = 0; week < weeks; week++)
        {
            var tuesday = FirstMonday.AddDays(7 * week + 1).AddHours(10);
            int count = messagesAWeek ?? (week < 20 ? 30 : 6);
            for (int index = 0; index < count; index++)
                messages.Add(TestMessages.Text(
                    messages.Count.ToString(CultureInfo.InvariantCulture), authors[index % authors.Length], tuesday.AddMinutes(2 * index)));
        }

        return new DialogAnalysisResult("c", "Chat", messages, users, configuration ?? new StatisticsConfiguration(), kind);
    }

    private sealed class TestTab : ErasTrendsTabComponent
    {
        public TestTab(DialogAnalysisResult statistics, ShownPeriod? shown = null, CardViews? views = null, ScopedAppState? appState = null)
        {
            Statistics = statistics;
            PageShownPeriod = shown;
            PageCardViews = views;
            AppState = appState ?? new ScopedAppState();
        }

        /// <summary>What the page does when it renders again: it hands its tabs the period with the day running now.</summary>
        public void Show(ShownPeriod shown)
        {
            PageShownPeriod = shown;
            OnParametersSet();
        }

        public bool HasEras => Analysis.HasEras;

        public string Empty => NoErasText;

        public IReadOnlyList<EraRow> Rows => EraRows;

        public ErasChartModel ChartModel => Chart;

        public IReadOnlyList<EraDimension> Columns => Dimensions;

        public IReadOnlyList<EraDimension> Switch => ChartDimensions;

        public string? HintOf(EraDimension dimension) => ColumnHintOf(dimension);

        public string Format(EraDimension dimension, double value) => Writer.Format(dimension, value);

        public EraDimension Measure
        {
            get => SelectedDimension;
            init => SelectedDimension = value;
        }

        public DateTime LastWeek => Analysis.Periods[^1].Start;

        public double? LastEraVolume => Analysis.Eras[^1].LevelOf(EraDimension.Volume);

        public DateTime LastEraEnd => Analysis.Eras[^1].To;

        public bool EndsAtTheLastMessage => EndsChartAtTheLastMessage;

        public string Since => NoMessagesSinceText;

        public string EndNote => ChartEndNote;
    }
}
