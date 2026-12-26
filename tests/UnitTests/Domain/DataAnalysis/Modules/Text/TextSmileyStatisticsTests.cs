using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class TextSmileyStatisticsTests
{
    private const int MinPerYear = StatisticsConstants.TextHabits.MinTextMessagesForShare;

    [Fact]
    public void EmptyChat_HasNoShareAndNoYears()
    {
        // Act
        var statistics = Of();

        // Assert
        statistics.TextMessagesCount.Should().Be(0);
        statistics.MessagesWithSmileyShare.Should().BeNull();
        statistics.TopSmileys.Should().BeEmpty();
        statistics.ByYear.Should().BeEmpty();
    }

    [Theory]
    [InlineData("ok :)", ":)")]
    [InlineData("ok :-)", ":)")]
    [InlineData("ok :)))", ":)")]
    [InlineData("xD", "xD")]
    [InlineData("nice :DDD", ":D")]
    [InlineData("sure :p", ":P")]
    [InlineData("hm ^^", "^^")]
    [InlineData("sad :-(", ":(")]
    public void WesternSmiley_CountsUnderItsNormalForm(string text, string smiley)
    {
        // Act
        var statistics = Of(text);

        // Assert
        statistics.TopSmileys.Should().ContainSingle().Which.Should().Be(new SmileyCount(smiley, 1));
    }

    [Theory]
    [InlineData("привет)")]
    [InlineData("привет )))")]
    [InlineData(")")]
    [InlineData("а ты?)")]
    [InlineData("Спасибо!)")]
    [InlineData("ладно), пошли")]
    public void BracketRun_AfterALetterASpaceOrAQuestionOrExclamationMark_IsOneSmiley(string text)
    {
        // Act
        var statistics = Of(text);

        // Assert
        statistics.TopSmileys.Should().ContainSingle().Which.Should().Be(new SmileyCount(")", 1));
    }

    [Theory]
    [InlineData("1) first 2) second")]
    [InlineData("на 17:00)")]
    [InlineData("4 7 8 10(?)")]
    [InlineData("(как обычно)")]
    [InlineData("функция f(x)")]
    [InlineData("встреча в 10:30")]
    [InlineData("версия :3000")]
    [InlineData("https://example.com/a_(b)")]
    public void Bracket_AfterADigitOrClosingAnOpenOne_AndColonsOfTimesAndLinks_AreNotSmileys(string text)
    {
        // Act
        var statistics = Of(text);

        // Assert
        statistics.MessagesWithSmileyCount.Should().Be(0);
        statistics.TopSmileys.Should().BeEmpty();
    }

    [Fact]
    public void BracketRun_LongerThanTheBracketsItCloses_LeavesASmiley()
    {
        // Act
        var statistics = Of("(шутка))");

        // Assert
        statistics.TopSmileys.Should().ContainSingle().Which.Should().Be(new SmileyCount(")", 1));
    }

    [Fact]
    public void Share_CountsMessagesNotSmileys()
    {
        // Arrange — the minimum of text messages, half of them with a smiley or two.
        var texts = Enumerable.Range(0, MinPerYear).Select(index => (index % 4) switch
        {
            0 => "да) и нет)",
            1 => "просто текст",
            2 => "хм :)",
            _ => "ещё текст",
        }).ToArray();

        // Act
        var statistics = Of(texts);

        // Assert
        statistics.TextMessagesCount.Should().Be(MinPerYear);
        statistics.MessagesWithSmileyCount.Should().Be(MinPerYear / 2);
        statistics.MessagesWithSmileyShare.Should().Be(0.5);
        statistics.TopSmileys.Select(smiley => smiley.Smiley).Should().Equal(")", ":)");
    }

    [Fact]
    public void Share_IsBlankBelowTheMinimumOfTextMessages_WhileTheCountStays()
    {
        // Act
        var statistics = Of(Enumerable.Repeat("да)", MinPerYear - 1).ToArray());

        // Assert
        statistics.MessagesWithSmileyCount.Should().Be(MinPerYear - 1);
        statistics.MessagesWithSmileyShare.Should().BeNull();
    }

    [Fact]
    public void YearShare_IsBlankBelowTheYearsMinimumOfTextMessages()
    {
        // Arrange — a full year with a smiley in every second message, and a year one message short of the minimum.
        var messages = Enumerable.Range(0, MinPerYear)
            .Select(index => Message(2023, index, index % 2 == 0 ? "да)" : "нет"))
            .Concat(Enumerable.Range(0, MinPerYear - 1).Select(index => Message(2024, index, "да)")))
            .ToArray();

        // Act
        var statistics = new TextSmileyStatistics(new MessagesCache(messages));

        // Assert
        statistics.ByYear.Select(year => year.Year).Should().Equal(2023, 2024);
        statistics.ShareIn(2023).Should().Be(0.5);
        statistics.ShareIn(2024).Should().BeNull();
        statistics.ShareIn(2025).Should().BeNull();
    }

    private static TextSmileyStatistics Of(params string[] texts) => new(new MessagesCache(TestMessages.Texts(texts)));

    private static Message Message(int year, int index, string text) => new()
    {
        MessageId = $"{year}-{index}",
        Date = new DateTime(year, 1, 1).AddHours(index),
        Text = text,
    };
}
