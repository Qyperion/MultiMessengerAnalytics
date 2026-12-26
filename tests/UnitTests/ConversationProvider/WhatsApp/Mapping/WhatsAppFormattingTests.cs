using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppFormattingTests
{
    private static IEnumerable<(DtoTextEntityType Type, string Words)> Formatted(string text) =>
        WhatsAppFormatting.Of(text).Select(entity => (entity.Type, text.Substring(entity.Offset, entity.Length)));

    [Theory]
    [InlineData("see *you* there", DtoTextEntityType.Bold, "you")]
    [InlineData("*see you there*", DtoTextEntityType.Bold, "see you there")]
    [InlineData("(*see* you)", DtoTextEntityType.Bold, "see")]
    [InlineData("🙂*see*🙂", DtoTextEntityType.Bold, "see")]
    [InlineData("❤️*see*", DtoTextEntityType.Bold, "see")]
    [InlineData("*see* you*", DtoTextEntityType.Bold, "see")]
    [InlineData("*2*3 of it*", DtoTextEntityType.Bold, "2*3 of it")]
    [InlineData("_see you_", DtoTextEntityType.Italic, "see you")]
    [InlineData("_snake_case_", DtoTextEntityType.Italic, "snake_case")]
    [InlineData("~never~, always", DtoTextEntityType.Strikethrough, "never")]
    [InlineData("run `dotnet test`", DtoTextEntityType.Code, "dotnet test")]
    [InlineData("```one\ntwo```", DtoTextEntityType.Pre, "one\ntwo")]
    [InlineData("so:\n> we go\nyes", DtoTextEntityType.Blockquote, "we go")]
    [InlineData("*https://example.org/a_b*", DtoTextEntityType.Bold, "https://example.org/a_b")]
    public void WordsBetweenMarks_AreFormatted_WithoutTheMarks(string text, DtoTextEntityType type, string words)
    {
        // Assert
        Formatted(text).Should().Equal((type, words));
    }

    [Theory]
    [InlineData("2*3*4")]
    [InlineData("snake_case_name")]
    [InlineData("* one * two")]
    [InlineData("*one\ntwo*")]
    [InlineData("~50 to ~60")]
    [InlineData("****")]
    [InlineData("**")]
    [InlineData("*alone")]
    [InlineData("*️⃣ then *️⃣")]
    [InlineData("https://example.org/_a_/b")]
    [InlineData("a > b")]
    [InlineData(">")]
    [InlineData(">>> look")]
    [InlineData("``````")]
    [InlineData("plain")]
    [InlineData("")]
    public void SignsThatAreNoMarks_FormatNothing(string text)
    {
        // Assert
        WhatsAppFormatting.Of(text).Should().BeEmpty();
    }

    [Fact]
    public void MarksWithinCode_AreItsText()
    {
        // Assert
        Formatted("`a *b* c` and ```> x\n_y_ `z` ``` then *d*").Should().Equal(
            (DtoTextEntityType.Code, "a *b* c"), (DtoTextEntityType.Pre, "> x\n_y_ `z` "), (DtoTextEntityType.Bold, "d"));
    }

    [Fact]
    public void MarksWithinMarks_FormatTheSameWordsEachWay()
    {
        // Assert
        Formatted("*_so_* it is").Should().Equal((DtoTextEntityType.Bold, "_so_"), (DtoTextEntityType.Italic, "so"));
    }

    [Fact]
    public void ALongTextOfMarksThatNeverClose_IsReadAtOnce()
    {
        // Act
        var entities = WhatsAppFormatting.Of(string.Concat(Enumerable.Repeat(" *a", 50_000)));

        // Assert
        entities.Should().BeEmpty();
    }
}
