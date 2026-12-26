using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public sealed class ComparedChatsTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    private static readonly DateTime CorpusEnd = new(2024, 12, 31, 22, 0, 0);

    private static ChatSummary Chat(string dialogId, int messagesCount, DialogKind kind = DialogKind.Private) =>
        Summaries.Chat(dialogId, messagesCount, kind, last: CorpusEnd) with { Name = $"Chat {dialogId}" };

    private static ChatSummary Busy() => Chat("a", 200) with
    {
        Owner = new ChatSummarySide { MessagesCount = 120, CharsCount = 600, TextMessagesCount = 10 },
        Others = new ChatSummarySide { MessagesCount = 80, CharsCount = 400, TextMessagesCount = 8 },
        All = new ChatSummarySide
        {
            MessagesCount = 200,
            CharsCount = 1000,
            MediaCounts = MediaCounts.Of((MediaType.Photo, 25), (MediaType.VoiceMsg, 3), (MediaType.VideoMsg, 2)),
            AudioCallsCount = 4,
            VideoCallsCount = 1,
            AudioCallsDurationSeconds = 3600,
            VideoCallsDurationSeconds = 60,
            MonthlyActivity = [Month(2024, 11, 50), Month(2024, 12, 150)],
        },
        FirstMessageDate = new DateTime(2024, 11, 1),
        ActiveDaysCount = 20,
        OwnerInitiativeSharePercentage = 60,
        OwnerPeerStyleSimilarity = 0.5,
        OwnerTurnGapMedian = TimeSpan.FromMinutes(2),
        OthersTurnGapMedian = TimeSpan.FromMinutes(1),
        LongestStreakDays = 5,
        LongestStreakStart = new DateTime(2024, 11, 2),
        LongestStreakEnd = new DateTime(2024, 11, 6),
        BiggestDayDate = new DateTime(2024, 12, 1),
        BiggestDayMessagesCount = 40,
    };

    private static ChatSummary Quiet() => Chat("b", 100) with
    {
        Owner = new ChatSummarySide { MessagesCount = 25, CharsCount = 100, TextMessagesCount = 5 },
        Others = new ChatSummarySide { MessagesCount = 75, CharsCount = 300, TextMessagesCount = 10 },
        All = new ChatSummarySide
        {
            MessagesCount = 100,
            CharsCount = 400,
            MonthlyActivity = [Month(2022, 5, 60), Month(2022, 6, 40)],
        },
        FirstMessageDate = new DateTime(2022, 5, 3),
        LastMessageDate = new DateTime(2022, 6, 30, 12, 0, 0),
        ActiveDaysCount = 40,
        LongestStreakDays = 2,
    };

    [Fact]
    public void TheRecordingsRow_NamesVoiceAlone_ForASourceWithoutVideoMessages()
    {
        // Arrange
        var voiceOnly = new GlobalPresentationContext(new GlobalAnalysisResult([Busy(), Quiet()], mediaTypes: MediaTypeSet.Of([MediaType.VoiceMsg])));

        // Act & Assert
        Row(Compare(voiceOnly, Busy(), Quiet()), "notes").Title.Should().Be("Voice messages");
        Row(Compare(Context(Busy(), Quiet()), Busy(), Quiet()), "notes").Title.Should().Be("Voice and video messages");
    }

    private static ChatSummaryMonthlyActivity Month(int year, int month, int messagesCount) =>
        new() { Year = year, Month = month, MessagesCount = messagesCount };

    private static ChatSummaryDailyCount Day(DateTime date, int messagesCount) =>
        new() { Date = date, MessagesCount = messagesCount };

    private static GlobalPresentationContext Context(params ChatSummary[] summaries) =>
        new(Summaries.Result(summaries));

    private static string Key(ChatSummary summary) => GlobalPresentationContext.ChatKey(summary);

    private static readonly DateOnly YearsLater = new(2026, 5, 20);

    private static ComparedChats Compare(GlobalPresentationContext context, params ChatSummary[] chats) => CompareOn(YearsLater, context, chats);

    private static ComparedChats CompareOn(DateOnly today, GlobalPresentationContext context, params ChatSummary[] chats) =>
        ComparedChats.For(context, [.. chats.Select(Key)], DayBoundary.Default, today) ?? throw new InvalidOperationException("Every chat is in the result.");

    private static ComparedChatsRow Row(ComparedChats comparison, string key) => comparison.Rows.Single(row => row.Key == key);

    private static bool IsSeparator(ComparedChatsRow row) => row.Title.Length == 0;

    private static IEnumerable<string> Texts(ComparedChatsRow row) => row.Cells.Select(cell => cell.Text);

    private static IEnumerable<bool> Largest(ComparedChatsRow row) => row.Cells.Select(cell => cell.IsLargest);

    [Fact]
    public void Rows_FollowTheGroupsOfThePrivateScope()
    {
        // Arrange & Act
        var comparison = Compare(Context(Busy(), Quiet()), Busy(), Quiet());

        // Assert
        comparison.Rows.Select(row => IsSeparator(row) ? "|" : row.Key).Should().Equal(
            "messages", "share", "recent", "activeDays", "perActiveDay", "|",
            "myShare", "myText", "initiative", "|",
            "avgLength", "style", "response", "|",
            "media", "notes", "calls", "|",
            "since", "last", "streak", "busiestMonth", "biggestDay");
        Row(comparison, "share").Title.Should().Be("Share of all messages");
        Row(comparison, "share").Hint.Should().Contain("private chat");
    }

    [Theory]
    [InlineData("messages", "200", "100", "2.00×")]
    [InlineData("share", "66.67%", "33.33%", "2.00×")]
    [InlineData("activeDays", "20", "40", "0.50×")]
    [InlineData("perActiveDay", "10.00", "2.50", "4.00×")]
    [InlineData("myShare", "60.00%", "25.00%", "2.40×")]
    [InlineData("myText", "60.00%", "25.00%", "2.40×")]
    [InlineData("avgLength", "60.00 / 50.00", "20.00 / 30.00", "—")]
    [InlineData("response", "2m / 1m", "— / —", "—")]
    [InlineData("media", "30", "0", "—")]
    [InlineData("notes", "5", "0", "—")]
    [InlineData("calls", "5 · 1h 1m", "0", "—")]
    [InlineData("since", "Nov 2024", "May 2022", "—")]
    [InlineData("last", "12/31/2024", "06/30/2022", "—")]
    [InlineData("streak", "5 days", "2 days", "2.50×")]
    [InlineData("busiestMonth", "Dec 2024 · 150", "May 2022 · 60", "—")]
    [InlineData("biggestDay", "12/01/2024 · 40", "—", "—")]
    public void Row_CarriesBothValuesAndTheirRatio(string key, string valueA, string valueB, string ratio)
    {
        // Arrange & Act
        var row = Row(Compare(Context(Busy(), Quiet()), Busy(), Quiet()), key);

        // Assert
        Texts(row).Should().Equal(valueA, valueB);
        row.Ratio.Should().Be(ratio);
        Largest(row).Should().NotContain(true, "between two chats the ratio compares them");
    }

    [Fact]
    public void Response_ReadsASubSecondMedianAsUnderASecond()
    {
        // Arrange
        var rapid = Busy() with
        {
            OwnerTurnGapMedian = TimeSpan.FromSeconds(0.5),
            OthersTurnGapMedian = TimeSpan.FromSeconds(1.5),
        };

        // Act
        var row = Row(Compare(Context(rapid, Quiet()), rapid, Quiet()), "response");

        // Assert
        row.Cells[0].Text.Should().Be("<1s / 2s");
    }

    [Fact]
    public void Calls_OfAChatWhoseAnsweredCallsKeptNoLength_ReadADashForTheirTime()
    {
        // Arrange
        var untimed = Quiet() with { All = Quiet().All with { AudioCallsCount = 2, CompletedCallsCount = 1 } };

        // Act
        var row = Row(Compare(Context(Busy(), untimed), Busy(), untimed), "calls");

        // Assert
        Texts(row).Should().Equal("5 · 1h 1m", "2 · —");
    }

    [Fact]
    public void Ratio_IsADash_WhenASideHasNoValue_OrIsZero()
    {
        // Arrange & Act
        var comparison = Compare(Context(Busy(), Quiet()), Busy(), Quiet());

        // Assert
        Row(comparison, "initiative").Cells[1].Text.Should().Be("—");
        Row(comparison, "initiative").Ratio.Should().Be("—");
        Row(comparison, "style").Cells[1].Text.Should().Be("—");
        Row(comparison, "style").Ratio.Should().Be("—");
        Row(comparison, "recent").Ratio.Should().Be("—", "the summaries carry no per-day counts");
    }

    [Fact]
    public void Ratio_DropsTheDecimalsFrom100Times_AndFloorsATinyRatio()
    {
        // Arrange
        var big = Chat("a", 22_752);
        var tiny = Chat("b", 1);
        var context = Context(big, tiny);

        // Act
        var forward = Row(Compare(context, big, tiny), "messages");
        var reversed = Row(Compare(context, tiny, big), "messages");

        // Assert
        forward.Ratio.Should().Be("22,752×");
        reversed.Ratio.Should().Be("<0.01×");
    }

    [Fact]
    public void Share_OfATinyChat_IsFloored_InsteadOfScientificNotation()
    {
        // Arrange
        var big = Chat("a", 200_000);
        var tiny = Chat("b", 1);

        // Act
        var row = Row(Compare(Context(big, tiny), big, tiny), "share");

        // Assert
        row.Cells[1].Text.Should().Be("<0.01%");
    }

    [Fact]
    public void AverageLength_IsADash_ForASideThatWroteNoText()
    {
        // Arrange
        var mediaOnly = Chat("b", 3) with
        {
            Owner = new ChatSummarySide { MessagesCount = 2 },
            Others = new ChatSummarySide { MessagesCount = 1, CharsCount = 38, TextMessagesCount = 1 },
        };

        // Act
        var row = Row(Compare(Context(Busy(), mediaOnly), Busy(), mediaOnly), "avgLength");

        // Assert
        row.Cells[1].Text.Should().Be("— / 38.00");
    }

    [Fact]
    public void Separators_AreUnnamedRowsWithEmptyCells()
    {
        // Arrange & Act
        var separators = Compare(Context(Busy(), Quiet()), Busy(), Quiet()).Rows.Where(IsSeparator).ToList();

        // Assert
        separators.Should().HaveCount(4);
        separators.Should().OnlyContain(row => row.Cells.All(cell => cell.Text == "") && row.Ratio == null);
        separators.Select(row => row.Key).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Cells_CarryTheStreakMonths_AndTheRecencyOfTheLastMessage()
    {
        // Arrange
        var busy = Summaries.LastActiveOn(Busy(), new DateTime(2024, 12, 31));
        var quiet = Summaries.LastActiveOn(Quiet(), new DateTime(2022, 6, 30, 12, 0, 0));

        // Act
        var comparison = Compare(Context(busy, quiet), busy, quiet);

        // Assert
        Row(comparison, "streak").Cells[0].Hint.Should().Be("Nov 2024");
        Row(comparison, "streak").Cells[1].Hint.Should().BeNull("the chat has no streak dates");
        Row(comparison, "last").Cells[0].Recency.Should().Be(RecencyClass.Active);
        Row(comparison, "last").Cells[1].Recency.Should().Be(RecencyClass.Dormant);
    }

    [Fact]
    public void LastMessage_NamesTheDayItFallsOn_NotTheClockDate()
    {
        // Arrange
        var lateNight = Busy() with { LastMessageDate = new DateTime(2025, 1, 1, 2, 0, 0) };

        // Act
        var comparison = Compare(Context(lateNight, Quiet()), lateNight, Quiet());

        // Assert
        Row(comparison, "last").Cells[0].Text.Should().Be("12/31/2024");
    }

    [Fact]
    public void RecentWindow_Counts365StatisticsDays_UpToTheScopesLastDay()
    {
        // The merged per-day counts end on 31 Dec 2024, so the window opens on 2 Jan 2024; the day before falls out.

        // Arrange
        var lastDay = new DateTime(2024, 12, 31);
        var a = Chat("a", 7) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 7,
                MessagesPerDay = [Day(lastDay.AddDays(-365), 1), Day(lastDay.AddDays(-364), 2), Day(lastDay, 4)],
            },
        };
        var b = Chat("b", 3) with
        {
            All = new ChatSummarySide { MessagesCount = 3, MessagesPerDay = [Day(new DateTime(2024, 6, 1), 3)] },
        };

        // Act
        var row = Row(Compare(Context(a, b), a, b), "recent");

        // Assert
        row.Title.Should().Be("Last 12 months (to 12/31/2024)");
        Texts(row).Should().Equal("6", "3");
        row.Ratio.Should().Be("2.00×");
    }

    [Fact]
    public void Months_ShareOneAxis_FromTheEarlierChatToTheCorpusEnd_ZeroFilled()
    {
        // Arrange
        var a = Chat("a", 12) with
        {
            All = new ChatSummarySide { MessagesCount = 12, MonthlyActivity = [Month(2020, 1, 5), Month(2020, 3, 7)] },
            LastMessageDate = new DateTime(2020, 3, 20),
        };
        var b = Chat("b", 4) with
        {
            All = new ChatSummarySide { MessagesCount = 4, MonthlyActivity = [Month(2020, 2, 4)] },
            LastMessageDate = new DateTime(2020, 4, 15),
        };

        // Act
        var months = Compare(Context(a, b), a, b).Months;

        // Assert
        months.Select(month => month.Label).Should().Equal("Jan 2020", "Feb 2020", "Mar 2020", "Apr 2020");
        months.Select(month => month.Messages).Should().BeEquivalentTo(
            new[] { new[] { 5, 0 }, [0, 4], [7, 0], [0, 0] },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void PartialMonths_MarkTheMonthOfTheLastActiveDay_AsInProgress_UntilItIsOver()
    {
        // Arrange
        var a = Chat("a", 12) with
        {
            All = new ChatSummarySide { MessagesCount = 12, MonthlyActivity = [Month(2020, 1, 5), Month(2020, 3, 7)], MessagesPerDay = [Day(new DateTime(2020, 1, 1), 5), Day(new DateTime(2020, 3, 20), 7)] },
            LastMessageDate = new DateTime(2020, 3, 20),
        };
        var b = Chat("b", 4) with
        {
            All = new ChatSummarySide { MessagesCount = 4, MonthlyActivity = [Month(2020, 2, 4)], MessagesPerDay = [Day(new DateTime(2020, 2, 3), 2), Day(new DateTime(2020, 4, 15), 2)] },
            LastMessageDate = new DateTime(2020, 4, 15),
        };

        // Act
        var partial = CompareOn(new DateOnly(2020, 4, 30), Context(a, b), a, b).PartialMonths;
        var over = CompareOn(new DateOnly(2020, 5, 1), Context(a, b), a, b).PartialMonths;

        // Assert
        partial.NotesByLabel.Should().ContainKey("Apr 2020").WhoseValue.Should().Contain("in progress");
        partial.NotesByLabel.Keys.Should().NotContain(["Feb 2020", "Mar 2020"]);
        over.NotesByLabel.Should().ContainKey("Apr 2020").WhoseValue.Should().Be("to 15 April");
    }

    [Fact]
    public void Colors_AreEachChatsOwn_WhenTheyDiffer()
    {
        // Arrange
        var context = Context(Busy(), Quiet());

        // Act
        var comparison = Compare(context, Quiet(), Busy());

        // Assert
        comparison.Chats.Select(chat => chat.Color).Should().Equal(
            context.ColorFor(context.RankedChats[1]), context.ColorFor(context.RankedChats[0]));
    }

    [Fact]
    public void Colors_GiveEveryChatFoldedOntoOthers_AChatColorNoOtherComparedChatDraws()
    {
        // Arrange
        var summaries = Enumerable.Range(0, UserColorsPalette.TopColorCount + 3)
            .Select(i => Chat(string.Create(CultureInfo.InvariantCulture, $"chat{i:00}"), 1000 - i))
            .ToArray();
        var context = Context(summaries);
        var busiest = context.ColorFor(context.RankedChats[0]);
        var second = context.ColorFor(context.RankedChats[1]);

        // Act
        var comparison = Compare(context, summaries[^1], summaries[1], summaries[^2], summaries[0], summaries[^3]);

        // Assert
        context.ColorFor(context.RankedChats[^1]).Should().Be(UserColorsPalette.Others, "the tail is grey on the page");
        comparison.Chats.Select(chat => chat.Color).Should().Equal(
            UserColorsPalette.ColorAt(4), second, UserColorsPalette.ColorAt(5), busiest, UserColorsPalette.ColorAt(6));
    }

    [Fact]
    public void Colors_GiveBothChatsOfAGreyPair_TheFirstChatColors()
    {
        // Arrange
        var summaries = Enumerable.Range(0, UserColorsPalette.TopColorCount + 2)
            .Select(i => Chat(string.Create(CultureInfo.InvariantCulture, $"chat{i:00}"), 1000 - i))
            .ToArray();
        var context = Context(summaries);

        // Act
        var comparison = Compare(context, summaries[^2], summaries[^1]);

        // Assert
        comparison.Chats.Select(chat => chat.Color).Should().Equal(UserColorsPalette.ColorAt(2), UserColorsPalette.ColorAt(3));
    }

    [Fact]
    public void ReversedPair_InvertsTheRatios()
    {
        // Arrange
        var context = Context(Busy(), Quiet());

        // Act
        var reversed = Compare(context, Quiet(), Busy());

        // Assert
        Row(reversed, "messages").Ratio.Should().Be("0.50×");
        Row(reversed, "perActiveDay").Ratio.Should().Be("0.25×");
        Row(reversed, "messages").Cells[0].Text.Should().Be("100");
        reversed.RatioHint.Should().StartWith("Chat b ÷ Chat a");
    }

    [Fact]
    public void For_IsNull_ForAKeyOutsideTheResult()
    {
        // Arrange
        var context = Context(Busy(), Quiet());

        // Act & Assert
        ComparedChats.For(context, [Key(Busy()), GlobalPresentationContext.ChatKey(DialogKind.Group, "b")], DayBoundary.Default, YearsLater).Should().BeNull();
    }

    [Fact]
    public void For_IsNull_ForFewerThanTwoChats_MoreThanFive_OrARepeatedOne()
    {
        // Arrange
        var summaries = Enumerable.Range(0, 6).Select(i => Chat($"chat{i}", 100 - i)).ToArray();
        var context = Context(summaries);
        var keys = summaries.Select(Key).ToList();

        // Act & Assert
        ComparedChats.For(context, keys[..1], DayBoundary.Default, YearsLater).Should().BeNull();
        ComparedChats.For(context, keys, DayBoundary.Default, YearsLater).Should().BeNull();
        ComparedChats.For(context, [keys[0], keys[1], keys[0]], DayBoundary.Default, YearsLater).Should().BeNull();
        ComparedChats.For(context, keys[..5], DayBoundary.Default, YearsLater).Should().NotBeNull();
    }

    private static ChatSummary Group(string dialogId, int messagesCount, double? gini) =>
        Chat(dialogId, messagesCount, DialogKind.Group) with
        {
            Owner = new ChatSummarySide { MessagesCount = messagesCount / 10 },
            ParticipantsCount = 19,
            OwnerMessagesRank = 3,
            GroupGini = gini,
        };

    [Fact]
    public void GroupScope_AddsTheGroupRows_AndDropsStyleSimilarityAndCalls()
    {
        // Arrange
        var a = Group("g1", 400, gini: 0.42);
        var b = Group("g2", 100, gini: null);

        // Act
        var comparison = Compare(Context(a, b), a, b);

        // Assert
        comparison.Rows.Select(row => IsSeparator(row) ? "|" : row.Key).Should().Equal(
            "messages", "share", "recent", "activeDays", "perActiveDay", "participants", "|",
            "myShare", "myText", "initiative", "myRank", "gini", "|",
            "avgLength", "response", "|",
            "media", "notes", "|",
            "since", "last", "streak", "busiestMonth", "biggestDay");
        Row(comparison, "share").Title.Should().Be("Share of all messages");
        Row(comparison, "share").Hint.Should().Contain("group");
        Row(comparison, "participants").Ratio.Should().Be("1.00×");
        Row(comparison, "myShare").Cells[0].Text.Should().Be("10.00%");
        Row(comparison, "myRank").Cells[0].Text.Should().Be("#3 of 19");
        Row(comparison, "myRank").Ratio.Should().Be("—");
        Row(comparison, "gini").Cells[0].Text.Should().Be("0.42");
        Row(comparison, "gini").Cells[1].Text.Should().Be("—");
        Row(comparison, "gini").Ratio.Should().Be("—");
    }

    [Fact]
    public void AGroupTheOwnerNeverWroteIn_HasAShareOfZero_InBothOfItsRows()
    {
        // Arrange
        var silent = Chat("g1", 400, DialogKind.Group) with
        {
            All = new ChatSummarySide { MessagesCount = 400, CharsCount = 9_000 },
            Owner = new ChatSummarySide(),
        };
        var spoken = Group("g2", 100, gini: null);

        // Act
        var comparison = Compare(Context(silent, spoken), silent, spoken);

        // Assert
        Row(comparison, "myShare").Cells[0].Text.Should().Be("0%");
        Row(comparison, "myText").Cells[0].Text.Should().Be("0%");
    }

    private static readonly MetricHelpContext LongerInitiativeGap =
        MetricHelpContext.Of(new StatisticsSettings { InitiativeGapHours = 8, DayStartHour = 5 });

    [Theory]
    [InlineData("perActiveDay", MetricKey.MessagesPerActiveDay)]
    [InlineData("initiative", MetricKey.MyInitiative)]
    [InlineData("style", MetricKey.StyleSimilarity)]
    [InlineData("streak", MetricKey.LongestStreak)]
    public void RowsOfAGlossaryMetric_ReadTheGlossaryText_UnderTheGivenSettings(string rowKey, MetricKey metric)
    {
        // Arrange & Act
        var row = Row(Compare(Context(Busy(), Quiet()), Busy(), Quiet()), rowKey);

        // Assert
        row.HintIn(LongerInitiativeGap).Should().Be(MetricHelp.Hint(metric, LongerInitiativeGap));
        row.HintSettingsHref.Should().Be(MetricHelp.SettingsHref(metric));
    }

    [Fact]
    public void GroupRows_ShareTheChatTableTexts()
    {
        // Arrange
        var a = Group("g1", 400, gini: 0.42);
        var b = Group("g2", 100, gini: 0.3);

        // Act
        var comparison = Compare(Context(a, b), a, b);

        // Assert
        Row(comparison, "gini").HintIn(LongerInitiativeGap)
            .Should().Be(MetricHelp.Hint(MetricKey.ContributionConcentration, LongerInitiativeGap));
        Row(comparison, "participants").HintIn(LongerInitiativeGap).Should().Be(ChatTableColumns.ParticipantsHint);
        Row(comparison, "participants").HintSettingsHref.Should().BeNull();
        Row(comparison, "initiative").HintIn(LongerInitiativeGap).Should().Contain("8 h");
    }

    private static ChatSummary Middling() => Chat("c", 150) with
    {
        Owner = new ChatSummarySide { MessagesCount = 30, CharsCount = 300, TextMessagesCount = 6 },
        Others = new ChatSummarySide { MessagesCount = 120, CharsCount = 900, TextMessagesCount = 12 },
        All = new ChatSummarySide
        {
            MessagesCount = 150,
            CharsCount = 1200,
            MediaCounts = MediaCounts.Of((MediaType.Photo, 30)),
            MonthlyActivity = [Month(2023, 1, 150)],
        },
        FirstMessageDate = new DateTime(2023, 1, 5),
        ActiveDaysCount = 15,
        LongestStreakDays = 5,
    };

    private static ComparedChats ThreeChats() => Compare(Context(Busy(), Quiet(), Middling()), Busy(), Quiet(), Middling());

    [Fact]
    public void TwoChats_HaveTheRatio_OnEveryRow()
    {
        // Arrange & Act
        var comparison = Compare(Context(Busy(), Quiet()), Busy(), Quiet());

        // Assert
        comparison.HasRatio.Should().BeTrue();
        comparison.Rows.Where(row => !IsSeparator(row)).Should().OnlyContain(row => row.Ratio != null);
    }

    [Fact]
    public void ThreeChats_HaveNoRatio_OnAnyRow()
    {
        // Arrange & Act
        var comparison = ThreeChats();

        // Assert
        comparison.HasRatio.Should().BeFalse();
        comparison.Rows.Should().OnlyContain(row => row.Ratio == null && row.Cells.Count == 3);
    }

    [Theory]
    [InlineData("messages", "200|100|150", "true|false|false")]
    [InlineData("activeDays", "20|40|15", "false|true|false")]
    [InlineData("perActiveDay", "10.00|2.50|10.00", "true|false|true")]
    [InlineData("media", "30|0|30", "true|false|true")]
    [InlineData("calls", "5 · 1h 1m|0|0", "true|false|false")]
    [InlineData("streak", "5 days|2 days|5 days", "true|false|true")]
    public void ThreeChats_MarkTheLargestValue_OfARowOfNumbers_InEveryChatHoldingIt(string key, string values, string largest)
    {
        // Arrange & Act
        var row = Row(ThreeChats(), key);

        // Assert
        Texts(row).Should().Equal(values.Split('|'));
        Largest(row).Should().Equal(largest.Split('|').Select(bool.Parse));
    }

    [Theory]
    [InlineData("avgLength")]
    [InlineData("response")]
    [InlineData("since")]
    [InlineData("last")]
    [InlineData("busiestMonth")]
    [InlineData("biggestDay")]
    public void ThreeChats_MarkNothing_OnARowThatDoesNotDivide(string key) =>
        Largest(Row(ThreeChats(), key)).Should().NotContain(true);

    [Fact]
    public void ThreeChats_MarkNothing_WhenAtMostOneChatHasAValue()
    {
        // Arrange & Act
        var comparison = ThreeChats();

        // Assert
        Texts(Row(comparison, "style")).Should().Equal("50.00%", "—", "—");
        Largest(Row(comparison, "style")).Should().NotContain(true, "a single value has nothing to stand out from");
        Texts(Row(comparison, "recent")).Should().Equal("—", "—", "—");
        Largest(Row(comparison, "recent")).Should().NotContain(true);
    }

    [Fact]
    public void ThreeChats_MarkNothing_WhenEveryValueIsZero()
    {
        // Arrange
        var silent = Chat("d", 50);

        // Act
        var row = Row(Compare(Context(Quiet(), Middling(), silent), Quiet(), Middling(), silent), "calls");

        // Assert
        Texts(row).Should().Equal("0", "0", "0");
        Largest(row).Should().NotContain(true);
    }

    [Fact]
    public void ThreeChats_MarkNothing_WhenEveryChatHoldsTheSameValue()
    {
        // Arrange
        var a = Group("g1", 400, gini: 0.42);
        var b = Group("g2", 100, gini: 0.2);
        var c = Group("g3", 200, gini: 0.3);

        // Act
        var row = Row(Compare(Context(a, b, c), a, b, c), "participants");

        // Assert
        Texts(row).Should().Equal("19", "19", "19");
        Largest(row).Should().NotContain(true);
    }

    [Fact]
    public void ThreeChats_ShareOneMonthAxis_FromTheEarliestChatToTheCorpusEnd()
    {
        // Arrange & Act
        var months = ThreeChats().Months;

        // Assert
        months[0].Label.Should().Be("May 2022");
        months[^1].Label.Should().Be("Dec 2024");
        months.Should().OnlyContain(month => month.Messages.Count == 3);
        months.Single(month => month.Label == "Jan 2023").Messages.Should().Equal(0, 0, 150);
        months.Single(month => month.Label == "Dec 2024").Messages.Should().Equal(150, 0, 0);
    }

    [Fact]
    public void FiveGroups_LeaveOutCalls_AsTwoDo()
    {
        // Arrange
        var groups = Enumerable.Range(1, 5).Select(i => Group($"g{i}", 100 * i, gini: 0.1 * i)).ToArray();

        // Act
        var comparison = Compare(Context(groups), groups);

        // Assert
        comparison.Chats.Should().HaveCount(5);
        comparison.Rows.Select(row => row.Key).Should().NotContain("calls").And.NotContain("style");
        Largest(Row(comparison, "messages")).Should().Equal(false, false, false, false, true);
    }
}
