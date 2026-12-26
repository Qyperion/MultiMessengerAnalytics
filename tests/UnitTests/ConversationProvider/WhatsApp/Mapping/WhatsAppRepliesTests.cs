using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppRepliesTests
{
    private const string Title = "# Експорт бесіди WhatsApp: Alex\nДата експорту: 19 листопада 2026 р. о 22:00\n\n---\n\n## 19 листопада 2026 р.\n\n";

    // Alex says hi twice, the owner sends a GIF and a sticker, then answers Alex's latest hi, the GIF and a text of two lines.
    private static readonly string Text = Lines(
        "Повідомлення й дзвінки захищено наскрізним шифруванням.",
        "[11/19/26, 8:18:29 PM] - Повідомлення й дзвінки захищено наскрізним шифруванням.",
        "[11/19/26, 8:18:31 PM] Alex: hi",
        "[11/19/26, 8:18:45 PM] Alex: a long story\nthat goes on and on",
        "[11/19/26, 8:19:00 PM] Alex: hi",
        "[11/19/26, 8:19:04 PM] Ви: <GIF пропущено>",
        "[11/19/26, 8:19:08 PM] Ви: <наклейку пропущено>",
        "[11/19/26, 8:20:46 PM] Ви: hello",
        "[11/19/26, 8:20:58 PM] Alex: nice",
        "[11/19/26, 8:21:10 PM] Alex: story?",
        "[11/19/26, 8:21:20 PM] Alex: who?");

    private static readonly string Markdown = Title + string.Join("\n\n",
        "[20:18] __Повідомлення й дзвінки захищено наскрізним шифруванням.__",
        "[20:18] **Alex:** hi",
        "[20:18] **Alex:** a long story\nthat goes on and on",
        "[20:19] **Alex:** hi",
        "[20:19] **Ви:** [GIF]",
        "[20:19] **Ви:** [Наклейка]",
        "[20:20] **Ви:**\n> _Alex: hi_\nhello",
        "[20:20] **Alex:**\n> _Ви: Відео_\nnice",
        "[20:21] **Alex:**\n> _Alex: a long story\nthat goes on and on_\nstory?",
        "[20:21] **Alex:**\n> _Daria: never said_\nwho?") + "\n";

    private static Task<WhatsAppChat> WebChatAsync(string markdown) => ReadAsync(WebArchive(Text, markdown));

    [Fact]
    public async Task Markdown_KeepsEachLinesMinuteAuthorAndQuote_NotItsText()
    {
        // Arrange
        using var lines = new TextLineReader(new MemoryStream(Utf8(Markdown)));

        // Act
        var markdown = await ChatMarkdown.ReadAsync(lines, TestContext.Current.CancellationToken);

        // Assert
        markdown.Title.Should().Be("# Експорт бесіди WhatsApp: Alex");
        markdown.Entries.Should().HaveCount(10);
        markdown.Entries[0].Should().Be(new MarkdownEntry(20, 18, HasHalfDay: false, Author: null, Quote: null));
        markdown.Entries[1].Should().Be(new MarkdownEntry(20, 18, HasHalfDay: false, Author: "Alex", Quote: null));
        markdown.Entries[6].Quote.Should().Be(new MarkdownQuote("Alex", "hi", IsCut: false));
        markdown.Entries[8].Quote.Should().Be(new MarkdownQuote("Alex", "a long story", IsCut: true));
    }

    [Theory]
    [InlineData("8:20 PM", 8, true)]
    [InlineData("8:20 p.m.", 8, true)]
    [InlineData("오후 8:20", 8, true)]
    [InlineData("下午8:20", 8, true)]
    [InlineData("٨:٢٠\u00A0م", 8, true)]
    [InlineData("۲۰:۲۰", 20, false)]
    [InlineData("20.20", 20, false)]
    public async Task Markdown_TheTimeOfTheBrowsersLocale_IsReadByItsDigits_WithTheHalfOfTheDayOnEitherSide(string time, int hour, bool hasHalfDay)
    {
        // Arrange
        using var lines = new TextLineReader(new MemoryStream(Utf8($"# Title\n\n[{time}] **Alex:** hi\n")));

        // Act
        var markdown = await ChatMarkdown.ReadAsync(lines, TestContext.Current.CancellationToken);

        // Assert
        markdown.Entries.Should().ContainSingle().Which.Should().Be(new MarkdownEntry(hour, 20, hasHalfDay, "Alex", Quote: null));
    }

    [Theory]
    [InlineData("۲۰:۲۱")]
    [InlineData("오후 8:21")]
    [InlineData("下午8:21")]
    public async Task Replies_OfAChatFromABrowserOfAnotherLocale_AreLinked(string time)
    {
        // Arrange
        var markdown = $"# WhatsApp Chat Export: Alex\n\n[{time}] **Alex:** hi\n\n[{time}] **You:**\n> _Alex: hi_\nhello\n";

        // Act
        var replies = WhatsAppReplies.Of(await ReadAsync(WebArchive(Lines($"{WebDate}Alex: hi", $"{WebDate}You: hello"), markdown)));

        // Assert
        replies.IsRead.Should().BeTrue();
        replies.TargetOf(1).Should().Be(0);
    }

    [Fact]
    public async Task Replies_LinkToTheNearestEarlierMessageOfTheQuotedAuthorAndText()
    {
        // Arrange
        var chat = await WebChatAsync(Markdown);

        // Act
        var replies = WhatsAppReplies.Of(chat);

        // Assert
        replies.IsRead.Should().BeTrue();
        replies.TargetOf(6).Should().Be(3, "Alex said hi twice, and the reply answers the later one");
        replies.TargetOf(7).Should().Be(4, "a quoted video stands for the owner's GIF, not for the sticker sent after it");
        replies.TargetOf(8).Should().Be(2, "a quote that does not close holds the first line of the text");
        replies.TargetOf(9).Should().BeNull("nobody named Daria wrote that");
        replies.Unlinked.Should().Be(1);
    }

    [Theory]
    [InlineData("Image", 0)]
    [InlineData("Зображення", 0)]
    [InlineData("Image: At the lake", 0)]
    [InlineData("Зображення: At the lake", 0)]
    [InlineData("Image: At the river", null)]
    [InlineData("Video", 1)]
    [InlineData("Voice message", 2)]
    [InlineData("Голосове повідомлення", 2)]
    [InlineData("Відеоповідомлення", 3)]
    [InlineData("Документ: Plan", 4)]
    [InlineData("Sticker", null)]
    [InlineData("[poll_creation]", 5)]
    public async Task Replies_AQuoteOfMedia_LinksToTheAuthorsNearestMediaOfTheKind_WithItsCaption(string quote, int? target)
    {
        // Arrange
        var text = Lines(
            $"{WebDate}Alex: <image omitted> At the lake",
            $"{WebDate}Alex: <video omitted>",
            $"{WebDate}Alex: <voice message omitted>",
            $"{WebDate}Alex: <video message omitted>",
            $"{WebDate}Alex: <document omitted> Plan",
            $"{WebDate}Alex: Poll: Where?\n    - Station\n    - Bridge",
            $"{WebDate}You: nice");
        var markdown = "# WhatsApp Chat Export: Alex\n\n" + string.Join("\n\n",
            "[20:21] **Alex:** [Image] At the lake",
            "[20:21] **Alex:** [Video]",
            "[20:21] **Alex:** [Voice message]",
            "[20:21] **Alex:** [Video message]",
            "[20:21] **Alex:** [Document] Plan",
            "[20:21] **Alex:** **Poll: Where?**\n- Station\n- Bridge",
            $"[20:21] **You:**\n> _Alex: {quote}_\nnice") + "\n";

        // Act
        var replies = WhatsAppReplies.Of(await ReadAsync(WebArchive(text, markdown)));

        // Assert
        replies.IsRead.Should().BeTrue();
        replies.TargetOf(6).Should().Be(target);
    }

    [Fact]
    public async Task Replies_AQuoteOfTheFirstLineOfAPhotosCaption_LinksToThePhoto()
    {
        // Arrange
        var text = Lines($"{WebDate}Alex: <image omitted> At the lake\nwith Daria", $"{WebDate}Alex: <image omitted>", $"{WebDate}You: nice");
        var markdown = "# WhatsApp Chat Export: Alex\n\n[20:21] **Alex:** [Image] At the lake\nwith Daria\n\n[20:21] **Alex:** [Image]\n\n"
                       + "[20:21] **You:**\n> _Alex: Image: At the lake\nwith Daria_\nnice\n";

        // Act
        var replies = WhatsAppReplies.Of(await ReadAsync(WebArchive(text, markdown)));

        // Assert
        replies.TargetOf(2).Should().Be(0);
    }

    [Fact]
    public async Task Replies_AQuoteOfATextOfSeveralLines_IsNotOfOneThatIsItsFirstLineAlone()
    {
        // Arrange
        var text = Lines($"{WebDate}Alex: hi", $"{WebDate}Alex: hi\nhow are you?", $"{WebDate}Alex: bye", $"{WebDate}You: fine", $"{WebDate}You: when?");
        var markdown = "# WhatsApp Chat Export: Alex\n\n[20:21] **Alex:** hi\n\n[20:21] **Alex:** hi\nhow are you?\n\n[20:21] **Alex:** bye\n\n"
                       + "[20:21] **You:**\n> _Alex: hi\nhow are you?_\nfine\n\n[20:21] **You:**\n> _Alex: bye\nuntil Monday_\nwhen?\n";

        // Act
        var replies = WhatsAppReplies.Of(await ReadAsync(WebArchive(text, markdown)));

        // Assert
        replies.TargetOf(3).Should().Be(1);
        replies.TargetOf(4).Should().BeNull("the text quoted is not among those the file holds");
    }

    [Fact]
    public async Task Replies_AQuoteWithMarksOfDirection_LinksToTheTextWithoutThem()
    {
        // Arrange
        const string Number = "\u202A+380 67 555 0142\u202C";
        var markdown = $"# WhatsApp Chat Export: Alex\n\n[20:21] **Alex:** {Number}\n\n[20:21] **You:**\n> _Alex: {Number}_\nthanks\n";

        // Act
        var replies = WhatsAppReplies.Of(await ReadAsync(WebArchive(Lines($"{WebDate}Alex: {Number}", $"{WebDate}You: thanks"), markdown)));

        // Assert
        replies.TargetOf(1).Should().Be(0);
    }

    [Fact]
    public async Task Replies_AMarkdownThatDoesNotMirrorTheText_NamesNoReply()
    {
        // Arrange
        var shifted = Markdown.Replace("[20:19] **Alex:** hi", "[20:17] **Alex:** hi", StringComparison.Ordinal);

        // Act
        var replies = WhatsAppReplies.Of(await WebChatAsync(shifted));

        // Assert
        replies.IsRead.Should().BeFalse();
        replies.IsUnmatched.Should().BeTrue();
        replies.TargetOf(6).Should().BeNull();
    }

    [Fact]
    public async Task Replies_APhonesChat_TellsNone()
    {
        // Act
        var replies = WhatsAppReplies.Of(await ReadAsync(Archive((AndroidTextName, Utf8(Lines("19.11.26, 20:21 - Alex: hi"))))));

        // Assert
        replies.IsRead.Should().BeFalse();
        replies.IsUnmatched.Should().BeFalse();
    }

    [Fact]
    public async Task ReadAsync_AWebChat_WritesWhatEachReplyAnswers_AndListsReplyLinks()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(WebArchive(Text, Markdown)), new ExportFile("Alex.zip", TestTimeZones.Kyiv, KnownOwner: WhatsAppAccount.WebOwner), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var messages = sink.Started.Single().Messages;
        messages.Should().HaveCount(9);
        messages[5].ReplyToMessageId.Should().Be(messages[2].MessageId);
        messages[6].ReplyToMessageId.Should().Be(messages[3].MessageId);
        messages[7].ReplyToMessageId.Should().Be(messages[1].MessageId);
        messages[8].ReplyToMessageId.Should().BeNull();
        sink.Completed.Single().Dialog!.Data.Should().Be(ProviderData.ReplyLinks | ProviderData.Seconds | ProviderData.Albums | ProviderData.Forwards);
        summary.UnlinkedReplies.Should().Be(1);
        summary.UnmatchedReplyChats.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_AWebChatWhoseMarkdownDoesNotMirrorIt_TellsNoReplies_AndSaysSo()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(WebArchive(Text, Title)), new ExportFile("Alex.zip", TestTimeZones.Kyiv, KnownOwner: WhatsAppAccount.WebOwner), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        sink.Started.Single().Messages.Should().OnlyContain(message => message.ReplyToMessageId == null);
        sink.Completed.Single().Dialog!.Data.Should().Be(ProviderData.Seconds | ProviderData.Albums | ProviderData.Forwards);
        summary.UnmatchedReplyChats.Should().Be(1);
    }
}
