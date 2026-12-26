using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class WordsStatisticsTabCardsTests
{
    private const int EnoughPerYear = StatisticsConstants.TextHabits.MinTextMessagesForShare;
    private const int MinEmoji = StatisticsConstants.EmojiVariety.MinUses;

    [Fact]
    public void SmileyChips_PrivateChat_GiveARowPerPersonWithTheirMostUsedFirst()
    {
        // Arrange
        List<Message> messages =
        [
            .. Texts("u1", 2024, 3, "да)"),
            .. Texts("u1", 2024, 1, "ок :)"),
            .. Texts("u2", 2024, 2, "ха xD"),
        ];
        var tab = new TestTab(Private(messages));

        // Act
        var rows = tab.GetSmileyChipRows();

        // Assert
        rows.Select(row => row.Name).Should().Equal("Alice A", "Bob B");
        rows[0].Chips.Should().Equal((")", 3), (":)", 1));
        rows[1].Chips.Should().Equal(("xD", 2));
    }

    [Fact]
    public void SmileyChips_Group_GiveOneRowOfTheWholeChat()
    {
        // Arrange
        List<Message> messages = [.. Texts("u1", 2024, 2, "да)"), .. Texts("u2", 2024, 1, "нет)"), .. Texts("u3", 2024, 1, "хм :(")];
        var tab = new TestTab(Group(messages, "u1", "u2", "u3"));

        // Act
        var rows = tab.GetSmileyChipRows();

        // Assert
        rows.Should().ContainSingle();
        rows[0].Name.Should().Be("Whole chat");
        rows[0].Chips.Should().Equal((")", 3), (":(", 1));
    }

    [Fact]
    public void SmileyYearChart_LeavesAPersonsYearBlankBelowTheMinimumOfTheirTextMessages()
    {
        // Arrange — Bob wrote too little in 2024 for a share.
        List<Message> messages =
        [
            .. Texts("u1", 2023, EnoughPerYear, "да)"),
            .. Texts("u1", 2024, EnoughPerYear, "нет"),
            .. Texts("u2", 2023, EnoughPerYear, "нет"),
            .. Texts("u2", 2024, EnoughPerYear - 1, "да)"),
        ];
        var tab = new TestTab(Private(messages));

        // Act
        var chart = tab.GetSmileyYearChart();

        // Assert
        tab.GetHasSmileyYearChart().Should().BeTrue();
        chart.Series.Select(series => series.Name).Should().Equal("Alice A", "Bob B");
        chart.Colors.Should().HaveCount(2);
        chart.Series[0].Points.Select(point => point.Share).Should().Equal(100, 0);
        chart.Series[1].Points.Select(point => point.Share).Should().Equal(0, null);
    }

    [Fact]
    public void SmileyYearChart_WithASingleYearOfShares_IsNotShown()
    {
        // Arrange — 2022 and 2025 hold too few messages, so only 2023 has a share.
        List<Message> messages =
        [
            .. Texts("u1", 2022, 3, "да)"),
            .. Texts("u1", 2023, EnoughPerYear, "да)"),
            .. Texts("u2", 2023, EnoughPerYear, "нет"),
            .. Texts("u2", 2025, 3, "нет"),
        ];
        var tab = new TestTab(Private(messages));

        // Act
        var chart = tab.GetSmileyYearChart();

        // Assert
        tab.GetHasSmileyYearChart().Should().BeFalse();
        chart.Series.Should().OnlyContain(series => series.Points.Count == 1);
    }

    [Fact]
    public void SmileyYearChart_WithoutAnyYearOfShares_IsEmptyAndNotShown()
    {
        // Arrange
        var tab = new TestTab(Private([.. Texts("u1", 2024, 2, "да)"), .. Texts("u2", 2024, 2, "нет")]));

        // Act
        var chart = tab.GetSmileyYearChart();

        // Assert
        tab.GetHasSmileyYearChart().Should().BeFalse();
        chart.Series.Should().OnlyContain(series => series.Points.Count == 0);
    }

    [Fact]
    public void SmileyYearChart_Group_DrawsTheMembersWithTheMostSmileys_ThatHaveAShareInAnyYear()
    {
        // Arrange — u1…u5 write a lot with a few smileys, more of them each; u6 writes less, every message with one;
        // u7 has many smileys but never enough text messages in a year for a share.
        string[] ids = ["u1", "u2", "u3", "u4", "u5", "u6", "u7"];
        var messages = new List<Message>();
        foreach (int year in new[] { 2023, 2024 })
        {
            for (int index = 0; index < 5; index++)
            {
                messages.AddRange(Texts(ids[index], year, EnoughPerYear + 20, "нет"));
                messages.AddRange(Texts(ids[index], year, (index + 1) * 2, "да)"));
            }

            messages.AddRange(Texts("u6", year, EnoughPerYear, "да)"));
            messages.AddRange(Texts("u7", year, EnoughPerYear - 20, "да)"));
        }

        var tab = new TestTab(Group(messages, ids));

        // Act
        var chart = tab.GetSmileyYearChart();

        // Assert
        tab.GetHasSmileyYearChart().Should().BeTrue();
        chart.Series.Select(series => series.Name).Should().Equal("U6", "U5", "U4", "U3", "U2");
        chart.Colors.Should().HaveCount(StatisticsDisplayConstants.Words.SmileyTrendMembers);
        tab.GetSmileyYearNote().Should().EndWith("The 5 members with the most text smileys are drawn.");
    }

    [Fact]
    public void SmileyYearNote_NamesOneDrawnMemberInTheSingular()
    {
        // Arrange — only u1 ever writes a text smiley.
        string[] ids = ["u1", "u2", "u3"];
        var messages = new List<Message>();
        foreach (int year in new[] { 2023, 2024 })
        {
            messages.AddRange(Texts("u1", year, EnoughPerYear, "да)"));
            messages.AddRange(Texts("u2", year, EnoughPerYear, "нет"));
            messages.AddRange(Texts("u3", year, EnoughPerYear, "нет"));
        }

        var tab = new TestTab(Group(messages, ids));

        // Act
        var note = tab.GetSmileyYearNote();

        // Assert
        note.Should().EndWith("The 1 member with the most text smileys is drawn.");
    }

    [Fact]
    public void EmojiVariety_ChatBelowTheMinimumOfEmoji_HasNoCard()
    {
        // Arrange
        var tab = new TestTab(Private([.. Emoji("u1", MinEmoji - 2, kinds: 3), .. Emoji("u2", 1, kinds: 1)]));

        // Assert
        tab.GetHasEmojiVariety().Should().BeFalse();
    }

    [Fact]
    public void EmojiVariety_PersonBelowTheMinimum_KeepsCountsAndShowsNoMeasures()
    {
        // Arrange — Alice alone reaches the minimum, with her emoji used equally often.
        var tab = new TestTab(Private([.. Emoji("u1", MinEmoji, kinds: 3), .. Emoji("u2", 4, kinds: 2)]));

        // Act
        var rows = tab.GetEmojiVarietyRows();
        var alice = tab.User("u1");
        var bob = tab.User("u2");

        // Assert
        tab.GetHasEmojiVariety().Should().BeTrue();
        rows.Select(row => row.StatName).Should().Equal("Emoji used", "Different emoji", "Effective number", "Top 5 share");
        rows.Select(row => row.ValueFunc(alice)).Should().Equal("30", "3", NumberFormat.Decimal1(3), NumberFormat.Percent(1));
        rows.Select(row => row.ValueFunc(bob)).Should().Equal("4", "2", Placeholder.Missing, Placeholder.Missing);
    }

    [Fact]
    public void EmojiVariety_Group_RanksMembersUnderTheWholeChatsLine()
    {
        // Arrange
        List<Message> messages = [.. Emoji("u1", 6, kinds: 2), .. Emoji("u2", MinEmoji, kinds: 3), .. Texts("u3", 2024, 2, "нет")];
        var tab = new TestTab(Group(messages, "u1", "u2", "u3"));

        // Act
        var breakdown = tab.GetEmojiVarietyBreakdown();

        // Assert
        tab.GetHasEmojiVariety().Should().BeTrue();
        tab.GetChatEmojiVarietyCaption().Should().StartWith("Whole chat: 36 emoji, 3 different, effective number ");
        breakdown.Rows.Select(row => row.Name).Should().StartWith(["U2", "U1"]);
    }

    private static DialogAnalysisResult Private(IReadOnlyCollection<Message> messages) =>
        Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());

    private static DialogAnalysisResult Group(IReadOnlyCollection<Message> messages, params string[] ids) =>
        new("g", "Group", messages, TestUsers.Named(ids), new StatisticsConfiguration(), DialogKind.Group);

    private static IEnumerable<Message> Texts(string from, int year, int count, string text) =>
        Enumerable.Range(0, count).Select(index =>
            TestMessages.Text($"{from}-{year}-{text}-{index}", from, new DateTime(year, 3, 1, 12, 0, 0).AddHours(index), text));

    private static IEnumerable<Message> Emoji(string from, int count, int kinds) =>
        Enumerable.Range(0, count).Select(index => TestMessages.Text(
            $"{from}-emoji-{index}", from, new DateTime(2024, 6, 1, 9, 0, 0).AddMinutes(index),
            $"ок {char.ConvertFromUtf32(0x1F600 + index % kinds)}"));

    private sealed class TestTab : WordsStatisticsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public IReadOnlyList<SmileyChipRow> GetSmileyChipRows() => SmileyChipRows;

        public MemberShareChart GetSmileyYearChart() => SmileyYearChart;

        public bool GetHasSmileyYearChart() => HasSmileyYearChart;

        public string GetSmileyYearNote() => SmileyYearNote;

        public bool GetHasEmojiVariety() => HasEmojiVariety;

        public IReadOnlyList<TableStatItem> GetEmojiVarietyRows() => EmojiVarietyRows;

        public GroupBreakdown GetEmojiVarietyBreakdown() => EmojiVarietyBreakdown;

        public string GetChatEmojiVarietyCaption() => ChatEmojiVarietyCaption;

        public UserMessagesStatistics User(string id) => Statistics.UsersStatistics.Single(user => user.User?.Id == id);
    }
}
