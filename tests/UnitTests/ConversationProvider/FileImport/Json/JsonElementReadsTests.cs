using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Json;

public class JsonElementReadsTests
{
    private static readonly JsonElement Element = TelegramExportJson.Parse("""
        { "text": "hi", "count": 42, "ratio": 1.5, "digits": "42", "flag": true, "off": false, "items": [1, 2], "inner": { "a": 1 }, "nothing": null }
        """);

    [Fact]
    public void Reads_ValuesOfTheExpectedKind()
    {
        Element.StringOf("text").Should().Be("hi");
        Element.Int64Of("count").Should().Be(42);
        Element.DoubleOf("ratio").Should().Be(1.5);
        Element.IsTrue("flag").Should().BeTrue();
        Element.ItemsOf("items").Select(item => item.GetInt32()).Should().Equal(1, 2);
        (Element.ObjectOf("inner") is { } inner ? inner.Int64Of("a") : null).Should().Be(1);
        Element.Has("nothing").Should().BeTrue();
    }

    [Fact]
    public void Reads_AFieldMissingOrOfAnotherKind_AsAbsent()
    {
        Element.StringOf("count").Should().BeNull();
        Element.StringOf("missing").Should().BeNull();
        Element.Int64Of("digits").Should().BeNull();
        Element.Int64Of("ratio").Should().BeNull();
        Element.DoubleOf("digits").Should().BeNull();
        Element.IsTrue("off").Should().BeFalse();
        Element.IsTrue("text").Should().BeFalse();
        Element.ItemsOf("inner").Should().BeEmpty();
        Element.ObjectOf("items").Should().BeNull();
        Element.Has("missing").Should().BeFalse();
    }

    [Fact]
    public void Reads_NothingOfAnElementThatIsNoObject()
    {
        var array = TelegramExportJson.Parse("[1]");

        array.Of("text").Should().BeNull();
        array.StringOf("text").Should().BeNull();
        array.ItemsOf("items").Should().BeEmpty();
    }

    [Fact]
    public void NoteUnknownKeys_AddsOnlyTheKeysNotKnown_AfterThePrefix()
    {
        HashSet<string> unknown = [];

        TelegramExportJson.Parse("""{ "known": 1, "fresh": 2, "other": 3 }""").NoteUnknownKeys(new HashSet<string> { "known" }, "messages[].", unknown);

        unknown.Should().BeEquivalentTo("messages[].fresh", "messages[].other");
    }
}
