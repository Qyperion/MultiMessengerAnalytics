using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class WritingAnalysisTabTests
{
    private const string English = "The quick brown fox jumps over the lazy dog while the sun slowly sets behind the distant hills.";

    private const string Ukrainian =
        "Сьогодні зранку ми довго гуляли парком, розмовляли про подорожі та плани на наступний рік, а потім пили каву.";

    private static List<Message> Written(DateTime start, params (string AuthorId, string Text, int Count)[] runs)
    {
        var messages = new List<Message>();
        foreach (var (authorId, text, count) in runs)
        {
            for (int i = 0; i < count; i++)
            {
                int index = messages.Count;
                messages.Add(TestMessages.Text($"{index + 1}", authorId, start.AddMinutes(index), text));
            }
        }

        return messages;
    }

    [Fact]
    public void DetectedLanguages_AllColumn_WeighsTheParticipantsOwnSharesByTheirTextMessages()
    {
        // Arrange — Alice writes thirty messages in English, Bob ten in Ukrainian.
        var messages = Written(new DateTime(2024, 1, 5, 10, 0, 0), ("u1", English, 30), ("u2", Ukrainian, 10));
        var stats = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());
        var expected = MemberLanguages.WeightedByText(ComparisonColumns.Participants(stats.UsersStatistics)
            .Select(user => (user.WritingAnalysis.LanguageStatistics.DetectedLanguages, user.CountStatistics.TextMessagesCount)));

        // Act
        var rows = new LanguagesProbe(stats).Rows;

        // Assert
        using var _ = new AssertionScope();
        expected.Select(language => language.Language).Should().Contain(["English", "Ukrainian"]);
        rows.Select(row => row.StatName).Should().Contain(expected.Select(language => language.Language));
        foreach (var language in expected)
        {
            var row = rows.Single(item => item.StatName == language.Language);
            row.Magnitude!(stats.WholeDialogStatistics).Should().BeApproximately(language.Fraction, 1e-9);
        }
        rows.Single(row => row.StatName == "English").Magnitude!(stats.WholeDialogStatistics).Should().BeApproximately(0.75, 0.02);
    }

    [Fact]
    public void DetectedLanguages_ALanguageOfAFewMessages_JoinsOtherUndetermined_AndAShareASideLacksReadsADash()
    {
        // Arrange — Alice writes thirty messages in English, Bob two in Ukrainian: too few to name his language.
        var messages = Written(new DateTime(2024, 1, 5, 10, 0, 0), ("u1", English, 30), ("u2", Ukrainian, 2));
        var stats = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());
        var alice = stats.UsersStatistics.Single(user => user.User?.Id == "u1");
        var bob = stats.UsersStatistics.Single(user => user.User?.Id == "u2");

        // Act
        var rows = new LanguagesProbe(stats).Rows;

        // Assert
        using var _ = new AssertionScope();
        rows.Select(row => row.StatName).Should().Equal("English", DetectedLanguageRows.OtherName);
        rows[0].ValueFunc(bob).Should().Be(Placeholder.Missing);
        rows[1].ValueFunc(alice).Should().Be(Placeholder.Missing);
        rows[1].ValueFunc(bob).Should().Be(NumberFormat.Percent(1));
        rows[1].Magnitude.Should().BeNull();
    }

    [Fact]
    public void ASideWithoutText_ReadsADashInEveryShareAndMean_WithADashRatio_AndKeepsItsCountsAtZero()
    {
        // Arrange — Alice writes, Bob sends only media.
        var start = new DateTime(2024, 1, 5, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", start, "Hello there, my friend. How are you?"),
            TestMessages.Text("2", "u2", start.AddMinutes(1), string.Empty),
            TestMessages.Text("3", "u1", start.AddMinutes(2), "Sure, see you at noon!!"),
        ];
        var probe = new TablesProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));
        var (alice, bob) = (probe.Participant("u1"), probe.Participant("u2"));
        string[] measured =
        [
            "Average sentence length", "Commas %", "First sentences uppercase %", "First messages uppercase %",
            "Multi-punctuation messages %", "Shouting messages %", "Stretching messages %",
        ];

        // Act
        var rows = probe.Rows;

        // Assert
        using var _ = new AssertionScope();
        foreach (var row in rows.Where(row => measured.Contains(row.StatName)))
        {
            row.ValueFunc(bob).Should().Be(Placeholder.Missing, row.StatName);
            row.ValueFunc(alice).Should().NotBe(Placeholder.Missing, row.StatName);
            ParticipantRatio.Format(row, alice, bob).Should().Be(Placeholder.Missing, row.StatName);
        }
        rows.Select(row => row.StatName).Should().Contain(measured);
        rows.Where(row => !measured.Contains(row.StatName)).Should().OnlyContain(row => row.ValueFunc(bob) == "0");
    }

    [Fact]
    public void ASharePerMessage_IsSaidToBeOfTheMessagesWithTextBesidesLinks()
    {
        // Arrange & Act
        var rows = new TablesProbe(Analyses.Private()).Rows;

        // Assert
        rows.Where(row => row.StatName.EndsWith(" messages %", StringComparison.Ordinal) && !row.StatName.Contains("uppercase"))
            .Should().HaveCount(3).And.OnlyContain(row => row.Tooltip != null && row.Tooltip.StartsWith("Share of messages with text besides links that "));
    }

    private const int EnoughForAShare = StatisticsConstants.TextHabits.MinTextMessagesForShare;

    private static IEnumerable<Message> Texts(string from, int year, int count, params TextEntityType[] marks) =>
        Enumerable.Range(0, count).Select(index => new Message
        {
            MessageId = $"{from}-{year}-{string.Join('+', marks)}-{index}",
            FromId = from,
            Date = new DateTime(year, 3, 1, 12, 0, 0).AddMinutes(index),
            Text = "hello world",
            Entities = [.. marks.Select(mark => new TextEntity { Type = mark, Offset = 0, Length = 5 })],
        });

    private static DialogAnalysisResult Group(IReadOnlyCollection<Message> messages, params string[] ids) =>
        new("g", "Group", messages, TestUsers.Named(ids), new StatisticsConfiguration(), DialogKind.Group);

    [Fact]
    public void FormattingCard_IsShown_OnlyForASourceThatMarksItsText_AndAChatWithFormatting()
    {
        // Arrange
        List<Message> formatted = [.. Texts("u1", 2024, 1, TextEntityType.Bold), .. Texts("u2", 2024, 1)];
        var withFormatting = Analyses.PrivateChat("p", "Private", formatted, TestUsers.AliceAndBob());
        var plain = Analyses.PrivateChat("p", "Private", [.. Texts("u1", 2024, 1), .. Texts("u2", 2024, 1)], TestUsers.AliceAndBob());

        // Act & Assert
        new FormattingProbe(withFormatting).ShowsCard.Should().BeTrue();
        new FormattingProbe(plain).ShowsCard.Should().BeFalse();
        var unmarked = new FormattingProbe(withFormatting, ProviderSets.AllData & ~ProviderData.Formatting);
        unmarked.ShowsCard.Should().BeFalse();
        unmarked.TabNote.Should().Be(ProviderSets.NoteFor(ProviderData.Formatting));
        new FormattingProbe(withFormatting, ProviderSets.AllData).TabNote.Should().BeNull();
    }

    [Fact]
    public void FormattingRows_PrivateChat_GiveTheShareThenTheCount_OfTheKindsTheChatUses_AndTheCountAloneBelowTheMinimum()
    {
        // Arrange — Alice wrote enough for a share, Bob did not.
        List<Message> messages =
        [
            .. Texts("u1", 2024, EnoughForAShare - 1),
            .. Texts("u1", 2024, 1, TextEntityType.Bold, TextEntityType.Code),
            .. Texts("u2", 2024, 2, TextEntityType.Code),
        ];
        var tab = new FormattingProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var rows = tab.Rows;

        // Assert
        rows.Select(row => row.StatName).Should().Equal("Bold", "Code", "Any formatting");
        string share = NumberFormat.Percent(1.0 / EnoughForAShare);
        rows.Select(row => row.ValueFunc(tab.Participant("u1"))).Should().Equal($"{share} · 1", $"{share} · 1", $"{share} · 1");
        rows.Select(row => row.ValueFunc(tab.Participant("u2"))).Should().Equal("0", "2", "2");
    }

    [Fact]
    public void FormattingBreakdown_Group_CountsMessagesByKind_AndSaysTheWholeChatInOneLine()
    {
        // Arrange — the third member formats nothing and gets no row.
        List<Message> messages =
        [
            .. Texts("u1", 2024, EnoughForAShare - 2),
            .. Texts("u1", 2024, 2, TextEntityType.Bold),
            .. Texts("u2", 2024, 1, TextEntityType.Italic),
            .. Texts("u3", 2024, 4),
        ];
        var tab = new FormattingProbe(Group(messages, "u1", "u2", "u3"));

        // Act
        var breakdown = tab.Breakdown;

        // Assert
        breakdown.ColumnTitles.Should().Equal("Any formatting", "Share of text messages", "Bold", "Italic");
        breakdown.Rows.Select(row => row.Cells).Should().BeEquivalentTo(
            new[]
            {
                new[] { "2", NumberFormat.Percent(2.0 / EnoughForAShare), "2", "0" },
                ["1", BreakdownColumn.BlankCell, "0", "1"],
            },
            options => options.WithStrictOrdering());
        int texts = EnoughForAShare + 5;
        tab.WholeChatLine.Should().Be(
            $"Whole chat: 3 of {NumberFormat.Integer(texts)} text messages carry formatting ({NumberFormat.Percent(3.0 / texts)}).");
        tab.Note.Should().Be("Text messages that carry formatting, by member and by kind.");
    }

    [Fact]
    public void FormattingYearChart_DrawsALinePerPerson_AndLeavesAThinYearBlank()
    {
        // Arrange — Bob wrote too little in 2024 for a share.
        List<Message> messages =
        [
            .. Texts("u1", 2023, EnoughForAShare, TextEntityType.Bold),
            .. Texts("u1", 2024, EnoughForAShare),
            .. Texts("u2", 2023, EnoughForAShare),
            .. Texts("u2", 2024, EnoughForAShare - 1, TextEntityType.Bold),
        ];
        var tab = new FormattingProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var chart = tab.YearChart;

        // Assert
        tab.ShowsYearChart.Should().BeTrue();
        chart.Series.Select(series => series.Name).Should().Equal("Alice A", "Bob B");
        chart.Series[0].Points.Select(point => point.Share).Should().Equal(100, 0);
        chart.Series[1].Points.Select(point => point.Share).Should().Equal(0, null);
        tab.YearNote.Should().Be(
            $"Of each person's text messages that year, the share with any formatting; a year with fewer than {EnoughForAShare} of their text messages is left blank, " +
            $"and a person with fewer than {StatisticsDisplayConstants.Writing.MinFormattedMessagesForTrend} formatted messages is not drawn.");
    }

    [Fact]
    public void FormattingYearChart_WithAShareInOneYearOnly_IsNotDrawn()
    {
        // Arrange
        List<Message> messages = [.. Texts("u1", 2024, EnoughForAShare, TextEntityType.Bold), .. Texts("u2", 2023, 3)];

        // Act
        var tab = new FormattingProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Assert
        tab.ShowsCard.Should().BeTrue();
        tab.ShowsYearChart.Should().BeFalse();
    }

    [Fact]
    public void FormattingYearChart_Group_DrawsTheFirstFiveOfTheTableThatHaveAShare_AndSaysSo()
    {
        // Arrange — seven members format in N messages a year each; the busiest formatter writes too little for a share.
        string[] ids = ["u1", "u2", "u3", "u4", "u5", "u6", "u7", "u8"];
        var messages = new List<Message>();
        foreach (var year in new[] { 2023, 2024 })
        {
            for (int index = 0; index < 7; index++)
            {
                messages.AddRange(Texts(ids[index], year, EnoughForAShare));
                messages.AddRange(Texts(ids[index], year, index + 1, TextEntityType.Bold));
            }

            messages.AddRange(Texts("u8", year, 20, TextEntityType.Bold));
        }

        var tab = new FormattingProbe(Group(messages, ids));

        // Act
        var chart = tab.YearChart;

        // Assert
        chart.Series.Should().HaveCount(5);
        chart.Series.Select(series => series.Name).Should().NotContain(name => name.Contains("u8", StringComparison.Ordinal));
        chart.Colors.Should().HaveCount(5);
        tab.YearNote.Should().EndWith("The 5 members with the most formatted messages are drawn.");
    }

    [Fact]
    public void FormattingYearChart_LeavesOutAPersonWithAStrayFormattedMessage_AndIsNotDrawnWhenNobodyIsLeft()
    {
        // Arrange — Bob formats one message, Alice five.
        List<Message> stray =
        [
            .. Texts("u1", 2023, EnoughForAShare),
            .. Texts("u1", 2024, EnoughForAShare),
            .. Texts("u2", 2023, EnoughForAShare),
            .. Texts("u2", 2024, EnoughForAShare - 1),
            .. Texts("u2", 2024, 1, TextEntityType.Bold),
        ];
        List<Message> habit = [.. stray, .. Texts("u1", 2023, StatisticsDisplayConstants.Writing.MinFormattedMessagesForTrend, TextEntityType.Code)];

        // Act
        var strayOnly = new FormattingProbe(Analyses.PrivateChat("p", "Private", stray, TestUsers.AliceAndBob()));
        var withHabit = new FormattingProbe(Analyses.PrivateChat("p", "Private", habit, TestUsers.AliceAndBob()));

        // Assert
        strayOnly.ShowsCard.Should().BeTrue();
        strayOnly.ShowsYearChart.Should().BeFalse();
        withHabit.YearChart.Series.Select(series => series.Name).Should().Equal("Alice A");
    }

    [Fact]
    public void FormattingYearChart_OfSharesUnderOnePercent_TicksAtRoundStepsWithTwoDecimals()
    {
        // Arrange — five formatted messages of two thousand, then of five thousand: 0.25 % and 0.1 %.
        int formatted = StatisticsDisplayConstants.Writing.MinFormattedMessagesForTrend;
        List<Message> messages =
        [
            .. Texts("u1", 2023, 2000 - formatted),
            .. Texts("u1", 2023, formatted, TextEntityType.Bold),
            .. Texts("u1", 2024, 5000 - formatted),
            .. Texts("u1", 2024, formatted, TextEntityType.Bold),
        ];
        var tab = new FormattingProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var axis = tab.YearOptions.Yaxis[0];

        // Assert
        axis.Max.Should().Be(0.25);
        axis.Labels.Formatter.Should().Be(ApexFormatterJs.FixedDecimals(2));
    }

    [Fact]
    public void RapidFire_ListsOnlyThoseWhoFiredABurst()
    {
        // Arrange — Alice sends three short messages seconds apart, Bob answers once.
        var start = new DateTime(2024, 1, 5, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", start, "ok"),
            TestMessages.Text("2", "u1", start.AddSeconds(10), "wait"),
            TestMessages.Text("3", "u1", start.AddSeconds(20), "yes"),
            TestMessages.Text("4", "u2", start.AddMinutes(5), "fine"),
        ];

        // Act
        var rows = new RapidFireProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob())).Rows;

        // Assert
        rows.Select(row => row.UserId).Should().Equal("u1");
    }

    [Fact]
    public void RapidFire_WithoutABurst_HasNoRow_AndSaysSoInASentence()
    {
        // Arrange
        var start = new DateTime(2024, 1, 5, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", start, "ok"),
            TestMessages.Text("2", "u2", start.AddMinutes(5), "fine"),
        ];

        // Act
        var tab = new RapidFireProbe(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Assert
        tab.Rows.Should().BeEmpty();
        tab.EmptyText.Should().Be("No rapid-fire bursts in this chat.");
    }

    private sealed class RapidFireProbe : WritingAnalysisTabComponent
    {
        public RapidFireProbe(DialogAnalysisResult stats) => Statistics = stats;

        public IReadOnlyList<RapidFireUserResult> Rows => RapidFireRows;

        public string EmptyText => NoRapidFireText;
    }

    private sealed class FormattingProbe : WritingAnalysisTabComponent
    {
        public FormattingProbe(DialogAnalysisResult stats, ProviderData? data = null)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            if (data is not { } provided)
                return;

            Statistics = stats.ToldOnly(provided);
            AppState = ProviderAppState.Telling(provided);
        }

        public bool ShowsCard => HasFormatting;

        public string? TabNote => LeftOutNote;

        public string Note => FormattingNote;

        public IReadOnlyList<TableStatItem> Rows => FormattingRows;

        public GroupBreakdown Breakdown => FormattingBreakdown;

        public string WholeChatLine => FormattingWholeChatLine;

        public MemberShareChart YearChart => FormattingYearChart;

        public bool ShowsYearChart => HasFormattingYearChart;

        public string YearNote => FormattingYearNote;

        public ApexCharts.ApexChartOptions<MemberSharePoint> YearOptions => FormattingYearOptions;

        public UserMessagesStatistics Participant(string id) =>
            Statistics.UsersStatistics.Single(user => user.User?.Id == id);
    }

    private sealed class LanguagesProbe : WritingAnalysisTabComponent
    {
        public LanguagesProbe(DialogAnalysisResult stats) => Statistics = stats;

        public IReadOnlyList<TableStatItem> Rows => LanguageStats;
    }

    private sealed class TablesProbe : WritingAnalysisTabComponent
    {
        public TablesProbe(DialogAnalysisResult stats) => Statistics = stats;

        public IReadOnlyList<TableStatItem> Rows => [.. TableStats, .. MultiPunctuationStats, .. EmphasisStats];

        public UserMessagesStatistics Participant(string id) =>
            Statistics.UsersStatistics.Single(user => user.User?.Id == id);
    }
}
